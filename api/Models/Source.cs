// Maps to the `sources` table — snake_case via EFCore.NamingConventions.

namespace QuizMaker.Api.Models;

public sealed class Source
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public required string Title { get; set; }
    public required string Body { get; set; }
    public required string Generation { get; set; }   // jsonb, stored as text
    public DateTime CreatedAt { get; set; }

    public User User { get; set; } = null!;
    public ICollection<Concept> Concepts { get; set; } = [];
    public ICollection<Question> Questions { get; set; } = [];
}
