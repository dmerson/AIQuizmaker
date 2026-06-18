namespace QuizMaker.Api.Models;

public sealed record SourceDto(
    int Id,
    int UserId,
    string Title,
    string Body,
    DateTime CreatedAt,
    IReadOnlyList<string> UncoveredConcepts = null!);
