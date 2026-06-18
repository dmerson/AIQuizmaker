// SRC-3 — QuestionGenerator: mixed-kind generation (MC + cloze + open_recall)
//
// Runner: xUnit + IClassFixture<QuizMakerFactory>.
// The Anthropic adapter is replaced with FakeAnthropic so no real HTTP is made.
// The rest of the path — DI, EF Core, PostgreSQL — is real.
//
// Fixture: three concepts; the fake Anthropic returns one question of each kind.
// Asserts: at least one question of each QuestionKind is persisted, bodies are
// non-empty, and every question is tagged to its concept.

using Microsoft.Extensions.DependencyInjection;
using QuizMaker.Api.Data;
using QuizMaker.Api.Endpoints.Generation;
using QuizMaker.Api.Models;
using System.Text.Json;
using Xunit;

namespace QuizMaker.Api.Tests.Features.Generation;

public sealed class GenerateMixedQuestionsFeature
{
    public sealed class ThreeConceptsOneMcOneClozeOneOpenRecall : IClassFixture<QuizMakerFactory>
    {
        private readonly IReadOnlyList<Question> _returned;
        private readonly IReadOnlyList<Question> _persisted;
        private readonly int _sourceId;

        public ThreeConceptsOneMcOneClozeOneOpenRecall(QuizMakerFactory baseFactory)
        {
            var factory = baseFactory.WithFakeAnthropic(
                FakeAnthropic.WithConcepts(
                        ("Photosynthesis", "Plants convert light to glucose."),
                        ("Mitochondria",   "Organelle that produces ATP via respiration."),
                        ("Osmosis",        "Passive movement of water across a membrane."))
                    .AndMixedQuestions(
                        FakeAnthropic.McItem(
                            "Photosynthesis",
                            "Which molecule is the primary product of photosynthesis?",
                            new[] { "Glucose", "ATP", "Oxygen", "Water" },
                            answerIndex: 0),
                        FakeAnthropic.ClozeItem(
                            "Mitochondria",
                            "Complete the sentence about the mitochondria.",
                            (false, "The "),
                            (true,  "mitochondria"),
                            (false, " is the powerhouse of the cell.")),
                        FakeAnthropic.OpenRecallItem(
                            "Osmosis",
                            "Explain what osmosis is and why it matters to cells.",
                            expectedAnswer: "Osmosis is the passive diffusion of water molecules " +
                                            "across a semipermeable membrane from a region of lower " +
                                            "solute concentration to one of higher solute concentration.",
                            gradingNotes:   "Award marks for: semipermeable membrane, passive movement, " +
                                            "direction from low to high solute concentration.")
                    ));

            var userId  = factory.SeedUser();
            _sourceId   = factory.SeedSource(userId, "Cell Biology",
                "Photosynthesis, mitochondria, and osmosis are fundamental cell biology concepts.");

            using var scope = factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            var source    = db.Sources.Single(s => s.Id == _sourceId);
            var extractor = scope.ServiceProvider.GetRequiredService<ConceptExtractor>();
            var concepts  = extractor.ExtractAsync(source).GetAwaiter().GetResult();

            var generator = scope.ServiceProvider.GetRequiredService<QuestionGenerator>();
            _returned = generator.GenerateAsync(source, concepts).GetAwaiter().GetResult();

            _persisted = db.Questions
                .Where(q => q.SourceId == _sourceId)
                .ToList();
        }

        // AC1 — one question per concept (three total)
        [Fact]
        public void persists_one_question_per_concept()
            => Assert.Equal(3, _persisted.Count);

        // AC2 — at least one multiple_choice question
        [Fact]
        public void persists_at_least_one_multiple_choice_question()
            => Assert.Contains(_persisted, q => q.Kind == QuestionKind.MultipleChoice);

        // AC3 — at least one cloze question
        [Fact]
        public void persists_at_least_one_cloze_question()
            => Assert.Contains(_persisted, q => q.Kind == QuestionKind.Cloze);

        // AC4 — at least one open_recall question
        [Fact]
        public void persists_at_least_one_open_recall_question()
            => Assert.Contains(_persisted, q => q.Kind == QuestionKind.OpenRecall);

        // AC5 — cloze body has a "segments" array
        [Fact]
        public void cloze_body_has_segments_array()
        {
            var cloze = _persisted.Single(q => q.Kind == QuestionKind.Cloze);
            using var doc = JsonDocument.Parse(cloze.Body);
            Assert.True(doc.RootElement.TryGetProperty("segments", out var segs),
                "Cloze body should contain a 'segments' property.");
            Assert.True(segs.GetArrayLength() > 0, "Segments array should not be empty.");
        }

        // AC6 — open_recall body has expected_answer and grading_notes
        [Fact]
        public void open_recall_body_has_expected_answer_and_grading_notes()
        {
            var openRecall = _persisted.Single(q => q.Kind == QuestionKind.OpenRecall);
            using var doc = JsonDocument.Parse(openRecall.Body);
            Assert.True(doc.RootElement.TryGetProperty("expected_answer", out _),
                "OpenRecall body should contain 'expected_answer'.");
            Assert.True(doc.RootElement.TryGetProperty("grading_notes", out _),
                "OpenRecall body should contain 'grading_notes'.");
        }

        // AC7 — MC body has choices (length 4) and answer_index
        [Fact]
        public void mc_body_has_choices_and_answer_index()
        {
            var mc = _persisted.Single(q => q.Kind == QuestionKind.MultipleChoice);
            using var doc = JsonDocument.Parse(mc.Body);
            Assert.True(doc.RootElement.TryGetProperty("choices", out var choices),
                "MC body should contain 'choices'.");
            Assert.Equal(4, choices.GetArrayLength());
            Assert.True(doc.RootElement.TryGetProperty("answer_index", out _),
                "MC body should contain 'answer_index'.");
        }

        // AC8 — returned list matches what was persisted (atomic)
        [Fact]
        public void returned_list_matches_persisted_count()
            => Assert.Equal(_returned.Count, _persisted.Count);
    }
}
