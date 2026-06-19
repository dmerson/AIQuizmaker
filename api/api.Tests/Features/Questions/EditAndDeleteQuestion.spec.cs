// MGM-5 / MGM-6 — Edit and delete a question
//
// MGM-5 AC1: PATCH /questions/{id} with a valid body for the question's kind → 200 with updated data.
//            Invalid body for kind → 400 invalid_question_body.
//            Another user's question → 404.
// MGM-6 AC1: DELETE /questions/{id} removes the question and cascades to user_questions
//            review state. Concept and source rows are NOT deleted.
//            Another user's question → 404.

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace QuizMaker.Api.Tests.Features.Questions;

public sealed class EditAndDeleteQuestionFeature
{
    // ── MGM-5 AC1 — valid PATCH on an MC question ────────────────────────────

    public sealed class PatchValidMcQuestion : IClassFixture<QuizMakerFactory>
    {
        private readonly HttpResponseMessage _response;
        private readonly string? _prompt;
        private readonly int? _answerIndex;

        public PatchValidMcQuestion(QuizMakerFactory baseFactory)
        {
            var factory = baseFactory.WithFakeAnthropic(FakeAnthropic.OneConceptOneMcQuestion());
            var userId = factory.SeedUser();
            var client = factory.CreateAuthenticatedClient(userId);

            // POST /sources to create a source with an MC question via fake Anthropic.
            var postResp = client.PostAsJsonAsync("/sources",
                new { text = "Photosynthesis is the process by which plants convert light to energy." })
                .GetAwaiter().GetResult();

            var postJson = postResp.Content.ReadAsStringAsync().GetAwaiter().GetResult();
            using var postDoc = JsonDocument.Parse(postJson);
            var questionId = postDoc.RootElement
                .GetProperty("questions")[0]
                .GetProperty("id")
                .GetInt32();

            // PATCH with a valid MC body.
            _response = client.PatchAsync($"/questions/{questionId}",
                JsonContent.Create(new
                {
                    prompt = "Edited?",
                    body   = new { choices = new[] { "A", "B", "C", "D" }, answer_index = 1 },
                }))
                .GetAwaiter().GetResult();

            var patchJson = _response.Content.ReadAsStringAsync().GetAwaiter().GetResult();
            using var patchDoc = JsonDocument.Parse(patchJson);
            _prompt      = patchDoc.RootElement.GetProperty("prompt").GetString();
            _answerIndex = patchDoc.RootElement
                .GetProperty("body")
                .GetProperty("answer_index")
                .GetInt32();
        }

        [Fact] public void responds_200()
            => Assert.Equal(HttpStatusCode.OK, _response.StatusCode);

        [Fact] public void prompt_is_updated()
            => Assert.Equal("Edited?", _prompt);

        [Fact] public void answer_index_is_updated()
            => Assert.Equal(1, _answerIndex);
    }

    // ── MGM-5 — invalid body for kind → 400 ─────────────────────────────────

    public sealed class PatchInvalidBodyReturns400 : IClassFixture<QuizMakerFactory>
    {
        private readonly HttpResponseMessage _response;
        private readonly string? _code;

        public PatchInvalidBodyReturns400(QuizMakerFactory baseFactory)
        {
            var factory = baseFactory.WithFakeAnthropic(FakeAnthropic.OneConceptOneMcQuestion());
            var userId = factory.SeedUser();
            var client = factory.CreateAuthenticatedClient(userId);

            var postResp = client.PostAsJsonAsync("/sources",
                new { text = "Photosynthesis is the process by which plants convert light to energy." })
                .GetAwaiter().GetResult();

            var postJson = postResp.Content.ReadAsStringAsync().GetAwaiter().GetResult();
            using var postDoc = JsonDocument.Parse(postJson);
            var questionId = postDoc.RootElement
                .GetProperty("questions")[0]
                .GetProperty("id")
                .GetInt32();

            // Send MC body missing answer_index — invalid for multiple_choice.
            _response = client.PatchAsync($"/questions/{questionId}",
                JsonContent.Create(new
                {
                    body = new { choices = new[] { "A", "B" } },
                }))
                .GetAwaiter().GetResult();

            var json = _response.Content.ReadAsStringAsync().GetAwaiter().GetResult();
            using var doc = JsonDocument.Parse(json);
            _code = doc.RootElement.GetProperty("code").GetString();
        }

        [Fact] public void responds_400()
            => Assert.Equal(HttpStatusCode.BadRequest, _response.StatusCode);

        [Fact] public void code_is_invalid_question_body()
            => Assert.Equal("invalid_question_body", _code);
    }

    // ── MGM-5 — another user's question → 404 ───────────────────────────────

    public sealed class PatchAnotherUsersQuestionReturns404 : IClassFixture<QuizMakerFactory>
    {
        private readonly HttpResponseMessage _response;

        public PatchAnotherUsersQuestionReturns404(QuizMakerFactory baseFactory)
        {
            var factory = baseFactory.WithRealPostgres();

            // Owner (user B) — seeded via SeedReviewableQuestion (open_recall question).
            var (_, questionId) = factory.SeedReviewableQuestion();

            // Attacker (user A) — different user, authenticated separately.
            var attackerId = factory.SeedUser("attacker-q@example.com");
            var clientA = factory.CreateAuthenticatedClient(attackerId);

            _response = clientA.PatchAsync($"/questions/{questionId}",
                JsonContent.Create(new { prompt = "Hijacked?" }))
                .GetAwaiter().GetResult();
        }

        [Fact] public void responds_404()
            => Assert.Equal(HttpStatusCode.NotFound, _response.StatusCode);
    }

    // ── MGM-6 AC1 — DELETE cleans review state, leaves concept and source ───

    public sealed class DeleteCleansReviewState : IClassFixture<QuizMakerFactory>
    {
        private readonly HttpResponseMessage _response;
        private readonly int _questionsAfter;
        private readonly bool _anyUserQuestionAfter;
        private readonly int _conceptsAfter;
        private readonly int _sourcesAfter;

        public DeleteCleansReviewState(QuizMakerFactory baseFactory)
        {
            var factory = baseFactory.WithRealPostgres();
            var (userId, questionId) = factory.SeedReviewableQuestion();

            // Capture source id BEFORE the delete so we can check LoadQuestions/LoadConcepts.
            var sourceId = factory.SourceIdOfQuestion(questionId);

            var client = factory.CreateAuthenticatedClient(userId);
            _response = client.DeleteAsync($"/questions/{questionId}").GetAwaiter().GetResult();

            _questionsAfter       = factory.LoadQuestions(sourceId).Count;
            _anyUserQuestionAfter = factory.AnyUserQuestionRow(userId);
            _conceptsAfter        = factory.LoadConcepts(sourceId).Count;
            _sourcesAfter         = factory.CountSources();
        }

        [Fact] public void responds_204()
            => Assert.Equal(HttpStatusCode.NoContent, _response.StatusCode);

        [Fact] public void question_row_is_gone()
            => Assert.Equal(0, _questionsAfter);

        [Fact] public void user_questions_review_state_is_gone()
            => Assert.False(_anyUserQuestionAfter);

        [Fact] public void concept_is_not_deleted()
            => Assert.Equal(1, _conceptsAfter);

        [Fact] public void source_is_not_deleted()
            => Assert.Equal(1, _sourcesAfter);
    }

    // ── MGM-6 — another user's question → 404 ───────────────────────────────

    public sealed class DeleteAnotherUsersQuestionReturns404 : IClassFixture<QuizMakerFactory>
    {
        private readonly HttpResponseMessage _response;
        private readonly int _questionsAfter;

        public DeleteAnotherUsersQuestionReturns404(QuizMakerFactory baseFactory)
        {
            var factory = baseFactory.WithRealPostgres();
            var (_, questionId) = factory.SeedReviewableQuestion();
            var sourceId = factory.SourceIdOfQuestion(questionId);

            var attackerId = factory.SeedUser("attacker-del@example.com");
            var clientA = factory.CreateAuthenticatedClient(attackerId);
            _response = clientA.DeleteAsync($"/questions/{questionId}").GetAwaiter().GetResult();

            _questionsAfter = factory.LoadQuestions(sourceId).Count;
        }

        [Fact] public void responds_404()
            => Assert.Equal(HttpStatusCode.NotFound, _response.StatusCode);

        [Fact] public void question_still_exists()
            => Assert.Equal(1, _questionsAfter);
    }
}
