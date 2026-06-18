// Test harness — minimal version for T05.
// T06 extends it with Google/seed helpers; T10 and T16 add Anthropic fakes.
//
// Design contract:
//   - Injects FIXED known Jwt:* values so tests are independent of developer
//     user-secrets while issuance and validation stay consistent.
//   - CreateAuthenticatedClient resolves JwtTokenService from the app's DI so
//     tokens minted here are structurally identical to production tokens.

using System.IdentityModel.Tokens.Jwt;
using System.Net.Http.Headers;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using QuizMaker.Api.Auth;

namespace QuizMaker.Api.Tests;

public sealed class QuizMakerFactory : WebApplicationFactory<Program>
{
    // Fixed test credentials — long enough for HS256 (>= 32 bytes).
    // These are NOT secret: they only ever sign tokens in the test process.
    internal const string TestJwtKey      = "test-signing-key-for-quiz-maker-tests-only-32+";
    internal const string TestJwtIssuer   = "quizmaker";
    internal const string TestJwtAudience = "quizmaker-spa";
    internal const string TestJwtMinutes  = "15";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Test");

        builder.ConfigureAppConfiguration((_, config) =>
        {
            // Override/inject JWT config so tests don't depend on user-secrets.
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Jwt:Key"]                = TestJwtKey,
                ["Jwt:Issuer"]             = TestJwtIssuer,
                ["Jwt:Audience"]           = TestJwtAudience,
                ["Jwt:AccessTokenMinutes"] = TestJwtMinutes,
                // Keep a dummy connection string so DbContext registration
                // doesn't throw before the test overrides it (if needed).
                ["ConnectionStrings:Default"] =
                    "Host=localhost;Database=quizmaker_test;Username=test;Password=test",
            });
        });
    }

    /// <summary>
    /// Creates an <see cref="HttpClient"/> that carries a valid Bearer JWT
    /// for <paramref name="userId"/>. Reuses the app's <see cref="JwtTokenService"/>
    /// so the token is indistinguishable from a production-issued one.
    /// </summary>
    public HttpClient CreateAuthenticatedClient(int userId, string email = "probe@example.com")
    {
        var jwtService = Services.GetRequiredService<JwtTokenService>();
        var token = jwtService.CreateAccessToken(userId, email);

        var client = CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue(
                "Bearer", token);
        return client;
    }
}
