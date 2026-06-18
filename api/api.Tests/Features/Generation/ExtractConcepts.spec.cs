// GEN-1 — ConceptExtractor: ordinal persistence end-to-end
//
// Runner: xUnit + IClassFixture<QuizMakerFactory>.
// The Anthropic adapter is replaced with FakeAnthropic so no real HTTP is made.
// The rest of the path — DI, EF Core, PostgreSQL — is real.

using Microsoft.Extensions.DependencyInjection;
using QuizMaker.Api.Data;
using QuizMaker.Api.Endpoints.Generation;
using QuizMaker.Api.Models;
using Xunit;

namespace QuizMaker.Api.Tests.Features.Generation;

public sealed class ExtractConceptsFeature
{
    public sealed class OrdinalOrderIsPreserved : IClassFixture<QuizMakerFactory>
    {
        private readonly IReadOnlyList<Concept> _concepts;
        private readonly int _sourceId;

        public OrdinalOrderIsPreserved(QuizMakerFactory baseFactory)
        {
            var factory = baseFactory.WithFakeAnthropic(
                FakeAnthropic.WithConcepts(
                    ("Alpha", "First concept"),
                    ("Beta",  "Second concept"),
                    ("Gamma", "Third concept")));

            var userId = factory.SeedUser();
            _sourceId = factory.SeedSource(userId, "Test passage", "Some body text about Alpha Beta Gamma.");

            using var scope = factory.Services.CreateScope();
            var db      = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var source  = db.Sources.Single(s => s.Id == _sourceId);
            var extractor = scope.ServiceProvider.GetRequiredService<ConceptExtractor>();
            extractor.ExtractAsync(source).GetAwaiter().GetResult();

            // Load persisted concepts ordered by ordinal for assertions.
            _concepts = db.Concepts
                .Where(c => c.SourceId == _sourceId)
                .OrderBy(c => c.Ordinal)
                .ToList();
        }

        [Fact]
        public void persists_all_three_concepts()
            => Assert.Equal(3, _concepts.Count);

        [Fact]
        public void assigns_ordinal_one_to_first()
            => Assert.Equal(1, _concepts.Single(c => c.Label == "Alpha").Ordinal);

        [Fact]
        public void assigns_ordinal_three_to_last()
            => Assert.Equal(3, _concepts.Single(c => c.Label == "Gamma").Ordinal);

        [Fact]
        public void preserves_label_text()
            => Assert.Equal("Alpha", _concepts[0].Label);

        [Fact]
        public void preserves_summary_text()
            => Assert.Equal("First concept", _concepts[0].Summary);

        [Fact]
        public void links_concepts_to_the_source()
            => Assert.All(_concepts, c => Assert.Equal(_sourceId, c.SourceId));
    }
}
