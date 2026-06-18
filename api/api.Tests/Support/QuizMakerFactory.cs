// Test harness — extended in T06 with Google/seed helpers.
//
// Design contract:
//   - UseEnvironment("Development") so user-secrets supply the real Neon
//     connection string. JWT config is overridden in-memory (last-wins).
//   - IGoogleTokenVerifier is replaced with FakeGoogleTokenVerifier (singleton)
//     at the composition boundary; WithFakeGoogle cleans the DB and mutates it.
//   - WithFakeGoogle cleans the DB on EVERY call (not once per factory lifetime)
//     because xUnit re-instantiates the test class for each [Fact], so each
//     [Fact] constructor calls WithFakeGoogle and must see a clean slate.
//   - CreateAuthenticatedClient remains working as before.

using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using QuizMaker.Api.Auth;
using QuizMaker.Api.Data;
using QuizMaker.Api.Endpoints.Generation;
using QuizMaker.Api.Models;

namespace QuizMaker.Api.Tests;

public sealed class QuizMakerFactory : WebApplicationFactory<Program>
{
    // Fixed test credentials — long enough for HS256 (>= 32 bytes).
    // These are NOT secret: they only ever sign tokens in the test process.
    internal const string TestJwtKey      = "test-signing-key-for-quiz-maker-tests-only-32+";
    internal const string TestJwtIssuer   = "quizmaker";
    internal const string TestJwtAudience = "quizmaker-spa";
    internal const string TestJwtMinutes  = "15";

    // Shared fake verifier — mutated by WithFakeGoogle before each scenario.
    private readonly FakeGoogleTokenVerifier _fakeVerifier = new();

    // Shared fake Anthropic client — mutated by WithFakeAnthropic before each scenario.
    private readonly FakeAnthropic _fakeAnthropic = new();

    /// <summary>
    /// The id of the most recently seeded user (set by the no-arg <see cref="SeedUser()"/>).
    /// </summary>
    public int CurrentUserId { get; private set; }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        // Load real user-secrets (supplies the Neon connection string).
        builder.UseEnvironment("Development");

        builder.ConfigureAppConfiguration((_, config) =>
        {
            // Override JWT config; these values win over user-secrets because
            // AddInMemoryCollection added last takes highest priority.
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Jwt:Key"]                = TestJwtKey,
                ["Jwt:Issuer"]             = TestJwtIssuer,
                ["Jwt:Audience"]           = TestJwtAudience,
                ["Jwt:AccessTokenMinutes"] = TestJwtMinutes,
                // Do NOT override ConnectionStrings:Default — user-secrets supply it.
            });
        });

        builder.ConfigureServices(services =>
        {
            // Replace the real GoogleTokenVerifier with our fake singleton.
            services.AddSingleton<IGoogleTokenVerifier>(_fakeVerifier);

            // Replace the no-op AnthropicClient with our fake singleton.
            services.AddSingleton<IAnthropicClient>(_fakeAnthropic);
        });
    }

    // ── DB cleanup ────────────────────────────────────────────────────────────

    /// <summary>
    /// Deletes all rows from both auth tables.
    /// Called on EVERY <see cref="WithFakeGoogle"/> because xUnit re-instantiates
    /// the test class once per [Fact] — each [Fact] constructor calls WithFakeGoogle
    /// and must start with a clean DB.
    /// </summary>
    private void CleanDb()
    {
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        // DELETE respects FK constraints: deepest children first, then parents.
        db.Database.ExecuteSqlRaw("DELETE FROM user_questions;");
        db.Database.ExecuteSqlRaw("DELETE FROM questions;");
        db.Database.ExecuteSqlRaw("DELETE FROM concepts;");
        db.Database.ExecuteSqlRaw("DELETE FROM sources;");
        db.Database.ExecuteSqlRaw("DELETE FROM refresh_tokens;");
        db.Database.ExecuteSqlRaw("DELETE FROM users;");
        // Reset serial sequences for predictable ids across runs.
        db.Database.ExecuteSqlRaw(
            "ALTER SEQUENCE users_id_seq RESTART WITH 1;" +
            "ALTER SEQUENCE refresh_tokens_id_seq RESTART WITH 1;" +
            "ALTER SEQUENCE sources_id_seq RESTART WITH 1;" +
            "ALTER SEQUENCE concepts_id_seq RESTART WITH 1;" +
            "ALTER SEQUENCE questions_id_seq RESTART WITH 1;");
    }

    // ── Public helpers used by the spec ───────────────────────────────────────

    /// <summary>
    /// Cleans the DB, configures the fake verifier to return the given identity,
    /// and returns <c>this</c> so the caller can chain into <c>CreateClient()</c>.
    /// </summary>
    public QuizMakerFactory WithFakeGoogle(string googleSub, string email, string displayName)
    {
        CleanDb();
        _fakeVerifier.Configure(googleSub, email, displayName);
        return this;
    }

    /// <summary>
    /// Cleans the DB, applies <paramref name="settings"/> to the fake Anthropic
    /// singleton, and returns <c>this</c> for fluent chaining.
    /// </summary>
    public QuizMakerFactory WithFakeAnthropic(FakeAnthropic settings)
    {
        CleanDb();
        _fakeAnthropic.Configure(settings);
        return this;
    }

    /// <summary>
    /// Seeds a user with fixed test credentials, stores the resulting id in
    /// <see cref="CurrentUserId"/>, and returns it.
    /// </summary>
    public int SeedUser()
    {
        var id = SeedUser(
            googleSub:   "test-sub-001",
            email:       "testuser@example.com",
            displayName: "Test User");
        CurrentUserId = id;
        return id;
    }

    /// <summary>
    /// Inserts a <see cref="Source"/> row directly (bypassing the endpoint) and returns its id.
    /// </summary>
    public int SeedSource(int userId, string title, string body)
    {
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var source = new Source { UserId = userId, Title = title, Body = body, Generation = "{}" };
        db.Sources.Add(source);
        db.SaveChanges();
        return source.Id;
    }

    /// <summary>
    /// Loads a <see cref="Source"/> row by id using a short-lived DI scope.
    /// </summary>
    public Source LoadSource(int id)
    {
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return db.Sources.Single(s => s.Id == id);
    }

    /// <summary>
    /// Loads all <see cref="Concept"/> rows for the given source id.
    /// </summary>
    public IReadOnlyList<Concept> LoadConcepts(int sourceId)
    {
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return db.Concepts.Where(c => c.SourceId == sourceId).ToList();
    }

    /// <summary>
    /// Loads all <see cref="Question"/> rows for the given source id.
    /// </summary>
    public IReadOnlyList<Question> LoadQuestions(int sourceId)
    {
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return db.Questions.Where(q => q.SourceId == sourceId).ToList();
    }

    /// <summary>
    /// Counts all <see cref="Source"/> rows in the database.
    /// Used to verify transaction rollback when AI fails.
    /// </summary>
    public int CountSources()
    {
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return db.Sources.Count();
    }

    /// <summary>
    /// Counts rows in <c>users</c> using the provided DI scope.
    /// </summary>
    public long CountUsers(IServiceScope scope)
    {
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return db.Users.LongCount();
    }

    /// <summary>
    /// Returns the user row with the highest id (i.e. the most recently inserted).
    /// </summary>
    public User LatestUser()
    {
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return db.Users.OrderByDescending(u => u.Id).First();
    }

    /// <summary>
    /// Inserts a user row directly (bypassing the endpoint) and returns its id.
    /// Used by the ReturningSignIn scenario to pre-seed a user.
    /// </summary>
    public int SeedUser(string googleSub, string email, string displayName)
    {
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var user = new User
        {
            GoogleSub   = googleSub,
            Email       = email,
            DisplayName = displayName,
        };
        db.Users.Add(user);
        db.SaveChanges();
        return user.Id;
    }

    /// <summary>
    /// Parses the <c>accessToken</c> field from the JSON response body.
    /// Returns <c>null</c> if not present.
    /// </summary>
    public string? ReadAccessJwt(HttpResponseMessage response)
    {
        var body = response.Content.ReadAsStringAsync().GetAwaiter().GetResult();
        if (string.IsNullOrWhiteSpace(body)) return null;
        var doc = JsonDocument.Parse(body);
        if (doc.RootElement.TryGetProperty("accessToken", out var prop))
            return prop.GetString();
        return null;
    }

    /// <summary>
    /// Parses the <c>Set-Cookie: refresh_token</c> header into a
    /// <see cref="System.Net.Cookie"/> so the caller can inspect <c>.HttpOnly</c>.
    /// </summary>
    public Cookie ReadRefreshCookie(HttpResponseMessage response)
    {
        // WebApplicationFactory's in-process test client surfaces Set-Cookie
        // headers on the response message (not via a CookieContainer by default).
        var setCookieHeaders = response.Headers
            .Where(h => h.Key.Equals("Set-Cookie", StringComparison.OrdinalIgnoreCase))
            .SelectMany(h => h.Value)
            .ToList();

        // Also look in content headers (ASP.NET sometimes puts them there).
        var contentCookieHeaders = response.Content.Headers
            .Where(h => h.Key.Equals("Set-Cookie", StringComparison.OrdinalIgnoreCase))
            .SelectMany(h => h.Value)
            .ToList();

        var all = setCookieHeaders.Concat(contentCookieHeaders).ToList();

        var cookieHeader = all.FirstOrDefault(h =>
            h.StartsWith("refresh_token", StringComparison.OrdinalIgnoreCase))
            ?? throw new InvalidOperationException(
                $"No Set-Cookie: refresh_token header found. Headers: [{string.Join(", ", all)}]");

        return ParseSetCookieHeader(cookieHeader);
    }

    /// <summary>
    /// Decodes the access JWT from the response body and returns the integer
    /// user id from the <c>sub</c> claim.
    /// </summary>
    public int ReadUserIdFromJwt(HttpResponseMessage response)
    {
        var token = ReadAccessJwt(response)
            ?? throw new InvalidOperationException("No accessToken in response body.");

        var handler = new JwtSecurityTokenHandler();
        var jwt = handler.ReadJwtToken(token);
        var sub = jwt.Subject
               ?? jwt.Claims.FirstOrDefault(c => c.Type == JwtRegisteredClaimNames.Sub)?.Value
               ?? throw new InvalidOperationException("JWT has no sub claim.");

        return int.Parse(sub);
    }

    // ── Existing helper — unchanged ────────────────────────────────────────────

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
            new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    // ── T07 helpers ───────────────────────────────────────────────────────────

    /// <summary>
    /// Returns true when the refresh-token row matching <paramref name="rawToken"/>
    /// has a non-null <c>revoked_at</c> value, i.e. the row has been revoked.
    /// </summary>
    public bool IsRevoked(string rawToken)
    {
        var hash = RefreshTokenService.ComputeSha256(rawToken);
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var row = db.RefreshTokens.FirstOrDefault(t => t.TokenHash == hash);
        return row?.RevokedAt is not null;
    }

    /// <summary>
    /// Sends a POST request carrying <paramref name="rawRefreshToken"/> in the
    /// <c>Cookie</c> header. WebApplicationFactory does not persist cookies
    /// between calls automatically, so callers must replay the raw token manually.
    /// </summary>
    public HttpResponseMessage PostWithRefreshCookie(
        HttpClient client,
        string path,
        string rawRefreshToken)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, path);
        request.Headers.Add("Cookie", $"refresh_token={rawRefreshToken}");
        return client.SendAsync(request).GetAwaiter().GetResult();
    }

    // ── Private helpers ────────────────────────────────────────────────────────

    /// <summary>
    /// Minimal Set-Cookie header parser that populates the fields the spec checks.
    /// Handles: name=value; HttpOnly; Secure; SameSite=...; Path=...; Expires=...
    /// </summary>
    private static Cookie ParseSetCookieHeader(string header)
    {
        var parts = header.Split(';', StringSplitOptions.TrimEntries);

        // First part is name=value
        var nameValue = parts[0].Split('=', 2);
        var cookie = new Cookie(nameValue[0].Trim(), nameValue.Length > 1 ? nameValue[1].Trim() : "");

        foreach (var part in parts.Skip(1))
        {
            if (part.Equals("HttpOnly", StringComparison.OrdinalIgnoreCase))
                cookie.HttpOnly = true;
            else if (part.Equals("Secure", StringComparison.OrdinalIgnoreCase))
                cookie.Secure = true;
            else if (part.StartsWith("Path=", StringComparison.OrdinalIgnoreCase))
                cookie.Path = part[5..];
            else if (part.StartsWith("Expires=", StringComparison.OrdinalIgnoreCase)
                     && DateTime.TryParse(part[8..], out var exp))
                cookie.Expires = exp;
            // SameSite: System.Net.Cookie doesn't expose SameSite; spec only checks HttpOnly.
        }

        return cookie;
    }
}
