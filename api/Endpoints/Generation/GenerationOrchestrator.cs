// Thin two-pass coordinator: concept extraction then question generation.
// The caller (endpoint) owns the surrounding DB transaction; this class
// does NOT open or commit any transaction.

namespace QuizMaker.Api.Endpoints.Generation;

using QuizMaker.Api.Models;

/// <summary>
/// Coordinates the two-pass AI generation pipeline for a source:
///   Pass 1 — ConceptExtractor extracts and persists concepts.
///   Pass 2 — QuestionGenerator writes and persists MC questions tagged to each concept.
/// The surrounding DB transaction is owned by the caller so that the source
/// insert and all generated rows can be committed (or rolled back) atomically.
/// </summary>
public sealed class GenerationOrchestrator
{
    private readonly ConceptExtractor _extractor;
    private readonly QuestionGenerator _generator;

    public GenerationOrchestrator(ConceptExtractor extractor, QuestionGenerator generator)
    {
        _extractor = extractor;
        _generator = generator;
    }

    /// <summary>
    /// Two-pass generation for a persisted source: extract concepts, then write
    /// questions tagged to them. Caller owns the surrounding transaction.
    /// </summary>
    public async Task<(IReadOnlyList<Concept> Concepts, IReadOnlyList<Question> Questions)> GenerateAsync(
        Source source, CancellationToken ct = default)
    {
        var concepts = await _extractor.ExtractAsync(source, ct);
        var questions = await _generator.GenerateAsync(source, concepts, ct);
        return (concepts, questions);
    }
}
