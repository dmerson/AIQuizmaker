// AUTH-2, AUTH-3 — Refresh token rotation and sign-out
//
// Shape contract (mirrors SignInWithGoogle.spec.cs):
//   Feature  → outer sealed class
//   Scenario → nested sealed class implementing IClassFixture<QuizMakerFactory>
//   Spec     → one [Fact], one Assert call
//   Happy paths first; sad paths in their own nested class.
//
// Cookie replay: WebApplicationFactory.CreateClient() does NOT persist cookies.
// We extract the raw token value from Set-Cookie and resend it via a Cookie
// request header using factory.PostWithRefreshCookie().

using System.Net;
using System.Net.Http.Json;
using Xunit;

namespace QuizMaker.Api.Tests.Features.Auth;

public sealed class RefreshAndSignOutFeature
{
    // ── AUTH-2 AC2 — happy path: valid refresh token rotates ─────────────────

    public sealed class RefreshWithValidCookieRotatesToken
        : IClassFixture<QuizMakerFactory>
    {
        private readonly QuizMakerFactory _factory;
        private readonly string _originalRawToken;
        private readonly HttpResponseMessage _refreshResponse;

        public RefreshWithValidCookieRotatesToken(QuizMakerFactory baseFactory)
        {
            _factory = baseFactory.WithFakeGoogle(
                googleSub: "refresh-sub-001",
                email: "refresh@example.com",
                displayName: "Refresh Tester");

            var client = _factory.CreateClient();

            // Sign in to obtain a refresh token cookie
            var signInResponse = client.PostAsJsonAsync("/auth/google/callback",
                new { idToken = "fake-google-id-token" }).GetAwaiter().GetResult();

            _originalRawToken = _factory.ReadRefreshCookie(signInResponse).Value;

            // Replay the raw token via a Cookie header (WAF doesn't persist cookies)
            _refreshResponse = _factory.PostWithRefreshCookie(
                client, "/auth/refresh", _originalRawToken);
        }

        [Fact]
        public void responds_with_200_ok()
            => Assert.Equal(HttpStatusCode.OK, _refreshResponse.StatusCode);

        [Fact]
        public void returns_a_non_empty_access_jwt()
        {
            var jwt = _factory.ReadAccessJwt(_refreshResponse);
            Assert.False(string.IsNullOrEmpty(jwt));
        }

        [Fact]
        public void sets_a_new_refresh_cookie()
        {
            var newCookie = _factory.ReadRefreshCookie(_refreshResponse);
            Assert.NotEqual(_originalRawToken, newCookie.Value);
        }

        [Fact]
        public void new_refresh_cookie_is_httponly()
        {
            var newCookie = _factory.ReadRefreshCookie(_refreshResponse);
            Assert.True(newCookie.HttpOnly);
        }

        [Fact]
        public void old_refresh_token_row_is_revoked()
            => Assert.True(_factory.IsRevoked(_originalRawToken));
    }

    // ── AUTH-2 AC3 — sad path: replaying a revoked refresh token → 401 ───────

    public sealed class SadPaths : IClassFixture<QuizMakerFactory>
    {
        public sealed class ReplayingARevokedRefreshTokenReturnsUnauthorized
            : IClassFixture<QuizMakerFactory>
        {
            private readonly QuizMakerFactory _factory;
            private readonly HttpResponseMessage _replayResponse;

            public ReplayingARevokedRefreshTokenReturnsUnauthorized(QuizMakerFactory baseFactory)
            {
                _factory = baseFactory.WithFakeGoogle(
                    googleSub: "replay-sub-001",
                    email: "replay@example.com",
                    displayName: "Replay Tester");

                var client = _factory.CreateClient();

                // Sign in to get a refresh token
                var signInResponse = client.PostAsJsonAsync("/auth/google/callback",
                    new { idToken = "fake-google-id-token" }).GetAwaiter().GetResult();

                var rawToken = _factory.ReadRefreshCookie(signInResponse).Value;

                // First refresh — consumes (rotates) the token; old row is now revoked
                _factory.PostWithRefreshCookie(client, "/auth/refresh", rawToken);

                // Replay the original (now-revoked) token
                _replayResponse = _factory.PostWithRefreshCookie(
                    client, "/auth/refresh", rawToken);
            }

            [Fact]
            public void returns_401_unauthorized()
                => Assert.Equal(HttpStatusCode.Unauthorized, _replayResponse.StatusCode);
        }
    }

    // ── AUTH-3 AC1 — sign-out revokes the refresh token and clears the cookie ─

    public sealed class SignOutRevokesTokenAndClearsCookie
        : IClassFixture<QuizMakerFactory>
    {
        private readonly QuizMakerFactory _factory;
        private readonly string _rawToken;
        private readonly HttpResponseMessage _signOutResponse;

        public SignOutRevokesTokenAndClearsCookie(QuizMakerFactory baseFactory)
        {
            _factory = baseFactory.WithFakeGoogle(
                googleSub: "signout-sub-001",
                email: "signout@example.com",
                displayName: "SignOut Tester");

            var client = _factory.CreateClient();

            // Sign in to get a refresh token
            var signInResponse = client.PostAsJsonAsync("/auth/google/callback",
                new { idToken = "fake-google-id-token" }).GetAwaiter().GetResult();

            _rawToken = _factory.ReadRefreshCookie(signInResponse).Value;

            // Sign out, replaying the token via Cookie header
            _signOutResponse = _factory.PostWithRefreshCookie(
                client, "/auth/signout", _rawToken);
        }

        [Fact]
        public void responds_with_200_ok()
            => Assert.Equal(HttpStatusCode.OK, _signOutResponse.StatusCode);

        [Fact]
        public void revokes_the_refresh_token_row()
            => Assert.True(_factory.IsRevoked(_rawToken));

        [Fact]
        public void clears_the_refresh_cookie_on_the_response()
        {
            // The cleared cookie has an empty value and is expired (past epoch)
            var clearedCookie = _factory.ReadRefreshCookie(_signOutResponse);
            Assert.Equal(string.Empty, clearedCookie.Value);
        }
    }
}
