// Maps to the `users` table — snake_case via EFCore.NamingConventions.

namespace QuizMaker.Api.Models;

public sealed class User
{
    public int Id { get; set; }
    public required string GoogleSub { get; set; }
    public required string Email { get; set; }
    public required string DisplayName { get; set; }
    public DateTime CreatedAt { get; set; }

    public ICollection<RefreshToken> RefreshTokens { get; set; } = [];
    public ICollection<Source> Sources { get; set; } = [];
    public ICollection<UserQuestion> UserQuestions { get; set; } = [];
}
