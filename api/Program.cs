using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using QuizMaker.Api.Auth;
using QuizMaker.Api.Data;
using QuizMaker.Api.Endpoints;
using QuizMaker.Api.Endpoints.Generation;
using QuizMaker.Api.Endpoints.Reviews;
using QuizMaker.Api.Endpoints.Questions;
using QuizMaker.Api.Endpoints.Sources;

var builder = WebApplication.CreateBuilder(args);

// ── Centralized exception handler (CC-1) ──────────────────────────────────────
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddProblemDetails(); // required by UseExceptionHandler machinery

// ── CORS — named policy "spa" (CC-1) ─────────────────────────────────────────
// Cors:AllowedOrigins is a string array in config; defaults to localhost:4200.
// AllowAnyOrigin is explicitly forbidden (incompatible with AllowCredentials).
var corsOrigins = builder.Configuration
    .GetSection("Cors:AllowedOrigins")
    .Get<string[]>();
if (corsOrigins is null || corsOrigins.Length == 0)
    corsOrigins = ["http://localhost:4200"];

builder.Services.AddCors(o => o.AddPolicy("spa", p =>
    p.WithOrigins(corsOrigins)
     .AllowAnyHeader()
     .AllowAnyMethod()
     .AllowCredentials()));

// ── Database ──────────────────────────────────────────────────────────────────
// MapEnum registers the PostgreSQL native enum type mappings so Npgsql can
// serialize QuestionKind and ReviewGrade without casting errors.
builder.Services.AddDbContext<AppDbContext>(o =>
    o.UseNpgsql(
        builder.Configuration.GetConnectionString("Default"),
        npgsql => npgsql
            .MapEnum<QuizMaker.Api.Models.QuestionKind>("question_kind")
            .MapEnum<QuizMaker.Api.Models.ReviewGrade>("review_grade"))
     .UseSnakeCaseNamingConvention());

// ── Auth services ─────────────────────────────────────────────────────────────
// Fail fast: JwtTokenService constructor throws if Jwt:Key is missing/too short.
builder.Services.AddSingleton<JwtTokenService>();

// IGoogleTokenVerifier: real impl reads Google:ClientId from config.
// Tests replace this with a fake via WebApplicationFactory.ConfigureServices.
// A config-gated stub (Auth:StubGoogleVerifier=true) lets the local end-to-end
// demo (scripts/demo.ps1) sign in without real Google OAuth. Default is the real
// verifier. The stub is gated on BOTH the flag AND the Development environment,
// so setting the flag in Production is ignored — it can never weaken prod auth.
if (builder.Configuration.GetValue<bool>("Auth:StubGoogleVerifier")
    && builder.Environment.IsDevelopment())
{
    var stubSub   = builder.Configuration["Auth:StubGoogleSub"]   ?? "demo-sub-001";
    var stubEmail = builder.Configuration["Auth:StubGoogleEmail"] ?? "demo@example.com";
    var stubName  = builder.Configuration["Auth:StubGoogleName"]  ?? "Demo User";
    builder.Services.AddSingleton<IGoogleTokenVerifier>(
        new StubGoogleTokenVerifier(stubSub, stubEmail, stubName));
    Console.WriteLine(
        "[WARN] Auth:StubGoogleVerifier is ON — Google sign-in is STUBBED (demo/dev only). " +
        "Do not use this configuration in production.");
}
else
{
    builder.Services.AddSingleton<IGoogleTokenVerifier, GoogleTokenVerifier>();
}

// IAnthropicClient: typed HttpClient binding. Tests replace with FakeAnthropic
// via WebApplicationFactory.ConfigureServices.
// Set the API key via: dotnet user-secrets set "Anthropic:ApiKey" "sk-ant-..." --project api/
builder.Services.AddHttpClient<IAnthropicClient, AnthropicHttpClient>()
    .SetHandlerLifetime(TimeSpan.FromMinutes(5));

// RefreshTokenService is scoped because it takes AppDbContext.
builder.Services.AddScoped<RefreshTokenService>();

// ConceptExtractor is scoped because it takes AppDbContext.
builder.Services.AddScoped<ConceptExtractor>();

// QuestionGenerator is scoped because it takes AppDbContext.
builder.Services.AddScoped<QuestionGenerator>();

// GenerationOrchestrator coordinates the two passes; scoped so it shares the
// same AppDbContext instance as ConceptExtractor and QuestionGenerator.
builder.Services.AddScoped<GenerationOrchestrator>();

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer();

// Configure TokenValidationParameters after DI is ready, using JwtTokenService
// to guarantee issuance and validation use the same key without duplicating reads.
builder.Services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
    .Configure<JwtTokenService>((options, jwtService) =>
    {
        options.TokenValidationParameters = jwtService.BuildValidationParameters();
    });

builder.Services.AddAuthorization();

// ─────────────────────────────────────────────────────────────────────────────
var app = builder.Build();

// Eagerly resolve JwtTokenService so a missing/bad Jwt:Key fails at startup.
app.Services.GetRequiredService<JwtTokenService>();

// CORS is outermost so that responses produced by the exception handler (e.g. a
// 502 ai_unavailable) still carry Access-Control-Allow-Origin and remain readable
// by the cross-origin SPA. Preflight is also handled before auth interference.
app.UseCors("spa");

// UseExceptionHandler wraps the rest of the pipeline so it catches exceptions from
// auth and the endpoints; its response unwinds back out through UseCors above.
app.UseExceptionHandler();

app.UseAuthentication();
app.UseAuthorization();

// ── Endpoints ─────────────────────────────────────────────────────────────────
app.MapGet("/health", () => Results.Ok(new { status = "ok" }))
   .AllowAnonymous();

app.MapGet("/whoami", (ClaimsPrincipal user) =>
{
    var sub = user.FindFirstValue(System.IdentityModel.Tokens.Jwt.JwtRegisteredClaimNames.Sub)
           ?? user.FindFirstValue(ClaimTypes.NameIdentifier);
    var email = user.FindFirstValue(System.IdentityModel.Tokens.Jwt.JwtRegisteredClaimNames.Email)
             ?? user.FindFirstValue(ClaimTypes.Email);
    return Results.Ok(new { sub, email });
})
.RequireAuthorization();

app.MapAuthEndpoints();
app.MapSourcesEndpoints();
app.MapQuestionsEndpoints();
app.MapReviewsEndpoints();

app.Run();

public partial class Program { }
