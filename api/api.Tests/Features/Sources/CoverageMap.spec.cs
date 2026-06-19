// MGM-1 / MGM-2 — Per-concept coverage on GET /sources and GET /sources/{id}
//
// MGM-2 AC1: GET /sources/{id} returns per-concept question counts and an
//            uncovered_concepts array naming every concept with zero questions.
// MGM-1 AC1: GET /sources (list) includes coverage summary counts.

using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace QuizMaker.Api.Tests.Features.Sources;

public sealed class CoverageMapFeature
{
    // ── Fully covered source ───────────────────────────────────────────────────

    /// <summary>
    /// When every concept has at least one question, uncovered_concepts must be
    /// empty and each concept's questionCount must be >= 1.
    /// </summary>
    public sealed class FullyCoveredSource : IClassFixture<QuizMakerFactory>
    {
        private readonly JsonElement _detail;

        public FullyCoveredSource(QuizMakerFactory factory)
        {
            // One concept, one MC question — fully covered by definition.
            factory.WithFakeAnthropic(FakeAnthropic.OneConceptOneMcQuestion());
            var client = factory.CreateAuthenticatedClient(factory.SeedUser());

            var postResponse = client.PostAsJsonAsync("/sources",
                new { text = "Photosynthesis converts light to chemical energy in plants." })
                .GetAwaiter().GetResult();

            var posted = postResponse.Content
                .ReadFromJsonAsync<SourceDto>().GetAwaiter().GetResult()!;

            var raw = client.GetStringAsync($"/sources/{posted.Id}").GetAwaiter().GetResult();
            using var doc = JsonDocument.Parse(raw);
            _detail = doc.RootElement.Clone();
        }

        [Fact]
        public void uncovered_concepts_is_empty()
        {
            var uncovered = _detail.GetProperty("uncoveredConcepts");
            Assert.Equal(0, uncovered.GetArrayLength());
        }

        [Fact]
        public void every_concept_has_question_count_at_least_one()
        {
            foreach (var concept in _detail.GetProperty("concepts").EnumerateArray())
                Assert.True(concept.GetProperty("questionCount").GetInt32() >= 1,
                    $"Concept '{concept.GetProperty("label").GetString()}' has questionCount < 1");
        }
    }

    // ── Partially covered source ───────────────────────────────────────────────

    /// <summary>
    /// When the retry also fails to cover Gamma, uncovered_concepts must be non-empty
    /// and contain "Gamma"; Gamma's questionCount must be 0.
    /// </summary>
    public sealed class PartiallyCoveredSource : IClassFixture<QuizMakerFactory>
    {
        private readonly JsonElement _detail;

        public PartiallyCoveredSource(QuizMakerFactory factory)
        {
            // ThreeConceptsRetryAlsoFails: Alpha + Beta covered; Gamma stays uncovered.
            factory.WithFakeAnthropic(FakeAnthropic.ThreeConceptsRetryAlsoFails());
            var client = factory.CreateAuthenticatedClient(factory.SeedUser());

            var postResponse = client.PostAsJsonAsync("/sources",
                new { text = "Alpha, Beta and Gamma are three fundamental concepts." })
                .GetAwaiter().GetResult();

            var posted = postResponse.Content
                .ReadFromJsonAsync<SourceDto>().GetAwaiter().GetResult()!;

            var raw = client.GetStringAsync($"/sources/{posted.Id}").GetAwaiter().GetResult();
            using var doc = JsonDocument.Parse(raw);
            _detail = doc.RootElement.Clone();
        }

        [Fact]
        public void uncovered_concepts_is_non_empty()
        {
            var uncovered = _detail.GetProperty("uncoveredConcepts");
            Assert.True(uncovered.GetArrayLength() > 0,
                "Expected at least one uncovered concept.");
        }

        [Fact]
        public void uncovered_concepts_contains_gamma()
        {
            var labels = _detail.GetProperty("uncoveredConcepts")
                .EnumerateArray()
                .Select(e => e.GetString())
                .ToList();
            Assert.Contains("Gamma", labels);
        }

        [Fact]
        public void gamma_concept_has_question_count_zero()
        {
            var gamma = _detail.GetProperty("concepts")
                .EnumerateArray()
                .FirstOrDefault(c =>
                    c.GetProperty("label").GetString() == "Gamma");

            Assert.Equal(JsonValueKind.Object, gamma.ValueKind);
            Assert.Equal(0, gamma.GetProperty("questionCount").GetInt32());
        }
    }

    // ── List coverage summary ──────────────────────────────────────────────────

    /// <summary>
    /// GET /sources list item for a partially-covered source must reflect
    /// uncoveredConceptCount > 0, the right conceptCount, and the right questionCount.
    /// </summary>
    public sealed class ListCoverageSummary : IClassFixture<QuizMakerFactory>
    {
        private readonly JsonElement _listItem;

        // Expected values derived from ThreeConceptsRetryAlsoFails:
        // 3 concepts (Alpha, Beta, Gamma). First pass covers Alpha + Beta (2 questions).
        // The fill-gap retry is called with only [Gamma] as the concept list, so
        // QuestionGenerator rejects the retry's "Alpha" question (unknown in that scope)
        // and nothing covers Gamma. Total persisted questions = 2.
        private const int ExpectedConceptCount   = 3;
        private const int ExpectedQuestionCount  = 2;  // Qa? (Alpha) + Qb? (Beta)
        private const int ExpectedUncovered      = 1;  // Gamma

        public ListCoverageSummary(QuizMakerFactory factory)
        {
            factory.WithFakeAnthropic(FakeAnthropic.ThreeConceptsRetryAlsoFails());
            var client = factory.CreateAuthenticatedClient(factory.SeedUser());

            client.PostAsJsonAsync("/sources",
                new { text = "Alpha, Beta and Gamma are three fundamental concepts." })
                .GetAwaiter().GetResult();

            var raw = client.GetStringAsync("/sources").GetAwaiter().GetResult();
            using var doc = JsonDocument.Parse(raw);
            var arr = doc.RootElement.Clone();

            // Exactly one source; take first item.
            Assert.Equal(1, arr.GetArrayLength());
            _listItem = arr[0].Clone();
        }

        [Fact]
        public void list_item_has_correct_concept_count()
            => Assert.Equal(ExpectedConceptCount, _listItem.GetProperty("conceptCount").GetInt32());

        [Fact]
        public void list_item_has_correct_question_count()
            => Assert.Equal(ExpectedQuestionCount, _listItem.GetProperty("questionCount").GetInt32());

        [Fact]
        public void list_item_has_uncovered_concept_count_greater_than_zero()
            => Assert.Equal(ExpectedUncovered, _listItem.GetProperty("uncoveredConceptCount").GetInt32());
    }
}
