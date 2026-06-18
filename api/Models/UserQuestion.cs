// Maps to the `user_questions` table — snake_case via EFCore.NamingConventions.
// Composite PK: (user_id, question_id).

namespace QuizMaker.Api.Models;

public sealed class UserQuestion
{
    public int UserId { get; set; }
    public int QuestionId { get; set; }
    public float EaseFactor { get; set; }
    public int IntervalDays { get; set; }
    public int Repetitions { get; set; }
    public int Lapses { get; set; }
    public DateTime? LastReviewedAt { get; set; }
    public DateTime NextReviewAt { get; set; }

    public User User { get; set; } = null!;
    public Question Question { get; set; } = null!;
}
