// SRC-4 — System auto-retries when concepts are uncovered
//
// Drives POST /sources with a faked Anthropic adapter rigged to leave one
// concept uncovered on the first pass, then either fill it on retry (AC1)
// or stubbornly leave it (AC2).

using System.Net;
using System.Net.Http.Json;
using Xunit;

namespace QuizMaker.Api.Tests.Features.Sources;

public sealed class SourceCoverageFeature
{
    public sealed class OneAutomaticFillTheGapRetry
        : IClassFixture<QuizMakerFactory>
    {
        private readonly QuizMakerFactory factory;
        private readonly FakeAnthropic fake;
        private readonly SourceDto created;

        public OneAutomaticFillTheGapRetry(QuizMakerFactory baseFactory)
        {
            fake = FakeAnthropic.ThreeConceptsCoverTwoOnFirstPassFillRestOnRetry();
            factory = baseFactory.WithFakeAnthropic(fake);
            var client = factory.CreateAuthenticatedClient(userId: factory.SeedUser());

            var response = client.PostAsJsonAsync("/sources",
                new { text = "Mitosis is a process of cell division ..." })
                .GetAwaiter().GetResult();
            created = response.Content.ReadFromJsonAsync<SourceDto>().GetAwaiter().GetResult()!;
        }

        [Fact] public void retry_pass_was_invoked_exactly_once()
            => Assert.Equal(1, fake.FillGapCallCount);

        [Fact] public void every_concept_has_at_least_one_question_after_retry()
            => Assert.True(factory.LoadConcepts(created.Id).All(c =>
                factory.LoadQuestions(created.Id).Any(q => q.ConceptId == c.Id)));

        [Fact] public void no_uncovered_concepts_are_reported()
            => Assert.Empty(created.UncoveredConcepts);
    }

    public sealed class StubbornGapIsSurfacedNotHidden
        : IClassFixture<QuizMakerFactory>
    {
        private readonly QuizMakerFactory factory;
        private readonly HttpResponseMessage response;
        private readonly SourceDto created;

        public StubbornGapIsSurfacedNotHidden(QuizMakerFactory baseFactory)
        {
            factory = baseFactory.WithFakeAnthropic(
                FakeAnthropic.ThreeConceptsRetryAlsoFails());
            var client = factory.CreateAuthenticatedClient(userId: factory.SeedUser());

            response = client.PostAsJsonAsync("/sources",
                new { text = "Photosynthesis ..." }).GetAwaiter().GetResult();
            created = response.Content.ReadFromJsonAsync<SourceDto>().GetAwaiter().GetResult()!;
        }

        [Fact] public void responds_with_201_created_anyway()
            => Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        [Fact] public void persists_the_source_despite_the_remaining_gap()
            => Assert.NotNull(factory.LoadSource(created.Id));

        [Fact] public void surfaces_uncovered_concept_labels_in_the_response()
            => Assert.NotEmpty(created.UncoveredConcepts);
    }
}
