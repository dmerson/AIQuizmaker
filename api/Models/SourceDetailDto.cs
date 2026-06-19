using System.Text.Json;

namespace QuizMaker.Api.Models;

/// <summary>
/// Returned by GET /sources/{id}. Includes concepts ordered by ordinal,
/// all questions, per-concept question counts, and the list of concept
/// labels with zero questions (uncovered_concepts).
/// </summary>
public sealed record SourceDetailDto(
    int                              Id,
    int                              UserId,
    string                           Title,
    string                           Body,
    DateTime                         CreatedAt,
    IReadOnlyList<ConceptCoverageDto> Concepts,
    IReadOnlyList<QuestionDto>        Questions,
    IReadOnlyList<string>             UncoveredConcepts);

/// <summary>
/// A concept with its live question count for GET /sources/{id}.
/// </summary>
public sealed record ConceptCoverageDto(
    int    Id,
    string Label,
    string Summary,
    int    Ordinal,
    int    QuestionCount);
