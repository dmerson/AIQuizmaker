using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using QuizMaker.Api.Auth;
using QuizMaker.Api.Data;

var builder = WebApplication.CreateBuilder(args);

// ── Database ──────────────────────────────────────────────────────────────────
builder.Services.AddDbContext<AppDbContext>(o =>
    o.UseNpgsql(builder.Configuration.GetConnectionString("Default"))
     .UseSnakeCaseNamingConvention());

// ── JWT ───────────────────────────────────────────────────────────────────────
// Fail fast: JwtTokenService constructor throws if Jwt:Key is missing/too short.
builder.Services.AddSingleton<JwtTokenService>();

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

app.Run();

public partial class Program { }
