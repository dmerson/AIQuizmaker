// Response DTO returned by POST /sources after the two-pass generation pipeline.
// The top-level fields Id/UserId/Title/Body/CreatedAt mirror SourceDto so that
// existing callers that deserialize only those fields continue to work.

using System.Text.Json;

namespace QuizMaker.Api.Models;

public sealed record GeneratedSourceDto(
    int Id,
    int UserId,
    string Title,
    string Body,
    DateTime CreatedAt,
    IReadOnlyList<ConceptDto> Concepts,
    IReadOnlyList<QuestionDto> Questions,
    IReadOnlyList<string> UncoveredConcepts);

public sealed record ConceptDto(int Id, string Label, string Summary, int Ordinal);

/// <param name="Kind">Wire value: "multiple_choice" | "cloze" | "open_recall".</param>
/// <param name="Body">Parsed MC body JSON (choices + answer_index); cloned so it
/// survives JsonDocument disposal.</param>
public sealed record QuestionDto(int Id, int ConceptId, string Kind, string Prompt, JsonElement Body);
