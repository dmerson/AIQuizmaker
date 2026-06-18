using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace QuizMaker.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class RecordReviewFunction : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
CREATE OR REPLACE FUNCTION record_review(
    p_user_id     int,
    p_question_id int,
    p_grade       text
)
RETURNS user_questions
LANGUAGE plpgsql
AS $$
DECLARE
    v_row  user_questions%ROWTYPE;
    v_now  timestamptz;
BEGIN
    SELECT * INTO v_row
    FROM user_questions
    WHERE user_id = p_user_id
      AND question_id = p_question_id
    FOR UPDATE;

    IF NOT FOUND THEN
        RAISE EXCEPTION 'user_questions row not found for user_id=% question_id=%',
                        p_user_id, p_question_id;
    END IF;

    v_now := now();

    IF p_grade = 'again' THEN
        v_row.repetitions := 0;
        v_row.interval_days := 0;
        v_row.lapses := v_row.lapses + 1;
        v_row.ease_factor := v_row.ease_factor - 0.20;

    ELSIF p_grade IN ('hard', 'good', 'easy') THEN
        -- Advance interval
        IF v_row.repetitions = 0 THEN
            v_row.interval_days := 1;
        ELSIF v_row.repetitions = 1 THEN
            v_row.interval_days := 6;
        ELSE
            v_row.interval_days := ROUND(v_row.interval_days * v_row.ease_factor);
        END IF;

        v_row.repetitions := v_row.repetitions + 1;

        -- SM-2 ease factor deltas
        IF p_grade = 'hard' THEN
            v_row.ease_factor := v_row.ease_factor - 0.15;
        ELSIF p_grade = 'easy' THEN
            v_row.ease_factor := v_row.ease_factor + 0.15;
        -- 'good' => delta 0, no change
        END IF;

    ELSE
        RAISE EXCEPTION 'invalid grade: %. Expected again, hard, good, or easy', p_grade;
    END IF;

    -- Floor ease_factor at 1.3 BEFORE the UPDATE (CHECK constraint rejects < 1.3)
    IF v_row.ease_factor < 1.3 THEN
        v_row.ease_factor := 1.3;
    END IF;

    v_row.last_reviewed_at := v_now;
    -- Use hour-based arithmetic (n * 24h) so the equality
    --   next_review_at = last_reviewed_at + interval_days
    -- holds exactly and is DST-immune (.NET AddDays also adds n * 24h).
    v_row.next_review_at := v_now + v_row.interval_days * interval '24 hours';

    UPDATE user_questions
    SET repetitions     = v_row.repetitions,
        interval_days   = v_row.interval_days,
        lapses          = v_row.lapses,
        ease_factor     = v_row.ease_factor,
        last_reviewed_at = v_row.last_reviewed_at,
        next_review_at  = v_row.next_review_at
    WHERE user_id     = p_user_id
      AND question_id = p_question_id
    RETURNING * INTO v_row;

    RETURN v_row;
END;
$$;
");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP FUNCTION IF EXISTS record_review(int, int, text);");
        }
    }
}
