// REV-1 — Get my due questions
// AUTH-4 — Endpoint enforces owned-by-me
//
// AC1: questions are returned oldest-due first, capped at 20, future questions excluded.
// AC2: a brand-new question with no user_questions row appears as due immediately.
// AUTH-4: a due question belonging to another user is not returned.

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace QuizMaker.Api.Tests.Features.Reviews;

public sealed class DueQuestionsFeature
{
    // ── AC1: ordering and cap ─────────────────────────────────────────────────

    public sealed class OverdueQuestionsAppearBeforeDueNowAndFutureIsExcluded
        : IClassFixture<QuizMakerFactory>
    {
        private readonly List<DueDto> _items;
        private readonly int _overdueId;
        private readonly int _dueNowId;
        private readonly int _futureId;

        public OverdueQuestionsAppearBeforeDueNowAndFutureIsExcluded(QuizMakerFactory baseFactory)
        {
            var factory = baseFactory.WithRealPostgres();
            var userId  = factory.SeedUser("ordering@example.com");

            // Overdue: next_review_at 10 minutes in the past.
            var pastTime   = DateTime.UtcNow.AddMinutes(-10);
            // Due now: next_review_at 1 second in the past (still <= now).
            var recentTime = DateTime.UtcNow.AddSeconds(-1);
            // Future: next_review_at 1 hour ahead.
            var futureTime = DateTime.UtcNow.AddHours(1);

            (_, _overdueId) = factory.SeedReviewableQuestion(
                userIdOverride: userId,
                nextReviewAt:   pastTime);

            (_, _dueNowId) = factory.SeedReviewableQuestion(
                userIdOverride: userId,
                nextReviewAt:   recentTime);

            (_, _futureId) = factory.SeedReviewableQuestion(
                userIdOverride: userId,
                nextReviewAt:   futureTime);

            var client   = factory.CreateAuthenticatedClient(userId);
            var response = client.GetAsync("/reviews/due").GetAwaiter().GetResult();
            _items = response.Content
                .ReadFromJsonAsync<List<DueDto>>().GetAwaiter().GetResult()!;
        }

        [Fact] public void response_contains_two_due_questions()
            => Assert.Equal(2, _items.Count);

        [Fact] public void overdue_question_is_first()
            => Assert.Equal(_overdueId, _items[0].Id);

        [Fact] public void due_now_question_is_second()
            => Assert.Equal(_dueNowId, _items[1].Id);

        [Fact] public void future_question_is_absent()
            => Assert.DoesNotContain(_items, i => i.Id == _futureId);
    }

    public sealed class ResponseIsCappedAtTwenty : IClassFixture<QuizMakerFactory>
    {
        private readonly List<DueDto> _items;

        public ResponseIsCappedAtTwenty(QuizMakerFactory baseFactory)
        {
            var factory = baseFactory.WithRealPostgres();
            var userId  = factory.SeedUser("cap@example.com");

            // Seed 25 overdue questions for the same user.
            var pastTime = DateTime.UtcNow.AddHours(-1);
            for (var i = 0; i < 25; i++)
            {
                factory.SeedReviewableQuestion(
                    userIdOverride: userId,
                    nextReviewAt:   pastTime);
            }

            var client   = factory.CreateAuthenticatedClient(userId);
            var response = client.GetAsync("/reviews/due").GetAwaiter().GetResult();
            _items = response.Content
                .ReadFromJsonAsync<List<DueDto>>().GetAwaiter().GetResult()!;
        }

        [Fact] public void returns_at_most_twenty_items()
            => Assert.Equal(20, _items.Count);
    }

    // ── AC2: brand-new question (no user_questions row) is due immediately ────

    public sealed class BrandNewQuestionWithNoUserQuestionRowAppears
        : IClassFixture<QuizMakerFactory>
    {
        private readonly List<DueDto> _items;
        private readonly int _newQuestionId;

        public BrandNewQuestionWithNoUserQuestionRowAppears(QuizMakerFactory baseFactory)
        {
            var factory = baseFactory.WithRealPostgres();
            var userId  = factory.SeedUser("brandnew@example.com");

            // Seed a question WITHOUT a user_questions row.
            (_, _newQuestionId) = factory.SeedReviewableQuestion(
                userIdOverride:       userId,
                createUserQuestionRow: false);

            var client   = factory.CreateAuthenticatedClient(userId);
            var response = client.GetAsync("/reviews/due").GetAwaiter().GetResult();
            _items = response.Content
                .ReadFromJsonAsync<List<DueDto>>().GetAwaiter().GetResult()!;
        }

        [Fact] public void new_question_appears_in_due_list()
            => Assert.Contains(_items, i => i.Id == _newQuestionId);
    }

    // ── AUTH-4: owned-by-me isolation ─────────────────────────────────────────

    public sealed class AnotherUsersDueQuestionIsNotVisible : IClassFixture<QuizMakerFactory>
    {
        private readonly List<DueDto> _userAItems;
        private readonly int _userBQuestionId;

        public AnotherUsersDueQuestionIsNotVisible(QuizMakerFactory baseFactory)
        {
            var factory = baseFactory.WithRealPostgres();
            var userA   = factory.SeedUser("a-reviews@example.com");
            var userB   = factory.SeedUser("b-reviews@example.com");

            // Seed an overdue question for user B.
            var pastTime = DateTime.UtcNow.AddHours(-1);
            (_, _userBQuestionId) = factory.SeedReviewableQuestion(
                userIdOverride: userB,
                nextReviewAt:   pastTime);

            var clientA  = factory.CreateAuthenticatedClient(userA);
            var response = clientA.GetAsync("/reviews/due").GetAwaiter().GetResult();
            _userAItems  = response.Content
                .ReadFromJsonAsync<List<DueDto>>().GetAwaiter().GetResult()!;
        }

        [Fact] public void user_b_question_does_not_appear_for_user_a()
            => Assert.DoesNotContain(_userAItems, i => i.Id == _userBQuestionId);
    }

    // ── Response shape: payload is well-formed ────────────────────────────────

    public sealed class ResponsePayloadIsWellFormed : IClassFixture<QuizMakerFactory>
    {
        private readonly HttpResponseMessage _response;
        private readonly List<DueDto> _items;
        private readonly int _questionId;

        public ResponsePayloadIsWellFormed(QuizMakerFactory baseFactory)
        {
            var factory = baseFactory.WithRealPostgres();
            var userId  = factory.SeedUser("shape@example.com");

            (_, _questionId) = factory.SeedReviewableQuestion(
                userIdOverride:        userId,
                nextReviewAt:          DateTime.UtcNow.AddMinutes(-5),
                createUserQuestionRow: true);

            var client = factory.CreateAuthenticatedClient(userId);
            _response  = client.GetAsync("/reviews/due").GetAwaiter().GetResult();
            _items     = _response.Content
                .ReadFromJsonAsync<List<DueDto>>().GetAwaiter().GetResult()!;
        }

        [Fact] public void returns_200_ok()
            => Assert.Equal(HttpStatusCode.OK, _response.StatusCode);

        [Fact] public void item_has_nonzero_id()
            => Assert.True(_items[0].Id > 0);

        [Fact] public void item_has_kind_string()
            => Assert.False(string.IsNullOrWhiteSpace(_items[0].Kind));

        [Fact] public void item_has_prompt_string()
            => Assert.False(string.IsNullOrWhiteSpace(_items[0].Prompt));

        [Fact] public void item_body_is_a_json_object()
            => Assert.Equal(JsonValueKind.Object, _items[0].Body.ValueKind);
    }

    // ── AUTH-4: unauthenticated access is rejected ────────────────────────────

    public sealed class UnauthenticatedAccessIsRejected : IClassFixture<QuizMakerFactory>
    {
        private readonly HttpResponseMessage _response;

        public UnauthenticatedAccessIsRejected(QuizMakerFactory baseFactory)
        {
            var factory = baseFactory.WithRealPostgres();
            var client  = factory.CreateClient(); // no Authorization header
            _response   = client.GetAsync("/reviews/due").GetAwaiter().GetResult();
        }

        [Fact] public void returns_401_unauthorized()
            => Assert.Equal(HttpStatusCode.Unauthorized, _response.StatusCode);
    }

    // ── Local DTO for deserialization ─────────────────────────────────────────

    private sealed record DueDto(int Id, string Kind, string Prompt, JsonElement Body);
}
