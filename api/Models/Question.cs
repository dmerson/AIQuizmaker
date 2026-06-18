// Maps to the `questions` table — snake_case via EFCore.NamingConventions.

namespace QuizMaker.Api.Models;

public sealed class Question
{
    public int Id { get; set; }
    public int SourceId { get; set; }
    public int ConceptId { get; set; }
    public QuestionKind Kind { get; set; }
    public required string Prompt { get; set; }
    public required string Body { get; set; }   // jsonb, stored as text
    public DateTime CreatedAt { get; set; }

    public Source Source { get; set; } = null!;
    public Concept Concept { get; set; } = null!;
    public ICollection<UserQuestion> UserQuestions { get; set; } = [];
}
