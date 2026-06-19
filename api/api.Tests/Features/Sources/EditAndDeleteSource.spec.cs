// MGM-3 / MGM-4 — Edit and delete a source
//
// MGM-3 AC1: PATCH /sources/{id} updates title/body and runs NO regeneration
//            (concepts and questions are left unchanged).
// MGM-4 AC1: DELETE /sources/{id} cascades to concepts, questions, and the
//            user_questions review state for those questions.
// Both enforce owned-by-me: another user's id returns 404.

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace QuizMaker.Api.Tests.Features.Sources;

public sealed class EditAndDeleteSourceFeature
{
    // ── MGM-3 AC1 — PATCH updates fields without regenerating ────────────────

    public sealed class PatchUpdatesFieldsWithoutRegenerating
        : IClassFixture<QuizMakerFactory>
    {
        private readonly HttpResponseMessage _response;
        private readonly string? _title;
        private readonly string? _body;
        private readonly int _conceptsBefore;
        private readonly int _questionsBefore;
        private readonly int _conceptsAfter;
        private readonly int _questionsAfter;

        public PatchUpdatesFieldsWithoutRegenerating(QuizMakerFactory baseFactory)
        {
            var factory = baseFactory.WithRealPostgres();
            var (userId, questionId) = factory.SeedReviewableQuestion();
            var sourceId = factory.SourceIdOfQuestion(questionId);

            _conceptsBefore  = factory.LoadConcepts(sourceId).Count;
            _questionsBefore = factory.LoadQuestions(sourceId).Count;

            var client = factory.CreateAuthenticatedClient(userId);
            _response = client.PatchAsync($"/sources/{sourceId}",
                JsonContent.Create(new { title = "Renamed Source", body = "An edited body that is perfectly valid." }))
                .GetAwaiter().GetResult();

            var json = _response.Content.ReadAsStringAsync().GetAwaiter().GetResult();
            using var doc = JsonDocument.Parse(json);
            _title = doc.RootElement.GetProperty("title").GetString();
            _body  = doc.RootElement.GetProperty("body").GetString();

            _conceptsAfter  = factory.LoadConcepts(sourceId).Count;
            _questionsAfter = factory.LoadQuestions(sourceId).Count;
        }

        [Fact] public void responds_200()
            => Assert.Equal(HttpStatusCode.OK, _response.StatusCode);

        [Fact] public void title_is_updated()
            => Assert.Equal("Renamed Source", _title);

        [Fact] public void body_is_updated()
            => Assert.Equal("An edited body that is perfectly valid.", _body);

        [Fact] public void concept_count_is_unchanged()
            => Assert.Equal(_conceptsBefore, _conceptsAfter);

        [Fact] public void question_count_is_unchanged()
            => Assert.Equal(_questionsBefore, _questionsAfter);
    }

    // ── PATCH validation ─────────────────────────────────────────────────────

    public sealed class PatchWithTooLongBodyReturns413 : IClassFixture<QuizMakerFactory>
    {
        private readonly HttpResponseMessage _response;
        private readonly string? _code;

        public PatchWithTooLongBodyReturns413(QuizMakerFactory baseFactory)
        {
            var factory = baseFactory.WithRealPostgres();
            var (userId, questionId) = factory.SeedReviewableQuestion();
            var sourceId = factory.SourceIdOfQuestion(questionId);

            var client = factory.CreateAuthenticatedClient(userId);
            _response = client.PatchAsync($"/sources/{sourceId}",
                JsonContent.Create(new { body = new string('x', 50_001) }))
                .GetAwaiter().GetResult();

            var json = _response.Content.ReadAsStringAsync().GetAwaiter().GetResult();
            using var doc = JsonDocument.Parse(json);
            _code = doc.RootElement.GetProperty("code").GetString();
        }

        [Fact] public void responds_413()
            => Assert.Equal(413, (int)_response.StatusCode);

        [Fact] public void code_is_text_too_long()
            => Assert.Equal("text_too_long", _code);
    }

    public sealed class PatchWithWhitespaceBodyReturns400 : IClassFixture<QuizMakerFactory>
    {
        private readonly HttpResponseMessage _response;
        private readonly string? _code;

        public PatchWithWhitespaceBodyReturns400(QuizMakerFactory baseFactory)
        {
            var factory = baseFactory.WithRealPostgres();
            var (userId, questionId) = factory.SeedReviewableQuestion();
            var sourceId = factory.SourceIdOfQuestion(questionId);

            var client = factory.CreateAuthenticatedClient(userId);
            _response = client.PatchAsync($"/sources/{sourceId}",
                JsonContent.Create(new { body = "   \n\t  " }))
                .GetAwaiter().GetResult();

            var json = _response.Content.ReadAsStringAsync().GetAwaiter().GetResult();
            using var doc = JsonDocument.Parse(json);
            _code = doc.RootElement.GetProperty("code").GetString();
        }

        [Fact] public void responds_400()
            => Assert.Equal(400, (int)_response.StatusCode);

        [Fact] public void code_is_text_required()
            => Assert.Equal("text_required", _code);
    }

    public sealed class PatchAnotherUsersSourceReturns404 : IClassFixture<QuizMakerFactory>
    {
        private readonly HttpResponseMessage _response;

        public PatchAnotherUsersSourceReturns404(QuizMakerFactory baseFactory)
        {
            var factory = baseFactory.WithRealPostgres();
            var (_, questionId) = factory.SeedReviewableQuestion();   // owned by a fresh user (B)
            var sourceId = factory.SourceIdOfQuestion(questionId);

            var userA = factory.SeedUser("attacker@example.com");
            var clientA = factory.CreateAuthenticatedClient(userA);
            _response = clientA.PatchAsync($"/sources/{sourceId}",
                JsonContent.Create(new { title = "Hijacked" }))
                .GetAwaiter().GetResult();
        }

        [Fact] public void responds_404()
            => Assert.Equal(HttpStatusCode.NotFound, _response.StatusCode);
    }

    // ── MGM-4 AC1 — DELETE cascades ──────────────────────────────────────────

    public sealed class DeleteCascadesToConceptsQuestionsAndReviewState
        : IClassFixture<QuizMakerFactory>
    {
        private readonly HttpResponseMessage _response;
        private readonly int _sourcesAfter;
        private readonly int _conceptsAfter;
        private readonly int _questionsAfter;
        private readonly bool _anyUserQuestionAfter;

        public DeleteCascadesToConceptsQuestionsAndReviewState(QuizMakerFactory baseFactory)
        {
            var factory = baseFactory.WithRealPostgres();
            var (userId, questionId) = factory.SeedReviewableQuestion();
            var sourceId = factory.SourceIdOfQuestion(questionId);

            var client = factory.CreateAuthenticatedClient(userId);
            _response = client.DeleteAsync($"/sources/{sourceId}").GetAwaiter().GetResult();

            _sourcesAfter         = factory.CountSources();
            _conceptsAfter        = factory.LoadConcepts(sourceId).Count;
            _questionsAfter       = factory.LoadQuestions(sourceId).Count;
            _anyUserQuestionAfter = factory.AnyUserQuestionRow(userId);
        }

        [Fact] public void responds_204()
            => Assert.Equal(HttpStatusCode.NoContent, _response.StatusCode);

        [Fact] public void source_row_is_gone()
            => Assert.Equal(0, _sourcesAfter);

        [Fact] public void concepts_are_gone()
            => Assert.Equal(0, _conceptsAfter);

        [Fact] public void questions_are_gone()
            => Assert.Equal(0, _questionsAfter);

        [Fact] public void user_questions_review_state_is_gone()
            => Assert.False(_anyUserQuestionAfter);
    }

    public sealed class DeleteAnotherUsersSourceReturns404 : IClassFixture<QuizMakerFactory>
    {
        private readonly HttpResponseMessage _response;
        private readonly int _sourcesAfter;

        public DeleteAnotherUsersSourceReturns404(QuizMakerFactory baseFactory)
        {
            var factory = baseFactory.WithRealPostgres();
            var (_, questionId) = factory.SeedReviewableQuestion();   // owned by a fresh user (B)
            var sourceId = factory.SourceIdOfQuestion(questionId);

            var userA = factory.SeedUser("attacker2@example.com");
            var clientA = factory.CreateAuthenticatedClient(userA);
            _response = clientA.DeleteAsync($"/sources/{sourceId}").GetAwaiter().GetResult();

            _sourcesAfter = factory.CountSources();
        }

        [Fact] public void responds_404()
            => Assert.Equal(HttpStatusCode.NotFound, _response.StatusCode);

        [Fact] public void source_still_exists()
            => Assert.Equal(1, _sourcesAfter);
    }
}
