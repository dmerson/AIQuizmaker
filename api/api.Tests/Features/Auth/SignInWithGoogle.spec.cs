// AUTH-1 — Sign in with Google
//
// Runner: xUnit + WebApplicationFactory<Program>. This is the .NET analog of
// the bdd-specs rule "drive the production export, not internals" — the
// factory boots the same Program.cs that ships. External dependencies
// (Google id-token verification) are injected as a fake adapter at the
// composition boundary. NOTHING here calls a service layer directly.
//
// Shape contract (mirrors bdd-specs):
//   Feature  → outer class with FactCollection per Scenario
//   Scenario → nested class; arranges all data once (constructor)
//   Specification → one [Fact], exactly one Assert.* call
//   Happy path exhaustive first, sad paths in their own nested class.

using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace QuizMaker.Api.Tests.Features.Auth;

public sealed class SignInWithGoogleFeature
{
    public sealed class FirstTimeSignInCreatesAnAccount
        : IClassFixture<QuizMakerFactory>
    {
        private readonly QuizMakerFactory factory;
        private readonly HttpResponseMessage response;
        private readonly long usersRowCountBefore;
        private readonly long usersRowCountAfter;

        public FirstTimeSignInCreatesAnAccount(QuizMakerFactory baseFactory)
        {
            factory = baseFactory.WithFakeGoogle(googleSub: "google-sub-001",
                                                 email: "first@example.com",
                                                 displayName: "First Timer");

            using var scope = factory.Services.CreateScope();
            usersRowCountBefore = factory.CountUsers(scope);

            var client = factory.CreateClient();
            response = client.PostAsJsonAsync("/auth/google/callback",
                new { idToken = "fake-google-id-token" }).GetAwaiter().GetResult();

            usersRowCountAfter = factory.CountUsers(scope);
        }

        [Fact] public void responds_with_201_created()
            => Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        [Fact] public void inserts_exactly_one_user_row()
            => Assert.Equal(usersRowCountBefore + 1, usersRowCountAfter);

        [Fact] public void persists_the_google_sub_on_the_new_row()
            => Assert.Equal("google-sub-001", factory.LatestUser().GoogleSub);

        [Fact] public void persists_the_email_from_the_google_profile()
            => Assert.Equal("first@example.com", factory.LatestUser().Email);

        [Fact] public void persists_the_display_name_from_the_google_profile()
            => Assert.Equal("First Timer", factory.LatestUser().DisplayName);

        [Fact] public void returns_an_access_jwt_in_the_response_body()
            => Assert.NotNull(factory.ReadAccessJwt(response));

        [Fact] public void sets_an_httponly_refresh_cookie()
            => Assert.True(factory.ReadRefreshCookie(response).HttpOnly);
    }

    public sealed class ReturningSignInReusesTheAccount
        : IClassFixture<QuizMakerFactory>
    {
        private readonly QuizMakerFactory factory;
        private readonly int existingUserId;
        private readonly HttpResponseMessage response;
        private readonly long usersRowCountBefore;
        private readonly long usersRowCountAfter;

        public ReturningSignInReusesTheAccount(QuizMakerFactory baseFactory)
        {
            factory = baseFactory.WithFakeGoogle(googleSub: "google-sub-002",
                                                 email: "returning@example.com",
                                                 displayName: "Returning Learner");
            existingUserId = factory.SeedUser("google-sub-002",
                                              "returning@example.com",
                                              "Returning Learner");

            using var scope = factory.Services.CreateScope();
            usersRowCountBefore = factory.CountUsers(scope);

            var client = factory.CreateClient();
            response = client.PostAsJsonAsync("/auth/google/callback",
                new { idToken = "fake-google-id-token" }).GetAwaiter().GetResult();

            usersRowCountAfter = factory.CountUsers(scope);
        }

        [Fact] public void does_not_create_a_new_user_row()
            => Assert.Equal(usersRowCountBefore, usersRowCountAfter);

        [Fact] public void signs_in_the_same_existing_user()
            => Assert.Equal(existingUserId,
                            factory.ReadUserIdFromJwt(response));
    }
}

// QuizMakerFactory and seed helpers live in api/api.Tests/Support/*.cs and
// are built in T02/T04/T06. This file is intentionally red until then.
