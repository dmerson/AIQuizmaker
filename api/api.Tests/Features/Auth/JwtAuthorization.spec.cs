// AUTH-4 — JWT authorization on protected endpoints
//
// Drives the real app through WebApplicationFactory. No service layer is called
// directly — every assertion observes HTTP responses exactly as a real client
// would.
//
// AC1: No JWT → GET /whoami returns 401.
// AC2: Valid JWT → GET /whoami returns 200 with the caller's sub claim.
// AC3: Garbage/invalid JWT → GET /whoami returns 401.

using System.Net;
using System.Text.Json;
using Xunit;

namespace QuizMaker.Api.Tests.Features.Auth;

public sealed class JwtAuthorizationFeature
{
    // ── Happy path ────────────────────────────────────────────────────────────

    public sealed class ValidJwtAllowsAccess : IClassFixture<QuizMakerFactory>
    {
        private readonly HttpResponseMessage _response;

        public ValidJwtAllowsAccess(QuizMakerFactory factory)
        {
            var client = factory.CreateAuthenticatedClient(userId: 42, email: "probe@example.com");
            _response = client.GetAsync("/whoami").GetAwaiter().GetResult();
        }

        [Fact]
        public void responds_with_200_ok()
            => Assert.Equal(HttpStatusCode.OK, _response.StatusCode);

        [Fact]
        public void response_body_contains_the_user_sub()
        {
            var body = _response.Content.ReadAsStringAsync().GetAwaiter().GetResult();
            var doc  = JsonDocument.Parse(body);
            Assert.Equal("42", doc.RootElement.GetProperty("sub").GetString());
        }
    }

    // ── Sad paths ─────────────────────────────────────────────────────────────

    public sealed class NoJwtIsRejected : IClassFixture<QuizMakerFactory>
    {
        private readonly HttpResponseMessage _response;

        public NoJwtIsRejected(QuizMakerFactory factory)
        {
            var client = factory.CreateClient();    // no Authorization header
            _response = client.GetAsync("/whoami").GetAwaiter().GetResult();
        }

        [Fact]
        public void responds_with_401_unauthorized()
            => Assert.Equal(HttpStatusCode.Unauthorized, _response.StatusCode);
    }

    public sealed class GarbageJwtIsRejected : IClassFixture<QuizMakerFactory>
    {
        private readonly HttpResponseMessage _response;

        public GarbageJwtIsRejected(QuizMakerFactory factory)
        {
            var client = factory.CreateClient();
            client.DefaultRequestHeaders.Authorization =
                new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", "not.a.valid.jwt");
            _response = client.GetAsync("/whoami").GetAwaiter().GetResult();
        }

        [Fact]
        public void responds_with_401_unauthorized()
            => Assert.Equal(HttpStatusCode.Unauthorized, _response.StatusCode);
    }
}
