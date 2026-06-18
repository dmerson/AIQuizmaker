// REV-2 — Record my answer (SM-2 advancement)
//
// The function under test is record_review (plpgsql) — called via the same
// AppDbContext connection that ships in production. The spec drives the
// function the same way the endpoint will, so the SM-2 math is verified at
// the system-of-record boundary, not in C#.

using Xunit;

namespace QuizMaker.Api.Tests.Features.Reviews;

public sealed class RecordReviewFeature
{
    public sealed class GradeAgainResetsRepetitionsAndIncrementsLapses
        : IClassFixture<QuizMakerFactory>
    {
        private readonly UserQuestionRow before;
        private readonly UserQuestionRow after;

        public GradeAgainResetsRepetitionsAndIncrementsLapses(
            QuizMakerFactory baseFactory)
        {
            var factory = baseFactory.WithRealPostgres();
            var (userId, questionId) =
                factory.SeedReviewableQuestion(repetitions: 4,
                                               easeFactor: 2.5,
                                               intervalDays: 17,
                                               lapses: 1);
            before = factory.LoadUserQuestion(userId, questionId);
            after = factory.CallRecordReview(userId, questionId, grade: "again");
        }

        [Fact] public void resets_repetitions_to_zero()
            => Assert.Equal(0, after.Repetitions);

        [Fact] public void increments_lapses_by_one()
            => Assert.Equal(before.Lapses + 1, after.Lapses);

        [Fact] public void decrements_ease_factor_per_sm2()
            => Assert.True(after.EaseFactor < before.EaseFactor);

        [Fact] public void floors_ease_factor_at_one_point_three()
            => Assert.True(after.EaseFactor >= 1.3);
    }

    public sealed class FirstGoodGradeSetsIntervalToOneDay
        : IClassFixture<QuizMakerFactory>
    {
        private readonly UserQuestionRow after;

        public FirstGoodGradeSetsIntervalToOneDay(QuizMakerFactory baseFactory)
        {
            var factory = baseFactory.WithRealPostgres();
            var (userId, questionId) =
                factory.SeedReviewableQuestion(repetitions: 0,
                                               easeFactor: 2.5,
                                               intervalDays: 0,
                                               lapses: 0);
            after = factory.CallRecordReview(userId, questionId, grade: "good");
        }

        [Fact] public void interval_days_is_one()
            => Assert.Equal(1, after.IntervalDays);

        [Fact] public void repetitions_is_one()
            => Assert.Equal(1, after.Repetitions);
    }

    public sealed class SubsequentGoodGradeMultipliesPriorIntervalByEase
        : IClassFixture<QuizMakerFactory>
    {
        private readonly UserQuestionRow after;

        public SubsequentGoodGradeMultipliesPriorIntervalByEase(
            QuizMakerFactory baseFactory)
        {
            var factory = baseFactory.WithRealPostgres();
            var (userId, questionId) =
                factory.SeedReviewableQuestion(repetitions: 2,
                                               easeFactor: 2.5,
                                               intervalDays: 6,
                                               lapses: 0);
            after = factory.CallRecordReview(userId, questionId, grade: "good");
        }

        [Fact] public void interval_days_is_fifteen_from_round_six_times_two_point_five()
            => Assert.Equal(15, after.IntervalDays);

        [Fact] public void repetitions_advances_to_three()
            => Assert.Equal(3, after.Repetitions);
    }

    public sealed class NextReviewAtReflectsTheNewInterval
        : IClassFixture<QuizMakerFactory>
    {
        private readonly UserQuestionRow after;

        public NextReviewAtReflectsTheNewInterval(QuizMakerFactory baseFactory)
        {
            var factory = baseFactory.WithRealPostgres();
            var (userId, questionId) =
                factory.SeedReviewableQuestion(repetitions: 1,
                                               easeFactor: 2.5,
                                               intervalDays: 1,
                                               lapses: 0);
            after = factory.CallRecordReview(userId, questionId, grade: "good");
        }

        [Fact] public void next_review_at_is_last_reviewed_at_plus_interval_days()
            => Assert.Equal(after.LastReviewedAt!.Value.AddDays(after.IntervalDays),
                            after.NextReviewAt);
    }

    public sealed class RejectingAnotherUsersQuestion
        : IClassFixture<QuizMakerFactory>
    {
        private readonly System.Net.Http.HttpResponseMessage response;
        private readonly int otherUsersQuestionId;
        private readonly bool anyUserQuestionRowExistsForUserA;

        public RejectingAnotherUsersQuestion(QuizMakerFactory baseFactory)
        {
            var factory = baseFactory.WithRealPostgres();
            var userA = factory.SeedUser("a@example.com");
            var userB = factory.SeedUser("b@example.com");
            (_, otherUsersQuestionId) =
                factory.SeedReviewableQuestion(userIdOverride: userB);

            var clientA = factory.CreateAuthenticatedClient(userId: userA);
            response = clientA.PostAsJsonAsync("/reviews/answer",
                new { question_id = otherUsersQuestionId, grade = "good" })
                .GetAwaiter().GetResult();

            anyUserQuestionRowExistsForUserA =
                factory.AnyUserQuestionRow(userId: userA);
        }

        [Fact] public void responds_with_404_not_found()
            => Assert.Equal(System.Net.HttpStatusCode.NotFound,
                            response.StatusCode);

        [Fact] public void does_not_create_a_user_questions_row_for_the_attacker()
            => Assert.False(anyUserQuestionRowExistsForUserA);
    }
}
