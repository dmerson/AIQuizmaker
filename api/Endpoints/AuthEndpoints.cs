// Auth endpoints — AUTH-1, AUTH-2, AUTH-3
// POST /auth/google/callback — verifies Google id-token, upserts user, mints JWT,
//   creates refresh-token row and sets HttpOnly cookie.
// POST /auth/refresh          — rotates refresh token, returns new access JWT.
// POST /auth/signout          — revokes refresh token, clears cookie.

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

        app.MapPost("/auth/refresh", HandleRefresh)
           .AllowAnonymous();

        app.MapPost("/auth/signout", HandleSignOut)
           .AllowAnonymous();

        return app;
    }

    // ── POST /auth/google/callback ────────────────────────────────────────────

    private static async Task<IResult> HandleGoogleCallback(
        GoogleCallbackRequest request,
        IGoogleTokenVerifier verifier,
        AppDbContext db,
        JwtTokenService jwtService,
        RefreshTokenService refreshTokenService,
        HttpContext http)
    {
        // T07 follow-up: guard null/empty idToken before calling verifier
        // (null threw ArgumentNullException → 500; now correctly 401).
        if (string.IsNullOrEmpty(request.IdToken))
            return Results.Unauthorized();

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
        SetRefreshCookie(http, rawRefreshToken);

        var responseBody = new { accessToken };

        return isNew
            ? Results.Created("/auth/google/callback", responseBody)
            : Results.Ok(responseBody);
    }

    // ── POST /auth/refresh ────────────────────────────────────────────────────

    private static async Task<IResult> HandleRefresh(
        RefreshTokenService refreshTokenService,
        JwtTokenService jwtService,
        HttpContext http)
    {
        var rawToken = http.Request.Cookies[RefreshTokenCookieName];
        if (string.IsNullOrEmpty(rawToken))
            return Results.Unauthorized();

        var row = await refreshTokenService.FindValidAsync(rawToken);
        if (row is null)
            return Results.Unauthorized();

        // Rotate: revoke old row, issue new row, set new cookie
        var newRawToken = await refreshTokenService.RotateAsync(row);
        SetRefreshCookie(http, newRawToken);

        // Mint new access JWT for the same user
        var accessToken = jwtService.CreateAccessToken(row.User.Id, row.User.Email);

        return Results.Ok(new { accessToken });
    }

    // ── POST /auth/signout ────────────────────────────────────────────────────

    private static async Task<IResult> HandleSignOut(
        RefreshTokenService refreshTokenService,
        HttpContext http)
    {
        var rawToken = http.Request.Cookies[RefreshTokenCookieName];
        if (!string.IsNullOrEmpty(rawToken))
            await refreshTokenService.RevokeIfExistsAsync(rawToken);

        // Clear the cookie by appending an expired replacement with the same flags
        http.Response.Cookies.Append(RefreshTokenCookieName, string.Empty, new CookieOptions
        {
            HttpOnly  = true,
            Secure    = true,
            SameSite  = SameSiteMode.Strict,
            Path      = "/auth",
            Expires   = DateTimeOffset.UnixEpoch,
        });

        return Results.Ok();
    }

    // ── Shared helpers ────────────────────────────────────────────────────────

    private static void SetRefreshCookie(HttpContext http, string rawToken)
    {
        http.Response.Cookies.Append(RefreshTokenCookieName, rawToken, new CookieOptions
        {
            HttpOnly  = true,
            Secure    = true,
            SameSite  = SameSiteMode.Strict,
            Path      = "/auth",
            Expires   = DateTimeOffset.UtcNow.AddDays(RefreshTokenDays),
        });
    }

    private sealed record GoogleCallbackRequest(string? IdToken);
}
