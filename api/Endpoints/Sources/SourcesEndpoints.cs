// Sources endpoints — SRC-1
// POST /sources — validates, inserts, runs two-pass generation in one transaction,
//                 returns 201 + GeneratedSourceDto (source + concepts + questions).

using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using QuizMaker.Api.Data;
using QuizMaker.Api.Endpoints.Generation;
using QuizMaker.Api.Models;

namespace QuizMaker.Api.Endpoints.Sources;

public static class SourcesEndpoints
{
    private const int MaxTextLength = 50_000;

    public static void MapSourcesEndpoints(this WebApplication app)
    {
        app.MapPost("/sources", HandleCreateSource)
           .RequireAuthorization();

        app.MapGet("/sources", HandleListSources)
           .RequireAuthorization();

        app.MapGet("/sources/{id:int}", HandleGetSource)
           .RequireAuthorization();
    }

    private static async Task<IResult> HandleListSources(
        ClaimsPrincipal user,
        AppDbContext db)
    {
        var sub = user.FindFirstValue(JwtRegisteredClaimNames.Sub)
               ?? user.FindFirstValue(ClaimTypes.NameIdentifier)
               ?? throw new InvalidOperationException("JWT has no sub claim.");

        var userId = int.Parse(sub);

        var sources = await db.Sources
            .Where(s => s.UserId == userId)
            .OrderByDescending(s => s.CreatedAt)
            .Select(s => new SourceDto(s.Id, s.UserId, s.Title, s.Body, s.CreatedAt))
            .ToListAsync();

        return Results.Ok(sources);
    }

    private static async Task<IResult> HandleGetSource(
        int id,
        ClaimsPrincipal user,
        AppDbContext db)
    {
        var sub = user.FindFirstValue(JwtRegisteredClaimNames.Sub)
               ?? user.FindFirstValue(ClaimTypes.NameIdentifier)
               ?? throw new InvalidOperationException("JWT has no sub claim.");

        var userId = int.Parse(sub);

        var source = await db.Sources
            .FirstOrDefaultAsync(s => s.Id == id && s.UserId == userId);

        if (source is null)
            return Results.NotFound();

        return Results.Ok(new SourceDto(source.Id, source.UserId, source.Title, source.Body, source.CreatedAt));
    }

    private static async Task<IResult> HandleCreateSource(
        CreateSourceRequest request,
        ClaimsPrincipal user,
        AppDbContext db,
        GenerationOrchestrator orchestrator)
    {
        var text = request.Text;

        // Validation runs BEFORE any DB work so the transaction is never opened
        // on invalid input and FakeAnthropic.Unused() test cases remain unaffected.
        if (text is not null && text.Length > MaxTextLength)
            return Results.Json(
                new { code = "text_too_long", message = $"Text exceeds {MaxTextLength} characters." },
                statusCode: 413);

        if (string.IsNullOrWhiteSpace(text))
            return Results.Json(
                new { code = "text_required", message = "Text is required." },
                statusCode: 400);

        var trimmed = text.Trim();

        var sub = user.FindFirstValue(JwtRegisteredClaimNames.Sub)
               ?? user.FindFirstValue(ClaimTypes.NameIdentifier)
               ?? throw new InvalidOperationException("JWT has no sub claim.");

        var userId = int.Parse(sub);

        var source = new Source
        {
            UserId     = userId,
            Title      = trimmed[..Math.Min(100, trimmed.Length)],
            Body       = trimmed,
            Generation = "{}",
        };

        // Single transaction: source insert + concept extraction + question generation
        // are all committed atomically. If any AI step fails the transaction is disposed
        // without commit, rolling back the source insert automatically.
        try
        {
            await using var tx = await db.Database.BeginTransactionAsync();

            db.Sources.Add(source);
            await db.SaveChangesAsync(); // assigns source.Id before passing to orchestrator

            var result = await orchestrator.GenerateAsync(source);

            await tx.CommitAsync();

            return Results.Created(
                $"/sources/{source.Id}",
                BuildResponse(source, result.Concepts, result.Questions, result.UncoveredConcepts));
        }
        catch (AiUnavailableException)
        {
            // tx disposed without commit on the way out → source insert rolled back.
            return Results.Json(
                new { code = "ai_unavailable", message = "The question generator is temporarily unavailable. Please try again." },
                statusCode: 502);
        }
        catch (AiInvalidResponseException)
        {
            return Results.Json(
                new { code = "ai_invalid_response", message = "The question generator returned an unexpected response. Please try again." },
                statusCode: 502);
        }
    }

    /// <summary>
    /// Maps a persisted source + its generated artifacts to the wire response DTO.
    /// The top-level fields Id/UserId/Title/Body/CreatedAt mirror the older SourceDto
    /// contract so existing callers that only read those fields continue to work.
    /// </summary>
    private static GeneratedSourceDto BuildResponse(
        Source source,
        IReadOnlyList<Concept> concepts,
        IReadOnlyList<Question> questions,
        IReadOnlyList<string> uncoveredConcepts)
    {
        var conceptDtos = concepts
            .Select(c => new ConceptDto(c.Id, c.Label, c.Summary, c.Ordinal))
            .ToList();

        var questionDtos = questions
            .Select(q => new QuestionDto(
                q.Id,
                q.ConceptId,
                ToWireKind(q.Kind),
                q.Prompt,
                JsonDocument.Parse(q.Body).RootElement.Clone()))
            .ToList();

        return new GeneratedSourceDto(
            source.Id,
            source.UserId,
            source.Title,
            source.Body,
            source.CreatedAt,
            conceptDtos,
            questionDtos,
            uncoveredConcepts);
    }

    /// <summary>Maps the DB enum to the snake_case wire string.</summary>
    private static string ToWireKind(QuestionKind kind) => kind switch
    {
        QuestionKind.MultipleChoice => "multiple_choice",
        QuestionKind.Cloze         => "cloze",
        QuestionKind.OpenRecall    => "open_recall",
        _                          => throw new ArgumentOutOfRangeException(nameof(kind), kind, null),
    };

    private sealed record CreateSourceRequest(string? Text);
}
