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
using QuizMaker.Api.Endpoints.Sources;

var builder = WebApplication.CreateBuilder(args);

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
builder.Services.AddSingleton<IGoogleTokenVerifier, GoogleTokenVerifier>();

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
app.MapReviewsEndpoints();

app.Run();

public partial class Program { }
