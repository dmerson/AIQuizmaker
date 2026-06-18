// Thin two-pass coordinator: concept extraction then question generation,
// with a single fill-the-gap retry for any concepts left uncovered after pass 2.
// The caller (endpoint) owns the surrounding DB transaction; this class
// does NOT open or commit any transaction.

namespace QuizMaker.Api.Endpoints.Generation;

using QuizMaker.Api.Models;

/// <summary>
/// Coordinates the two-pass AI generation pipeline for a source:
///   Pass 1 — ConceptExtractor extracts and persists concepts.
///   Pass 2 — QuestionGenerator writes and persists MC questions tagged to each concept.
///   Retry  — If any concepts are still uncovered after pass 2, exactly ONE additional
///             QuestionGenerator call is made for those concepts only. Whatever remains
///             uncovered after the single retry is surfaced in <see cref="GenerationResult.UncoveredConcepts"/>.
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
    /// Two-pass generation with a single fill-the-gap retry. Returns a
    /// <see cref="GenerationResult"/> that includes any concept labels that
    /// remain uncovered after the retry (empty list when fully covered).
    /// Caller owns the surrounding transaction.
    /// </summary>
    public async Task<GenerationResult> GenerateAsync(
        Source source, CancellationToken ct = default)
    {
        var concepts = await _extractor.ExtractAsync(source, ct);
        var questions = (await _generator.GenerateAsync(source, concepts, ct)).ToList();

        // Coverage gap: concepts with no question yet.
        var uncovered = concepts.Where(c => questions.All(q => q.ConceptId != c.Id)).ToList();

        // Exactly ONE fill-the-gap retry for the uncovered concepts only.
        if (uncovered.Count > 0)
        {
            var filled = await _generator.GenerateAsync(source, uncovered, ct);
            questions.AddRange(filled);
            // Recompute what is STILL uncovered after the single retry.
            uncovered = concepts.Where(c => questions.All(q => q.ConceptId != c.Id)).ToList();
        }

        var uncoveredLabels = uncovered.Select(c => c.Label).ToList();
        return new GenerationResult(concepts, questions, uncoveredLabels);
    }
}

/// <summary>
/// Result of <see cref="GenerationOrchestrator.GenerateAsync"/>. Includes all
/// persisted concepts and questions, plus the labels of any concepts that have
/// no question even after the fill-the-gap retry.
/// </summary>
public sealed record GenerationResult(
    IReadOnlyList<Concept> Concepts,
    IReadOnlyList<Question> Questions,
    IReadOnlyList<string> UncoveredConcepts);
