// Refresh-token issuance seam — AUTH-1 (T07: rotation + revocation added)
// Generates a cryptographically random opaque token, stores only its SHA-256 hash.

using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using QuizMaker.Api.Data;
using QuizMaker.Api.Models;

namespace QuizMaker.Api.Auth;

public sealed class RefreshTokenService(AppDbContext db)
{
    private const int RefreshTokenDays = 14;

    /// <summary>
    /// Creates a refresh-token row for <paramref name="userId"/> in the DB and
    /// returns the raw (unhashed) token to be set in the cookie.
    /// </summary>
    public async Task<string> IssueAsync(int userId)
    {
        var rawToken = GenerateRawToken();
        var hash = ComputeSha256(rawToken);

        var now = DateTime.UtcNow;
        var record = new RefreshToken
        {
            UserId    = userId,
            TokenHash = hash,
            IssuedAt  = now,
            ExpiresAt = now.AddDays(RefreshTokenDays),
            RevokedAt = null,
        };

        db.RefreshTokens.Add(record);
        await db.SaveChangesAsync();

        return rawToken;
    }

    /// <summary>
    /// Looks up an existing valid (non-revoked, non-expired) refresh-token row by
    /// hashing <paramref name="rawToken"/>. Returns null if absent, revoked, or expired.
    /// </summary>
    public async Task<RefreshToken?> FindValidAsync(string rawToken)
    {
        var hash = ComputeSha256(rawToken);
        var row = await db.RefreshTokens
            .Include(t => t.User)
            .FirstOrDefaultAsync(t => t.TokenHash == hash);

        if (row is null) return null;
        if (row.RevokedAt is not null) return null;
        if (row.ExpiresAt <= DateTime.UtcNow) return null;

        return row;
    }

    /// <summary>
    /// Rotates a refresh token: revokes <paramref name="oldRow"/> and issues a new
    /// token for the same user. Returns the new raw token.
    /// </summary>
    public async Task<string> RotateAsync(RefreshToken oldRow)
    {
        oldRow.RevokedAt = DateTime.UtcNow;

        var newRaw = GenerateRawToken();
        var newHash = ComputeSha256(newRaw);
        var now = DateTime.UtcNow;

        var newRow = new RefreshToken
        {
            UserId    = oldRow.UserId,
            TokenHash = newHash,
            IssuedAt  = now,
            ExpiresAt = now.AddDays(RefreshTokenDays),
            RevokedAt = null,
        };

        db.RefreshTokens.Add(newRow);
        await db.SaveChangesAsync();

        return newRaw;
    }

    /// <summary>
    /// Revokes the refresh-token row matching <paramref name="rawToken"/> if it
    /// exists and is not already revoked. Idempotent: no-op if missing or already revoked.
    /// </summary>
    public async Task RevokeIfExistsAsync(string rawToken)
    {
        var hash = ComputeSha256(rawToken);
        var row = await db.RefreshTokens
            .FirstOrDefaultAsync(t => t.TokenHash == hash);

        if (row is null || row.RevokedAt is not null) return;

        row.RevokedAt = DateTime.UtcNow;
        await db.SaveChangesAsync();
    }

    public static string ComputeSha256(string input)
    {
        var bytes = SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(input));
        return Convert.ToHexStringLower(bytes);
    }

    private static string GenerateRawToken()
    {
        // 32 random bytes → base64url raw token
        var rawBytes = RandomNumberGenerator.GetBytes(32);
        return Base64UrlEncode(rawBytes);
    }

    private static string Base64UrlEncode(byte[] bytes) =>
        Convert.ToBase64String(bytes)
               .TrimEnd('=')
               .Replace('+', '-')
               .Replace('/', '_');
}
