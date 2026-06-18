// Maps to the `concepts` table — snake_case via EFCore.NamingConventions.

namespace QuizMaker.Api.Models;

public sealed class Concept
{
    public int Id { get; set; }
    public int SourceId { get; set; }
    public required string Label { get; set; }
    public required string Summary { get; set; }
    public int Ordinal { get; set; }

    public Source Source { get; set; } = null!;
    public ICollection<Question> Questions { get; set; } = [];
}
