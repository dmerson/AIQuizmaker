// SRC-3 — QuestionGenerator: MC question generation + persistence end-to-end
//
// Runner: xUnit + IClassFixture<QuizMakerFactory>.
// The Anthropic adapter is replaced with FakeAnthropic so no real HTTP is made.
// The rest of the path — DI, EF Core, PostgreSQL — is real.

using Microsoft.Extensions.DependencyInjection;
using QuizMaker.Api.Data;
using QuizMaker.Api.Endpoints.Generation;
using QuizMaker.Api.Models;
using System.Text.Json;
using Xunit;

namespace QuizMaker.Api.Tests.Features.Generation;

public sealed class GenerateMcQuestionsFeature
{
    public sealed class TwoConceptsTwoMcQuestions : IClassFixture<QuizMakerFactory>
    {
        private readonly IReadOnlyList<Question> _returned;
        private readonly IReadOnlyList<Question> _persisted;
        private readonly int _sourceId;
        private readonly int _alphaConceptId;
        private readonly int _betaConceptId;

        public TwoConceptsTwoMcQuestions(QuizMakerFactory baseFactory)
        {
            var factory = baseFactory.WithFakeAnthropic(
                FakeAnthropic.WithConcepts(
                        ("Alpha", "The first concept."),
                        ("Beta",  "The second concept."))
                    .AndMcQuestions(
                        ("Alpha", "What is alpha?", new[] { "a1", "a2", "a3", "a4" }, 0),
                        ("Beta",  "What is beta?",  new[] { "b1", "b2", "b3", "b4" }, 2)));

            var userId  = factory.SeedUser();
            _sourceId   = factory.SeedSource(userId, "Test passage", "Body text about Alpha and Beta.");

            using var scope = factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            var source    = db.Sources.Single(s => s.Id == _sourceId);
            var extractor = scope.ServiceProvider.GetRequiredService<ConceptExtractor>();
            var concepts  = extractor.ExtractAsync(source).GetAwaiter().GetResult();

            _alphaConceptId = concepts.Single(c => c.Label == "Alpha").Id;
            _betaConceptId  = concepts.Single(c => c.Label == "Beta").Id;

            var generator = scope.ServiceProvider.GetRequiredService<QuestionGenerator>();
            _returned = generator.GenerateAsync(source, concepts).GetAwaiter().GetResult();

            _persisted = db.Questions
                .Where(q => q.SourceId == _sourceId)
                .ToList();
        }

        // AC1 — questions generated and persisted
        [Fact]
        public void persists_one_question_per_concept()
            => Assert.Equal(2, _persisted.Count);

        // AC2 — every question's kind is in the allowed set
        [Fact]
        public void every_question_kind_is_multiple_choice()
            => Assert.All(_persisted, q => Assert.Equal(QuestionKind.MultipleChoice, q.Kind));

        // Tags each question to its concept by label
        [Fact]
        public void tags_each_question_to_its_concept()
        {
            var alphaQuestion = _persisted.Single(q => q.ConceptId == _alphaConceptId);
            var betaQuestion  = _persisted.Single(q => q.ConceptId == _betaConceptId);
            Assert.Equal(_alphaConceptId, alphaQuestion.ConceptId);
            Assert.Equal(_betaConceptId,  betaQuestion.ConceptId);
        }

        // Prompt text is persisted correctly
        [Fact]
        public void persists_the_question_prompt()
        {
            var alphaQuestion = _persisted.Single(q => q.ConceptId == _alphaConceptId);
            Assert.Equal("What is alpha?", alphaQuestion.Prompt);
        }

        // Body JSON has choices (length 4) and answer_index
        [Fact]
        public void persists_mc_body_with_choices_and_answer_index()
        {
            var alphaQuestion = _persisted.Single(q => q.ConceptId == _alphaConceptId);
            using var doc = JsonDocument.Parse(alphaQuestion.Body);
            var root = doc.RootElement;

            Assert.True(root.TryGetProperty("choices", out var choices),
                "Body JSON should have a 'choices' property.");
            Assert.Equal(4, choices.GetArrayLength());

            Assert.True(root.TryGetProperty("answer_index", out var answerIndex),
                "Body JSON should have an 'answer_index' property.");
            Assert.Equal(0, answerIndex.GetInt32());
        }

        // AC3 — atomic persistence: all questions queryable after GenerateAsync returns
        [Fact]
        public void persists_all_questions_atomically()
            => Assert.Equal(_returned.Count, _persisted.Count);
    }
}
