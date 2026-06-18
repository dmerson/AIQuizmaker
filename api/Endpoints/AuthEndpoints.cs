// Auth endpoints — AUTH-1
// POST /auth/google/callback — verifies Google id-token, upserts user, mints JWT,
// creates refresh-token row and sets HttpOnly cookie.

using Microsoft.EntityFrameworkCore;
using QuizMaker.Api.Auth;
using QuizMaker.Api.Data;
using QuizMaker.Api.Models;

namespace QuizMaker.Api.Endpoints;

public static class AuthEndpoints
{
    private const string RefreshTokenCookieName = "refresh_token";
    private const int RefreshTokenDays = 14;

    public static IEndpointRouteBuilder MapAuthEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPost("/auth/google/callback", HandleGoogleCallback)
           .AllowAnonymous();

        return app;
    }

    private static async Task<IResult> HandleGoogleCallback(
        GoogleCallbackRequest request,
        IGoogleTokenVerifier verifier,
        AppDbContext db,
        JwtTokenService jwtService,
        RefreshTokenService refreshTokenService,
        HttpContext http)
    {
        var identity = await verifier.VerifyAsync(request.IdToken);
        if (identity is null)
            return Results.Unauthorized();

        // Upsert by google_sub
        var existing = await db.Users
            .FirstOrDefaultAsync(u => u.GoogleSub == identity.GoogleSub);

        bool isNew = existing is null;
        User user;

        if (isNew)
        {
            user = new User
            {
                GoogleSub   = identity.GoogleSub,
                Email       = identity.Email,
                DisplayName = identity.DisplayName,
            };
            db.Users.Add(user);
            await db.SaveChangesAsync();
        }
        else
        {
            user = existing!;
        }

        // Mint access JWT
        var accessToken = jwtService.CreateAccessToken(user.Id, user.Email);

        // Issue refresh token row + cookie
        var rawRefreshToken = await refreshTokenService.IssueAsync(user.Id);

        var cookieOptions = new CookieOptions
        {
            HttpOnly  = true,
            Secure    = true,
            SameSite  = SameSiteMode.Strict,
            Path      = "/auth",
            Expires   = DateTimeOffset.UtcNow.AddDays(RefreshTokenDays),
        };
        http.Response.Cookies.Append(RefreshTokenCookieName, rawRefreshToken, cookieOptions);

        var responseBody = new { accessToken };

        return isNew
            ? Results.Created("/auth/google/callback", responseBody)
            : Results.Ok(responseBody);
    }

    private sealed record GoogleCallbackRequest(string IdToken);
}
