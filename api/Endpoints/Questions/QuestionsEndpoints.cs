// Questions endpoints — MGM-5, MGM-6
// PATCH /questions/{id} — update prompt/body on the caller's own question (kind is immutable).
// DELETE /questions/{id} — ownership-scoped delete; ON DELETE CASCADE removes user_questions rows.

using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using QuizMaker.Api.Data;
using QuizMaker.Api.Models;

namespace QuizMaker.Api.Endpoints.Questions;

public static class QuestionsEndpoints
{
    public static void MapQuestionsEndpoints(this WebApplication app)
    {
        app.MapPatch("/questions/{id:int}", HandlePatchQuestion)
           .RequireAuthorization();

        app.MapDelete("/questions/{id:int}", HandleDeleteQuestion)
           .RequireAuthorization();
    }

    // MGM-5 — PATCH /questions/{id}: update prompt and/or body on an owned question.
    // Kind is immutable. If body is supplied it is validated against the existing kind.
    private static async Task<IResult> HandlePatchQuestion(
        int id,
        PatchQuestionRequest request,
        ClaimsPrincipal user,
        AppDbContext db)
    {
        var sub = user.FindFirstValue(JwtRegisteredClaimNames.Sub)
               ?? user.FindFirstValue(ClaimTypes.NameIdentifier)
               ?? throw new InvalidOperationException("JWT has no sub claim.");

        var userId = int.Parse(sub);

        // Load the question with its Source navigation so ownership can be checked.
        var question = await db.Questions
            .Include(q => q.Source)
            .FirstOrDefaultAsync(q => q.Id == id && q.Source.UserId == userId);

        if (question is null)
            return Results.NotFound();

        // If a new body was supplied, validate it against the question's (immutable) kind.
        if (request.Body.HasValue)
        {
            if (!TryValidateBody(question.Kind, request.Body.Value, out var error))
                return Results.Json(
                    new { code = "invalid_question_body", message = error },
                    statusCode: 400);

            question.Body = request.Body.Value.GetRawText();
        }

        if (request.Prompt is not null)
            question.Prompt = request.Prompt.Trim();

        await db.SaveChangesAsync();

        return Results.Ok(new
        {
            id             = question.Id,
            conceptId      = question.ConceptId,
            kind           = ToWireKind(question.Kind),
            prompt         = question.Prompt,
            body           = JsonDocument.Parse(question.Body).RootElement.Clone(),
        });
    }

    // MGM-6 — DELETE /questions/{id}: ownership-scoped delete in one SQL statement.
    // ON DELETE CASCADE on user_questions.question_id removes review state automatically.
    // Concept and source rows are NOT touched.
    private static async Task<IResult> HandleDeleteQuestion(
        int id,
        ClaimsPrincipal user,
        AppDbContext db)
    {
        var sub = user.FindFirstValue(JwtRegisteredClaimNames.Sub)
               ?? user.FindFirstValue(ClaimTypes.NameIdentifier)
               ?? throw new InvalidOperationException("JWT has no sub claim.");

        var userId = int.Parse(sub);

        // ExecuteDeleteAsync translates directly to SQL DELETE … WHERE.
        // The subquery Any(s => …) avoids navigating Source directly inside
        // ExecuteDelete (which EF may not be able to translate as a JOIN).
        var affected = await db.Questions
            .Where(q => q.Id == id && db.Sources.Any(s => s.Id == q.SourceId && s.UserId == userId))
            .ExecuteDeleteAsync();

        return affected == 0 ? Results.NotFound() : Results.NoContent();
    }

    /// <summary>
    /// Validates the supplied JsonElement body against the schema required by <paramref name="kind"/>.
    /// Returns true when the body is valid; false when it is not, with <paramref name="error"/>
    /// set to a human-readable description of the violation.
    /// </summary>
    private static bool TryValidateBody(QuestionKind kind, JsonElement body, out string error)
    {
        if (body.ValueKind != JsonValueKind.Object)
        {
            error = "Body must be a JSON object.";
            return false;
        }

        switch (kind)
        {
            case QuestionKind.MultipleChoice:
                // Requires: choices (non-empty array of strings, length >= 2)
                //           answer_index (integer in [0, choices.Length))
                if (!body.TryGetProperty("choices", out var choicesEl)
                    || choicesEl.ValueKind != JsonValueKind.Array)
                {
                    error = "multiple_choice body must have a 'choices' array.";
                    return false;
                }

                var choices = choicesEl.EnumerateArray().ToList();
                if (choices.Count < 2 || choices.Any(c => c.ValueKind != JsonValueKind.String))
                {
                    error = "multiple_choice 'choices' must contain at least 2 strings.";
                    return false;
                }

                if (!body.TryGetProperty("answer_index", out var answerEl)
                    || answerEl.ValueKind != JsonValueKind.Number
                    || !answerEl.TryGetInt32(out var answerIndex))
                {
                    error = "multiple_choice body must have an integer 'answer_index'.";
                    return false;
                }

                if (answerIndex < 0 || answerIndex >= choices.Count)
                {
                    error = $"multiple_choice 'answer_index' must be in [0, {choices.Count}).";
                    return false;
                }

                error = string.Empty;
                return true;

            case QuestionKind.Cloze:
                // Requires: segments (non-empty array; each element has a string 'text' OR a string 'blank').
                if (!body.TryGetProperty("segments", out var segmentsEl)
                    || segmentsEl.ValueKind != JsonValueKind.Array)
                {
                    error = "cloze body must have a 'segments' array.";
                    return false;
                }

                var segments = segmentsEl.EnumerateArray().ToList();
                if (segments.Count == 0)
                {
                    error = "cloze 'segments' must be non-empty.";
                    return false;
                }

                foreach (var seg in segments)
                {
                    if (seg.ValueKind != JsonValueKind.Object)
                    {
                        error = "Each cloze segment must be a JSON object.";
                        return false;
                    }

                    var hasText  = seg.TryGetProperty("text",  out var textEl)  && textEl.ValueKind  == JsonValueKind.String;
                    var hasBlank = seg.TryGetProperty("blank", out var blankEl) && blankEl.ValueKind == JsonValueKind.String;

                    if (!hasText && !hasBlank)
                    {
                        error = "Each cloze segment must have a string 'text' or 'blank' property.";
                        return false;
                    }
                }

                error = string.Empty;
                return true;

            case QuestionKind.OpenRecall:
                // Requires: expected_answer (non-empty string).
                if (!body.TryGetProperty("expected_answer", out var expectedEl)
                    || expectedEl.ValueKind != JsonValueKind.String)
                {
                    error = "open_recall body must have a string 'expected_answer'.";
                    return false;
                }

                var expectedAnswer = expectedEl.GetString() ?? string.Empty;
                if (string.IsNullOrWhiteSpace(expectedAnswer))
                {
                    error = "open_recall 'expected_answer' must be non-empty.";
                    return false;
                }

                error = string.Empty;
                return true;

            default:
                throw new ArgumentOutOfRangeException(nameof(kind), kind, null);
        }
    }

    /// <summary>Maps the DB enum to the snake_case wire string.</summary>
    private static string ToWireKind(QuestionKind kind) => kind switch
    {
        QuestionKind.MultipleChoice => "multiple_choice",
        QuestionKind.Cloze         => "cloze",
        QuestionKind.OpenRecall    => "open_recall",
        _                          => throw new ArgumentOutOfRangeException(nameof(kind), kind, null),
    };

    private sealed record PatchQuestionRequest(string? Prompt, JsonElement? Body);
}
