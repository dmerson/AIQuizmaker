// MGM-1 / MGM-2 / AUTH-4 — List and read sources
//
// MGM-1 AC1: GET /sources returns sources ordered newest-first.
// MGM-2 AC2: GET /sources/{id} for another user's source returns 404.
// AUTH-4 AC2: Unauthenticated GET /sources and GET /sources/{id} return 401.

using System.Net;
using System.Net.Http.Json;
using Xunit;

namespace QuizMaker.Api.Tests.Features.Sources;

public sealed class ListAndReadSourcesFeature
{
    // ── Happy path ─────────────────────────────────────────────────────────────

    public sealed class SourcesAreReturnedNewestFirst : IClassFixture<QuizMakerFactory>
    {
        private readonly List<SourceDto> _sources;
        private readonly int _firstPostedId;
        private readonly int _secondPostedId;

        public SourcesAreReturnedNewestFirst(QuizMakerFactory factory)
        {
            // POST /sources now runs two-pass generation, so the fake must supply
            // both ReturnConcepts and ReturnQuestions responses.
            factory.WithFakeAnthropic(FakeAnthropic.OneConceptOneMcQuestion());
            var userId = factory.SeedUser();
            var client = factory.CreateAuthenticatedClient(userId);

            // POST two sources; the second one will have the higher id.
            var r1 = client.PostAsJsonAsync("/sources",
                new { text = "Photosynthesis converts light to chemical energy in plants." })
                .GetAwaiter().GetResult();
            var dto1 = r1.Content.ReadFromJsonAsync<SourceDto>().GetAwaiter().GetResult()!;
            _firstPostedId = dto1.Id;

            var r2 = client.PostAsJsonAsync("/sources",
                new { text = "Mitosis is the process of eukaryotic cell division." })
                .GetAwaiter().GetResult();
            var dto2 = r2.Content.ReadFromJsonAsync<SourceDto>().GetAwaiter().GetResult()!;
            _secondPostedId = dto2.Id;

            var listResponse = client.GetAsync("/sources").GetAwaiter().GetResult();
            _sources = listResponse.Content
                .ReadFromJsonAsync<List<SourceDto>>().GetAwaiter().GetResult()!;
        }

        [Fact]
        public void returns_both_sources()
            => Assert.Equal(2, _sources.Count);

        [Fact]
        public void most_recently_created_source_is_first()
            => Assert.Equal(_secondPostedId, _sources[0].Id);

        [Fact]
        public void oldest_source_is_last()
            => Assert.Equal(_firstPostedId, _sources[1].Id);
    }

    // ── Ownership guard ────────────────────────────────────────────────────────

    public sealed class AnotherUsersSourceIsNotVisible : IClassFixture<QuizMakerFactory>
    {
        private readonly HttpResponseMessage _response;

        public AnotherUsersSourceIsNotVisible(QuizMakerFactory factory)
        {
            // POST /sources now runs two-pass generation, so the fake must supply
            // both ReturnConcepts and ReturnQuestions responses.
            factory.WithFakeAnthropic(FakeAnthropic.OneConceptOneMcQuestion());

            var userAId = factory.SeedUser(
                googleSub:   "sub-user-a",
                email:       "user-a@example.com",
                displayName: "User A");

            var userBId = factory.SeedUser(
                googleSub:   "sub-user-b",
                email:       "user-b@example.com",
                displayName: "User B");

            // User B creates a source.
            var clientB = factory.CreateAuthenticatedClient(userBId);
            var postResponse = clientB.PostAsJsonAsync("/sources",
                new { text = "Gravitational waves are ripples in spacetime curvature." })
                .GetAwaiter().GetResult();
            var dto = postResponse.Content.ReadFromJsonAsync<SourceDto>().GetAwaiter().GetResult()!;

            // User A attempts to read User B's source.
            var clientA = factory.CreateAuthenticatedClient(userAId);
            _response = clientA.GetAsync($"/sources/{dto.Id}").GetAwaiter().GetResult();
        }

        [Fact]
        public void returns_404_not_found()
            => Assert.Equal(HttpStatusCode.NotFound, _response.StatusCode);
    }

    // ── Auth guard ─────────────────────────────────────────────────────────────

    public sealed class UnauthenticatedAccessIsRejected : IClassFixture<QuizMakerFactory>
    {
        private readonly HttpResponseMessage _listResponse;
        private readonly HttpResponseMessage _getByIdResponse;

        public UnauthenticatedAccessIsRejected(QuizMakerFactory factory)
        {
            factory.WithFakeAnthropic(FakeAnthropic.Unused());
            var client = factory.CreateClient(); // no Authorization header

            _listResponse    = client.GetAsync("/sources").GetAwaiter().GetResult();
            _getByIdResponse = client.GetAsync("/sources/1").GetAwaiter().GetResult();
        }

        [Fact]
        public void list_endpoint_returns_401_without_jwt()
            => Assert.Equal(HttpStatusCode.Unauthorized, _listResponse.StatusCode);

        [Fact]
        public void get_by_id_endpoint_returns_401_without_jwt()
            => Assert.Equal(HttpStatusCode.Unauthorized, _getByIdResponse.StatusCode);
    }
}
