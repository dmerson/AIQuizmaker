// SRC-5 — AI failure handling: transport failure and schema-invalid response
//
// Scenario A (AC1): When the AI transport fails, POST /sources returns 502
//   with code "ai_unavailable" and NO source row is persisted.
// Scenario B (AC2): When the AI returns an invalid response (missing required
//   array property, even after one retry), POST /sources returns 502 with
//   code "ai_invalid_response" and NO source row is persisted.

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace QuizMaker.Api.Tests.Features.Sources;

public sealed class AiFailureHandlingFeature
{
    // ── Scenario A — transport failure → ai_unavailable ──────────────────────

    public sealed class TransportFailureReturnsAiUnavailable
        : IClassFixture<QuizMakerFactory>
    {
        private readonly QuizMakerFactory _factory;
        private readonly HttpResponseMessage _response;
        private readonly string _body;

        public TransportFailureReturnsAiUnavailable(QuizMakerFactory baseFactory)
        {
            _factory = baseFactory.WithFakeAnthropic(FakeAnthropic.TransportFailure());
            var client = _factory.CreateAuthenticatedClient(_factory.SeedUser());

            _response = client.PostAsJsonAsync("/sources",
                new { text = "Photosynthesis is the process plants use to convert light into chemical energy." })
                .GetAwaiter().GetResult();

            _body = _response.Content.ReadAsStringAsync().GetAwaiter().GetResult();
        }

        [Fact]
        public void responds_502()
            => Assert.Equal(502, (int)_response.StatusCode);

        [Fact]
        public void error_code_is_ai_unavailable()
        {
            using var doc = JsonDocument.Parse(_body);
            Assert.Equal("ai_unavailable", doc.RootElement.GetProperty("code").GetString());
        }

        [Fact]
        public void no_source_row_is_created()
            => Assert.Equal(0, _factory.CountSources());
    }

    // ── Scenario B — invalid schema response → ai_invalid_response ───────────

    public sealed class InvalidConceptsResponseReturnsAiInvalidResponse
        : IClassFixture<QuizMakerFactory>
    {
        private readonly QuizMakerFactory _factory;
        private readonly HttpResponseMessage _response;
        private readonly string _body;

        public InvalidConceptsResponseReturnsAiInvalidResponse(QuizMakerFactory baseFactory)
        {
            _factory = baseFactory.WithFakeAnthropic(FakeAnthropic.InvalidConceptsResponse());
            var client = _factory.CreateAuthenticatedClient(_factory.SeedUser());

            _response = client.PostAsJsonAsync("/sources",
                new { text = "Mitosis is a type of cell division that produces two identical daughter cells." })
                .GetAwaiter().GetResult();

            _body = _response.Content.ReadAsStringAsync().GetAwaiter().GetResult();
        }

        [Fact]
        public void responds_502()
            => Assert.Equal(502, (int)_response.StatusCode);

        [Fact]
        public void error_code_is_ai_invalid_response()
        {
            using var doc = JsonDocument.Parse(_body);
            Assert.Equal("ai_invalid_response", doc.RootElement.GetProperty("code").GetString());
        }

        [Fact]
        public void no_source_row_is_created()
            => Assert.Equal(0, _factory.CountSources());
    }
}
