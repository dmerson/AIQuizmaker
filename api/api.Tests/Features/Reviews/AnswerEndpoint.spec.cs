// REV-2 — Record my answer via POST /reviews/answer
// AUTH-4 — Endpoint enforces owned-by-me (404 for other-user questions)
//
// Covers:
//   Happy path: brand-new owned question (no user_questions row) → ensure-row + record_review wired.
//   Subsequent: owned question with existing SM-2 state → correct SM-2 advance.
//   AC5: question owned by user B → user A gets 404, no user_questions row created for A.
//   Invalid grade → 400 with code "invalid_grade".
//   Unauthenticated → 401.

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace QuizMaker.Api.Tests.Features.Reviews;

public sealed class AnswerEndpointFeature
{
    // ── Happy path: brand-new question (no user_questions row) ───────────────

    public sealed class BrandNewQuestionGetsEnsuredRowAndRecorded
        : IClassFixture<QuizMakerFactory>
    {
        private readonly HttpResponseMessage _response;
        private readonly AnswerDto?          _dto;

        public BrandNewQuestionGetsEnsuredRowAndRecorded(QuizMakerFactory baseFactory)
        {
            var factory = baseFactory.WithRealPostgres();

            // Seed with NO user_questions row — simulates generation path.
            var (userId, questionId) = factory.SeedReviewableQuestion(
                createUserQuestionRow: false);

            var client = factory.CreateAuthenticatedClient(userId);
            _response  = client.PostAsJsonAsync("/reviews/answer",
                new { question_id = questionId, grade = "good" })
                .GetAwaiter().GetResult();

            _dto = _response.StatusCode == HttpStatusCode.OK
                ? _response.Content.ReadFromJsonAsync<AnswerDto>().GetAwaiter().GetResult()
                : null;
        }

        [Fact] public void returns_200_ok()
            => Assert.Equal(HttpStatusCode.OK, _response.StatusCode);

        [Fact] public void interval_days_is_one_for_first_good()
            => Assert.Equal(1, _dto!.IntervalDays);

        [Fact] public void repetitions_is_one_for_first_good()
            => Assert.Equal(1, _dto!.Repetitions);

        [Fact] public void next_review_at_is_present()
            => Assert.True(_dto!.NextReviewAt > DateTime.MinValue);
    }

    // ── Subsequent grade: repetitions=2, ease=2.5, interval=6 → good → interval=15 ──

    public sealed class SubsequentGoodGradeAdvancesSm2Correctly
        : IClassFixture<QuizMakerFactory>
    {
        private readonly HttpResponseMessage _response;
        private readonly AnswerDto?          _dto;

        public SubsequentGoodGradeAdvancesSm2Correctly(QuizMakerFactory baseFactory)
        {
            var factory = baseFactory.WithRealPostgres();

            var (userId, questionId) = factory.SeedReviewableQuestion(
                repetitions: 2,
                easeFactor:  2.5,
                intervalDays: 6,
                lapses:      0);

            var client = factory.CreateAuthenticatedClient(userId);
            _response  = client.PostAsJsonAsync("/reviews/answer",
                new { question_id = questionId, grade = "good" })
                .GetAwaiter().GetResult();

            _dto = _response.StatusCode == HttpStatusCode.OK
                ? _response.Content.ReadFromJsonAsync<AnswerDto>().GetAwaiter().GetResult()
                : null;
        }

        [Fact] public void returns_200_ok()
            => Assert.Equal(HttpStatusCode.OK, _response.StatusCode);

        [Fact] public void interval_days_is_fifteen()
            => Assert.Equal(15, _dto!.IntervalDays);

        [Fact] public void repetitions_advances_to_three()
            => Assert.Equal(3, _dto!.Repetitions);
    }

    // ── AC5: other-user question → 404, no row created for attacker ─────────

    public sealed class OtherUserQuestionReturns404AndCreatesNoRow
        : IClassFixture<QuizMakerFactory>
    {
        private readonly HttpResponseMessage _response;
        private readonly bool               _anyRowForUserA;

        public OtherUserQuestionReturns404AndCreatesNoRow(QuizMakerFactory baseFactory)
        {
            var factory = baseFactory.WithRealPostgres();

            var userA = factory.SeedUser("a-answer@example.com");
            var userB = factory.SeedUser("b-answer@example.com");

            // Seed a question owned by user B (with a user_questions row for B).
            var (_, questionId) = factory.SeedReviewableQuestion(userIdOverride: userB);

            var clientA = factory.CreateAuthenticatedClient(userId: userA);
            _response   = clientA.PostAsJsonAsync("/reviews/answer",
                new { question_id = questionId, grade = "good" })
                .GetAwaiter().GetResult();

            _anyRowForUserA = factory.AnyUserQuestionRow(userId: userA);
        }

        [Fact] public void responds_with_404_not_found()
            => Assert.Equal(HttpStatusCode.NotFound, _response.StatusCode);

        [Fact] public void does_not_create_a_user_questions_row_for_the_attacker()
            => Assert.False(_anyRowForUserA);
    }

    // ── Invalid grade → 400 with stable error code ───────────────────────────

    public sealed class InvalidGradeReturnsBadRequest
        : IClassFixture<QuizMakerFactory>
    {
        private readonly HttpResponseMessage _response;
        private readonly JsonElement         _body;

        public InvalidGradeReturnsBadRequest(QuizMakerFactory baseFactory)
        {
            var factory = baseFactory.WithRealPostgres();

            var (userId, questionId) = factory.SeedReviewableQuestion();

            var client = factory.CreateAuthenticatedClient(userId);
            _response  = client.PostAsJsonAsync("/reviews/answer",
                new { question_id = questionId, grade = "excellent" })
                .GetAwaiter().GetResult();

            var raw = _response.Content.ReadAsStringAsync().GetAwaiter().GetResult();
            _body = JsonDocument.Parse(raw).RootElement;
        }

        [Fact] public void returns_400_bad_request()
            => Assert.Equal(HttpStatusCode.BadRequest, _response.StatusCode);

        [Fact] public void error_code_is_invalid_grade()
            => Assert.Equal("invalid_grade",
                _body.TryGetProperty("code", out var c) ? c.GetString() : null);
    }

    // ── Unauthenticated → 401 ─────────────────────────────────────────────────

    public sealed class UnauthenticatedRequestIsRejected
        : IClassFixture<QuizMakerFactory>
    {
        private readonly HttpResponseMessage _response;

        public UnauthenticatedRequestIsRejected(QuizMakerFactory baseFactory)
        {
            var factory = baseFactory.WithRealPostgres();
            var client  = factory.CreateClient(); // no Authorization header
            _response   = client.PostAsJsonAsync("/reviews/answer",
                new { question_id = 1, grade = "good" })
                .GetAwaiter().GetResult();
        }

        [Fact] public void returns_401_unauthorized()
            => Assert.Equal(HttpStatusCode.Unauthorized, _response.StatusCode);
    }

    // ── Local DTO for deserialization ─────────────────────────────────────────

    private sealed record AnswerDto(
        int       QuestionId,
        int       Repetitions,
        int       Lapses,
        double    EaseFactor,
        int       IntervalDays,
        DateTime? LastReviewedAt,
        DateTime  NextReviewAt);
}
