// CC-1 — Centralized error shape and CORS
//
// Every documented error code is produced on its canonical failure path.
// CORS preflight succeeds only for allowed origins; disallowed origins get no header.

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace QuizMaker.Api.Tests.Features.CrossCutting;

public sealed class ErrorShapeFeature
{
    // ── text_required (400) ──────────────────────────────────────────────────

    public sealed class TextRequiredReturns400 : IClassFixture<QuizMakerFactory>
    {
        private readonly HttpResponseMessage _response;
        private readonly string _body;

        public TextRequiredReturns400(QuizMakerFactory baseFactory)
        {
            var factory = baseFactory.WithFakeAnthropic(FakeAnthropic.Unused());
            var client = factory.CreateAuthenticatedClient(factory.SeedUser());

            _response = client.PostAsJsonAsync("/sources", new { text = "" })
                .GetAwaiter().GetResult();
            _body = _response.Content.ReadAsStringAsync().GetAwaiter().GetResult();
        }

        [Fact]
        public void responds_400()
            => Assert.Equal(HttpStatusCode.BadRequest, _response.StatusCode);

        [Fact]
        public void code_is_text_required()
        {
            using var doc = JsonDocument.Parse(_body);
            Assert.Equal("text_required", doc.RootElement.GetProperty("code").GetString());
        }
    }

    // ── text_too_long (413) ──────────────────────────────────────────────────

    public sealed class TextTooLongReturns413 : IClassFixture<QuizMakerFactory>
    {
        private readonly HttpResponseMessage _response;
        private readonly string _body;

        public TextTooLongReturns413(QuizMakerFactory baseFactory)
        {
            var factory = baseFactory.WithFakeAnthropic(FakeAnthropic.Unused());
            var client = factory.CreateAuthenticatedClient(factory.SeedUser());

            _response = client.PostAsJsonAsync("/sources", new { text = new string('x', 50_001) })
                .GetAwaiter().GetResult();
            _body = _response.Content.ReadAsStringAsync().GetAwaiter().GetResult();
        }

        [Fact]
        public void responds_413()
            => Assert.Equal(413, (int)_response.StatusCode);

        [Fact]
        public void code_is_text_too_long()
        {
            using var doc = JsonDocument.Parse(_body);
            Assert.Equal("text_too_long", doc.RootElement.GetProperty("code").GetString());
        }
    }

    // ── ai_unavailable (502) — transport failure + rollback ──────────────────

    public sealed class AiUnavailableReturns502 : IClassFixture<QuizMakerFactory>
    {
        private readonly QuizMakerFactory _factory;
        private readonly HttpResponseMessage _response;
        private readonly string _body;

        public AiUnavailableReturns502(QuizMakerFactory baseFactory)
        {
            _factory = baseFactory.WithFakeAnthropic(FakeAnthropic.TransportFailure());
            var client = _factory.CreateAuthenticatedClient(_factory.SeedUser());

            _response = client.PostAsJsonAsync("/sources",
                new { text = "Photosynthesis is the process plants use to convert light into energy." })
                .GetAwaiter().GetResult();
            _body = _response.Content.ReadAsStringAsync().GetAwaiter().GetResult();
        }

        [Fact]
        public void responds_502()
            => Assert.Equal(502, (int)_response.StatusCode);

        [Fact]
        public void code_is_ai_unavailable()
        {
            using var doc = JsonDocument.Parse(_body);
            Assert.Equal("ai_unavailable", doc.RootElement.GetProperty("code").GetString());
        }

        [Fact]
        public void no_source_row_created()
            => Assert.Equal(0, _factory.CountSources());
    }

    // ── ai_invalid_response (502) — schema mismatch + rollback ───────────────

    public sealed class AiInvalidResponseReturns502 : IClassFixture<QuizMakerFactory>
    {
        private readonly QuizMakerFactory _factory;
        private readonly HttpResponseMessage _response;
        private readonly string _body;

        public AiInvalidResponseReturns502(QuizMakerFactory baseFactory)
        {
            _factory = baseFactory.WithFakeAnthropic(FakeAnthropic.InvalidConceptsResponse());
            var client = _factory.CreateAuthenticatedClient(_factory.SeedUser());

            _response = client.PostAsJsonAsync("/sources",
                new { text = "Mitosis is a type of cell division producing two identical daughter cells." })
                .GetAwaiter().GetResult();
            _body = _response.Content.ReadAsStringAsync().GetAwaiter().GetResult();
        }

        [Fact]
        public void responds_502()
            => Assert.Equal(502, (int)_response.StatusCode);

        [Fact]
        public void code_is_ai_invalid_response()
        {
            using var doc = JsonDocument.Parse(_body);
            Assert.Equal("ai_invalid_response", doc.RootElement.GetProperty("code").GetString());
        }

        [Fact]
        public void no_source_row_created()
            => Assert.Equal(0, _factory.CountSources());
    }

    // ── invalid_grade (400) ──────────────────────────────────────────────────

    public sealed class InvalidGradeReturns400 : IClassFixture<QuizMakerFactory>
    {
        private readonly HttpResponseMessage _response;
        private readonly string _body;

        public InvalidGradeReturns400(QuizMakerFactory baseFactory)
        {
            var factory = baseFactory.WithRealPostgres();
            var (userId, questionId) = factory.SeedReviewableQuestion();
            var client = factory.CreateAuthenticatedClient(userId);

            _response = client.PostAsJsonAsync("/reviews/answer",
                new { question_id = questionId, grade = "nope" })
                .GetAwaiter().GetResult();
            _body = _response.Content.ReadAsStringAsync().GetAwaiter().GetResult();
        }

        [Fact]
        public void responds_400()
            => Assert.Equal(HttpStatusCode.BadRequest, _response.StatusCode);

        [Fact]
        public void code_is_invalid_grade()
        {
            using var doc = JsonDocument.Parse(_body);
            Assert.Equal("invalid_grade", doc.RootElement.GetProperty("code").GetString());
        }
    }

    // ── invalid_question_body (400) ───────────────────────────────────────────

    public sealed class InvalidQuestionBodyReturns400 : IClassFixture<QuizMakerFactory>
    {
        private readonly HttpResponseMessage _response;
        private readonly string _body;

        public InvalidQuestionBodyReturns400(QuizMakerFactory baseFactory)
        {
            var factory = baseFactory.WithFakeAnthropic(FakeAnthropic.OneConceptOneMcQuestion());
            var userId = factory.SeedUser();
            var client = factory.CreateAuthenticatedClient(userId);

            // POST /sources to get an MC question.
            var postResp = client.PostAsJsonAsync("/sources",
                new { text = "Photosynthesis is the process by which plants convert light to energy." })
                .GetAwaiter().GetResult();

            var postBody = postResp.Content.ReadAsStringAsync().GetAwaiter().GetResult();
            using var postDoc = JsonDocument.Parse(postBody);
            var questionId = postDoc.RootElement
                .GetProperty("questions")[0]
                .GetProperty("id")
                .GetInt32();

            // PATCH with MC body missing answer_index → invalid_question_body.
            _response = client.PatchAsync($"/questions/{questionId}",
                JsonContent.Create(new
                {
                    body = new { choices = new[] { "A", "B" } },
                }))
                .GetAwaiter().GetResult();
            _body = _response.Content.ReadAsStringAsync().GetAwaiter().GetResult();
        }

        [Fact]
        public void responds_400()
            => Assert.Equal(HttpStatusCode.BadRequest, _response.StatusCode);

        [Fact]
        public void code_is_invalid_question_body()
        {
            using var doc = JsonDocument.Parse(_body);
            Assert.Equal("invalid_question_body", doc.RootElement.GetProperty("code").GetString());
        }
    }

    // ── CORS preflight — allowed origin ──────────────────────────────────────

    public sealed class CorsPreflightAllowedOrigin : IClassFixture<QuizMakerFactory>
    {
        private readonly HttpResponseMessage _response;

        public CorsPreflightAllowedOrigin(QuizMakerFactory baseFactory)
        {
            // No DB work needed — preflight is unauthenticated.
            var client = baseFactory.CreateClient();

            var req = new HttpRequestMessage(HttpMethod.Options, "/health");
            req.Headers.Add("Origin", "http://localhost:4200");
            req.Headers.Add("Access-Control-Request-Method", "GET");

            _response = client.SendAsync(req).GetAwaiter().GetResult();
        }

        [Fact]
        public void response_carries_allow_origin_for_localhost_4200()
        {
            Assert.True(
                _response.Headers.Contains("Access-Control-Allow-Origin"),
                "Expected Access-Control-Allow-Origin header to be present for allowed origin.");

            var value = string.Join(",", _response.Headers.GetValues("Access-Control-Allow-Origin"));
            Assert.Equal("http://localhost:4200", value);
        }
    }

    // ── CORS preflight — disallowed origin ───────────────────────────────────

    public sealed class CorsPreflightDisallowedOrigin : IClassFixture<QuizMakerFactory>
    {
        private readonly HttpResponseMessage _response;

        public CorsPreflightDisallowedOrigin(QuizMakerFactory baseFactory)
        {
            var client = baseFactory.CreateClient();

            var req = new HttpRequestMessage(HttpMethod.Options, "/health");
            req.Headers.Add("Origin", "http://evil.example.com");
            req.Headers.Add("Access-Control-Request-Method", "GET");

            _response = client.SendAsync(req).GetAwaiter().GetResult();
        }

        [Fact]
        public void response_does_not_carry_allow_origin_for_evil_origin()
            // A disallowed origin must never be echoed back. The CORS middleware
            // omits Access-Control-Allow-Origin entirely for an unlisted origin, so
            // the header is simply absent — a stronger invariant than "doesn't
            // contain evil" (which would also pass if CORS were disabled).
            => Assert.False(
                _response.Headers.Contains("Access-Control-Allow-Origin"),
                "Disallowed origin must not receive an Access-Control-Allow-Origin header.");
    }
}
