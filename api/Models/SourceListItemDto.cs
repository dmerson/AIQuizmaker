namespace QuizMaker.Api.Models;

/// <summary>
/// Returned by GET /sources (list). Includes live-computed coverage counts
/// so the caller can surface gaps without fetching the full detail.
/// </summary>
public sealed record SourceListItemDto(
    int      Id,
    string   Title,
    DateTime CreatedAt,
    int      QuestionCount,
    int      ConceptCount,
    int      UncoveredConceptCount);
