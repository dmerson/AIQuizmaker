// Maps to the `refresh_tokens` table — snake_case via EFCore.NamingConventions.

namespace QuizMaker.Api.Models;

public sealed class RefreshToken
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public required string TokenHash { get; set; }
    public DateTime IssuedAt { get; set; }
    public DateTime ExpiresAt { get; set; }
    public DateTime? RevokedAt { get; set; }   // nullable — intentional optional

    public User User { get; set; } = null!;
}
