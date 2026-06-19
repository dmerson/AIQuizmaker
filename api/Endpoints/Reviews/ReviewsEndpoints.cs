// Reviews endpoints — REV-1, REV-2
// GET  /reviews/due    — returns questions due for review, oldest-due first, cap 20.
//   A question with no user_questions row (brand-new) is treated as due immediately.
//   Only questions owned by the signed-in user are returned (AUTH-4).
// POST /reviews/answer — records an SM-2 answer; rejects other-user questions with 404.

using System.Data;
using System.Data.Common;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using QuizMaker.Api.Data;
using QuizMaker.Api.Models;

namespace QuizMaker.Api.Endpoints.Reviews;

public static class ReviewsEndpoints
{
    private const int DuePageSize = 20;

    private static readonly HashSet<string> ValidGrades =
        new(StringComparer.Ordinal) { "again", "hard", "good", "easy" };

    public static void MapReviewsEndpoints(this WebApplication app)
    {
        app.MapGet("/reviews/due", HandleDueReviews)
           .RequireAuthorization();

        app.MapPost("/reviews/answer", HandleAnswer)
           .RequireAuthorization();
    }

    private static async Task<IResult> HandleDueReviews(
        ClaimsPrincipal user,
        AppDbContext db)
    {
        var sub = user.FindFirstValue(JwtRegisteredClaimNames.Sub)
               ?? user.FindFirstValue(ClaimTypes.NameIdentifier)
               ?? throw new InvalidOperationException("JWT has no sub claim.");

        var userId = int.Parse(sub);
        var now = DateTime.UtcNow;

        // LEFT JOIN questions → user_questions on (question_id, user_id).
        // A missing user_questions row means the question is brand-new: treat as due now.
        // Filter to only questions owned by this user via source.user_id.
        var rawRows = await db.Questions
            .Join(
                db.Sources,
                q => q.SourceId,
                s => s.Id,
                (q, s) => new { Question = q, Source = s })
            .Where(x => x.Source.UserId == userId)
            .GroupJoin(
                db.UserQuestions.Where(uq => uq.UserId == userId),
                x => x.Question.Id,
                uq => uq.QuestionId,
                (x, uqs) => new { x.Question, UserQuestions = uqs })
            .SelectMany(
                x => x.UserQuestions.DefaultIfEmpty(),
                (x, uq) => new
                {
                    x.Question.Id,
                    x.Question.Kind,
                    x.Question.Prompt,
                    x.Question.Body,
                    EffectiveDue = uq == null ? now : uq.NextReviewAt,
                })
            .Where(x => x.EffectiveDue <= now)
            .OrderBy(x => x.EffectiveDue)
            .Take(DuePageSize)
            .ToListAsync();

        // Project body in memory so JsonDocument.Parse runs outside the EF query.
        var dtos = rawRows
            .Select(r => new DueQuestionDto(
                r.Id,
                ToWireKind(r.Kind),
                r.Prompt,
                JsonDocument.Parse(r.Body).RootElement.Clone()))
            .ToList();

        return Results.Ok(dtos);
    }

    private static async Task<IResult> HandleAnswer(
        AnswerRequest request,
        ClaimsPrincipal user,
        AppDbContext db)
    {
        // 1. Validate grade.
        if (!ValidGrades.Contains(request.Grade))
            return Results.Json(
                new { code = "invalid_grade", message = "grade must be one of: again, hard, good, easy." },
                statusCode: 400);

        var sub = user.FindFirstValue(JwtRegisteredClaimNames.Sub)
               ?? user.FindFirstValue(ClaimTypes.NameIdentifier)
               ?? throw new InvalidOperationException("JWT has no sub claim.");

        var userId     = int.Parse(sub);
        var questionId = request.QuestionId;

        // 2. Ownership check BEFORE any write: question must belong to this user via source.
        var owned = await db.Questions
            .Join(db.Sources,
                  q => q.SourceId,
                  s => s.Id,
                  (q, s) => new { q.Id, s.UserId })
            .AnyAsync(x => x.Id == questionId && x.UserId == userId);

        if (!owned)
            return Results.NotFound();

        // 3. Ensure user_questions row + call record_review — in one transaction.
        var conn = (NpgsqlConnection)db.Database.GetDbConnection();
        if (conn.State != ConnectionState.Open)
            await conn.OpenAsync();

        await using var tx = await conn.BeginTransactionAsync();
        try
        {
            // Ensure the user_questions row exists (DB defaults give ease 2.5/interval 0/reps 0/next_review_at now()).
            await using var ensureCmd = conn.CreateCommand();
            ensureCmd.Transaction = tx;
            ensureCmd.CommandText =
                "INSERT INTO user_questions (user_id, question_id) VALUES (@u, @q) " +
                "ON CONFLICT (user_id, question_id) DO NOTHING";
            ensureCmd.Parameters.Add(new NpgsqlParameter("u", userId));
            ensureCmd.Parameters.Add(new NpgsqlParameter("q", questionId));
            await ensureCmd.ExecuteNonQueryAsync();

            // Call record_review and read the returned row.
            await using var reviewCmd = conn.CreateCommand();
            reviewCmd.Transaction = tx;
            reviewCmd.CommandText = "SELECT * FROM record_review(@u, @q, @g)";
            reviewCmd.Parameters.Add(new NpgsqlParameter("u", userId));
            reviewCmd.Parameters.Add(new NpgsqlParameter("q", questionId));
            reviewCmd.Parameters.Add(new NpgsqlParameter("g", request.Grade));

            await using var reader = await reviewCmd.ExecuteReaderAsync();
            if (!await reader.ReadAsync())
                throw new InvalidOperationException("record_review returned no row.");

            var result = ReadAnswerResult(reader, questionId);
            await reader.CloseAsync();

            await tx.CommitAsync();

            return Results.Ok(result);
        }
        catch
        {
            await tx.RollbackAsync();
            throw;
        }
    }

    private static AnswerResultDto ReadAnswerResult(DbDataReader reader, int questionId)
    {
        // Read question_id from the row if available; fall back to the caller-supplied value.
        int qId;
        try { qId = reader.GetInt32(reader.GetOrdinal("question_id")); }
        catch { qId = questionId; }

        return new AnswerResultDto(
            QuestionId:     qId,
            Repetitions:    reader.GetInt32(reader.GetOrdinal("repetitions")),
            Lapses:         reader.GetInt32(reader.GetOrdinal("lapses")),
            EaseFactor:     reader.GetFloat(reader.GetOrdinal("ease_factor")),
            IntervalDays:   reader.GetInt32(reader.GetOrdinal("interval_days")),
            LastReviewedAt: reader.IsDBNull(reader.GetOrdinal("last_reviewed_at"))
                                ? null
                                : reader.GetDateTime(reader.GetOrdinal("last_reviewed_at")),
            NextReviewAt:   reader.GetDateTime(reader.GetOrdinal("next_review_at")));
    }

    private static string ToWireKind(QuestionKind kind) => kind switch
    {
        QuestionKind.MultipleChoice => "multiple_choice",
        QuestionKind.Cloze         => "cloze",
        QuestionKind.OpenRecall    => "open_recall",
        _                          => throw new ArgumentOutOfRangeException(nameof(kind), kind, null),
    };
}

/// <param name="Kind">Wire value: "multiple_choice" | "cloze" | "open_recall".</param>
/// <param name="Body">Parsed question body JSON; cloned so it survives JsonDocument disposal.</param>
public sealed record DueQuestionDto(int Id, string Kind, string Prompt, JsonElement Body);

/// <summary>Request body for POST /reviews/answer.</summary>
public sealed record AnswerRequest(
    [property: System.Text.Json.Serialization.JsonPropertyName("question_id")]
    int QuestionId,
    string Grade);

/// <summary>Response DTO returned by POST /reviews/answer (camelCase JSON).</summary>
public sealed record AnswerResultDto(
    int       QuestionId,
    int       Repetitions,
    int       Lapses,
    double    EaseFactor,
    int       IntervalDays,
    DateTime? LastReviewedAt,
    DateTime  NextReviewAt);
