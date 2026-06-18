// Refresh-token issuance seam — AUTH-1 (T07 will reuse for rotation)
// Generates a cryptographically random opaque token, stores only its SHA-256 hash.

using System.Security.Cryptography;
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
        // 32 random bytes → base64url raw token
        var rawBytes = RandomNumberGenerator.GetBytes(32);
        var rawToken = Base64UrlEncode(rawBytes);

        // Store only the SHA-256 hash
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

    public static string ComputeSha256(string input)
    {
        var bytes = SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(input));
        return Convert.ToHexStringLower(bytes);
    }

    private static string Base64UrlEncode(byte[] bytes) =>
        Convert.ToBase64String(bytes)
               .TrimEnd('=')
               .Replace('+', '-')
               .Replace('/', '_');
}
