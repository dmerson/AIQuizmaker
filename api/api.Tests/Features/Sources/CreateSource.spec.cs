// SRC-1 — Paste text and save it as a source
//
// Runner: xUnit + WebApplicationFactory<Program>. The factory injects a
// fake Anthropic adapter so the test runs offline; the rest of the path —
// auth, validation, EF Core, error mapping — is real.

using System.Net;
using System.Net.Http.Json;
using Xunit;

namespace QuizMaker.Api.Tests.Features.Sources;

public sealed class CreateSourceFeature
{
    public sealed class ValidTextIsAcceptedAndPersisted
        : IClassFixture<QuizMakerFactory>
    {
        private readonly QuizMakerFactory factory;
        private readonly HttpResponseMessage response;
        private readonly SourceDto created;

        public ValidTextIsAcceptedAndPersisted(QuizMakerFactory baseFactory)
        {
            factory = baseFactory.WithFakeAnthropic(FakeAnthropic.OneConceptOneMcQuestion());
            var client = factory.CreateAuthenticatedClient(userId: factory.SeedUser());

            response = client.PostAsJsonAsync("/sources",
                new { text = "Photosynthesis is the process plants use to convert light to chemical energy." })
                .GetAwaiter().GetResult();

            created = response.Content.ReadFromJsonAsync<SourceDto>()
                .GetAwaiter().GetResult()!;
        }

        [Fact] public void responds_with_201_created()
            => Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        [Fact] public void returns_a_source_id_for_the_new_row()
            => Assert.True(created.Id > 0);

        [Fact] public void persists_a_sources_row_owned_by_the_signed_in_user()
            => Assert.Equal(factory.CurrentUserId, factory.LoadSource(created.Id).UserId);

        [Fact] public void persists_the_original_body_text()
            => Assert.StartsWith("Photosynthesis", factory.LoadSource(created.Id).Body);
    }

    public sealed class RejectingInvalidInput
        : IClassFixture<QuizMakerFactory>
    {
        private readonly QuizMakerFactory factory;
        private readonly HttpResponseMessage tooLong;
        private readonly HttpResponseMessage empty;
        private readonly HttpResponseMessage whitespaceOnly;

        public RejectingInvalidInput(QuizMakerFactory baseFactory)
        {
            factory = baseFactory.WithFakeAnthropic(FakeAnthropic.Unused());
            var client = factory.CreateAuthenticatedClient(userId: factory.SeedUser());

            tooLong = client.PostAsJsonAsync("/sources",
                new { text = new string('x', 50_001) }).GetAwaiter().GetResult();
            empty = client.PostAsJsonAsync("/sources",
                new { text = "" }).GetAwaiter().GetResult();
            whitespaceOnly = client.PostAsJsonAsync("/sources",
                new { text = "   \n\t  " }).GetAwaiter().GetResult();
        }

        [Fact] public void over_limit_text_returns_413_payload_too_large()
            => Assert.Equal(HttpStatusCode.RequestEntityTooLarge, tooLong.StatusCode);

        [Fact] public void over_limit_response_echoes_the_configured_limit()
            => Assert.Contains("50000", tooLong.Content.ReadAsStringAsync().GetAwaiter().GetResult());

        [Fact] public void empty_text_returns_400_bad_request()
            => Assert.Equal(HttpStatusCode.BadRequest, empty.StatusCode);

        [Fact] public void whitespace_only_text_returns_400_bad_request()
            => Assert.Equal(HttpStatusCode.BadRequest, whitespaceOnly.StatusCode);
    }
}
