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

        app.MapPatch("/sources/{id:int}", HandlePatchSource)
           .RequireAuthorization();

        app.MapDelete("/sources/{id:int}", HandleDeleteSource)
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

        // Load owned source ids + metadata in one query.
        var sources = await db.Sources
            .Where(s => s.UserId == userId)
            .OrderByDescending(s => s.CreatedAt)
            .Select(s => new { s.Id, s.Title, s.CreatedAt })
            .ToListAsync();

        if (sources.Count == 0)
            return Results.Ok(Array.Empty<SourceListItemDto>());

        var sourceIds = sources.Select(s => s.Id).ToList();

        // One grouped query for question counts per source.
        var questionCountsBySource = await db.Questions
            .Where(q => sourceIds.Contains(q.SourceId))
            .GroupBy(q => q.SourceId)
            .Select(g => new { SourceId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.SourceId, x => x.Count);

        // One grouped query for concept counts per source.
        var conceptCountsBySource = await db.Concepts
            .Where(c => sourceIds.Contains(c.SourceId))
            .GroupBy(c => c.SourceId)
            .Select(g => new { SourceId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.SourceId, x => x.Count);

        // Concepts that have at least one question — to count covered concepts.
        var coveredConceptCountsBySource = await db.Concepts
            .Where(c => sourceIds.Contains(c.SourceId) && c.Questions.Any())
            .GroupBy(c => c.SourceId)
            .Select(g => new { SourceId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.SourceId, x => x.Count);

        var items = sources.Select(s =>
        {
            var questionCount   = questionCountsBySource.GetValueOrDefault(s.Id, 0);
            var conceptCount    = conceptCountsBySource.GetValueOrDefault(s.Id, 0);
            var coveredCount    = coveredConceptCountsBySource.GetValueOrDefault(s.Id, 0);
            var uncoveredCount  = conceptCount - coveredCount;
            return new SourceListItemDto(s.Id, s.Title, s.CreatedAt,
                questionCount, conceptCount, uncoveredCount);
        }).ToList();

        return Results.Ok(items);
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

        // Load concepts ordered by ordinal and questions for this source.
        var concepts = await db.Concepts
            .Where(c => c.SourceId == id)
            .OrderBy(c => c.Ordinal)
            .ToListAsync();

        var questions = await db.Questions
            .Where(q => q.SourceId == id)
            .ToListAsync();

        // Per-concept question count (keyed by concept id).
        var questionCountByConcept = questions
            .GroupBy(q => q.ConceptId)
            .ToDictionary(g => g.Key, g => g.Count());

        var conceptDtos = concepts
            .Select(c => new ConceptCoverageDto(
                c.Id, c.Label, c.Summary, c.Ordinal,
                questionCountByConcept.GetValueOrDefault(c.Id, 0)))
            .ToList();

        var uncoveredConcepts = concepts
            .Where(c => questionCountByConcept.GetValueOrDefault(c.Id, 0) == 0)
            .Select(c => c.Label)
            .ToList();

        var questionDtos = questions
            .Select(q => new QuestionDto(
                q.Id,
                q.ConceptId,
                ToWireKind(q.Kind),
                q.Prompt,
                JsonDocument.Parse(q.Body).RootElement.Clone()))
            .ToList();

        return Results.Ok(new SourceDetailDto(
            source.Id,
            source.UserId,
            source.Title,
            source.Body,
            source.CreatedAt,
            conceptDtos,
            questionDtos,
            uncoveredConcepts));
    }

    // MGM-3 — PATCH /sources/{id}: update title/body on the caller's own source.
    // No regeneration runs; concepts and questions are left untouched.
    private static async Task<IResult> HandlePatchSource(
        int id,
        PatchSourceRequest request,
        ClaimsPrincipal user,
        AppDbContext db)
    {
        // Validate body if it is being changed (mirrors HandleCreateSource).
        if (request.Body is not null)
        {
            if (request.Body.Length > MaxTextLength)
                return Results.Json(
                    new { code = "text_too_long", message = $"Text exceeds {MaxTextLength} characters." },
                    statusCode: 413);

            if (string.IsNullOrWhiteSpace(request.Body))
                return Results.Json(
                    new { code = "text_required", message = "Text is required." },
                    statusCode: 400);
        }

        var sub = user.FindFirstValue(JwtRegisteredClaimNames.Sub)
               ?? user.FindFirstValue(ClaimTypes.NameIdentifier)
               ?? throw new InvalidOperationException("JWT has no sub claim.");

        var userId = int.Parse(sub);

        var source = await db.Sources
            .FirstOrDefaultAsync(s => s.Id == id && s.UserId == userId);

        if (source is null)
            return Results.NotFound();

        // Apply only the fields that were supplied. No AI regeneration.
        if (request.Title is not null)
            source.Title = request.Title.Trim();
        if (request.Body is not null)
            source.Body = request.Body.Trim();

        await db.SaveChangesAsync();

        return Results.Ok(new
        {
            source.Id,
            source.UserId,
            source.Title,
            source.Body,
            source.CreatedAt,
        });
    }

    // MGM-4 — DELETE /sources/{id}: ownership-scoped delete. A non-owner matches
    // 0 rows (→ 404) and no row is ever touched. ON DELETE CASCADE removes the
    // source's concepts, questions, and any user_questions rows for those questions.
    private static async Task<IResult> HandleDeleteSource(
        int id,
        ClaimsPrincipal user,
        AppDbContext db)
    {
        var sub = user.FindFirstValue(JwtRegisteredClaimNames.Sub)
               ?? user.FindFirstValue(ClaimTypes.NameIdentifier)
               ?? throw new InvalidOperationException("JWT has no sub claim.");

        var userId = int.Parse(sub);

        var affected = await db.Sources
            .Where(s => s.Id == id && s.UserId == userId)
            .ExecuteDeleteAsync();

        return affected == 0 ? Results.NotFound() : Results.NoContent();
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

    private sealed record PatchSourceRequest(string? Title, string? Body);
}
