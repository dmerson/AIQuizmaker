// Sources endpoints — SRC-1
// POST /sources — validates and persists a source row, returns 201 + SourceDto.

using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using QuizMaker.Api.Data;
using QuizMaker.Api.Models;

namespace QuizMaker.Api.Endpoints.Sources;

public static class SourcesEndpoints
{
    private const int MaxTextLength = 50_000;

    public static void MapSourcesEndpoints(this WebApplication app)
    {
        app.MapPost("/sources", HandleCreateSource)
           .RequireAuthorization();
    }

    private static async Task<IResult> HandleCreateSource(
        CreateSourceRequest request,
        ClaimsPrincipal user,
        AppDbContext db)
    {
        var text = request.Text;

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

        db.Sources.Add(source);
        await db.SaveChangesAsync();

        var dto = new SourceDto(
            source.Id,
            source.UserId,
            source.Title,
            source.Body,
            source.CreatedAt);

        return Results.Created($"/sources/{source.Id}", dto);
    }

    private sealed record CreateSourceRequest(string? Text);
}
