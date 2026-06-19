// Reviews endpoints — REV-1
// GET /reviews/due — returns questions due for review, oldest-due first, cap 20.
//   A question with no user_questions row (brand-new) is treated as due immediately.
//   Only questions owned by the signed-in user are returned (AUTH-4).

using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using QuizMaker.Api.Data;
using QuizMaker.Api.Models;

namespace QuizMaker.Api.Endpoints.Reviews;

public static class ReviewsEndpoints
{
    private const int DuePageSize = 20;

    public static void MapReviewsEndpoints(this WebApplication app)
    {
        app.MapGet("/reviews/due", HandleDueReviews)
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
