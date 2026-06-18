// Pass 1 of generation: extract key concepts from source text using
// the ReturnConcepts tool, then persist them as Concept rows in ordinal order.

using System.Text.Json;
using Microsoft.Extensions.Configuration;
using QuizMaker.Api.Data;
using QuizMaker.Api.Models;

namespace QuizMaker.Api.Endpoints.Generation;

/// <summary>
/// Pass 1 of generation: extracts the key concepts from a source's text using
/// the ReturnConcepts tool, and persists them as Concept rows in ordinal order.
/// </summary>
public sealed class ConceptExtractor
{
    private const string ToolName = "ReturnConcepts";
    private const string ToolDescription =
        "Return the key concepts a learner must understand from the passage.";
    private const string SystemPrompt =
        "Identify the key concepts a learner must understand from this passage. " +
        "Cover the whole passage; do not skip surface concepts. " +
        "Return them in the order they appear in the text.";

    private static readonly string InputSchemaJson = """
    {
      "type": "object",
      "properties": {
        "concepts": {
          "type": "array",
          "items": {
            "type": "object",
            "properties": {
              "label":   { "type": "string", "description": "Short concept name" },
              "summary": { "type": "string", "description": "One-sentence description" }
            },
            "required": ["label", "summary"]
          }
        }
      },
      "required": ["concepts"]
    }
    """;

    private readonly IAnthropicClient _anthropic;
    private readonly AppDbContext _db;
    private readonly string _model;

    public ConceptExtractor(IAnthropicClient anthropic, AppDbContext db, IConfiguration config)
    {
        _anthropic = anthropic;
        _db = db;
        _model = config["Anthropic:Model"] ?? "claude-haiku-4-5-20251001";
    }

    /// <summary>
    /// Extracts concepts for the given source and persists them. Returns the
    /// persisted concepts in ordinal order. Calls SaveChanges internally.
    /// </summary>
    public async Task<IReadOnlyList<Concept>> ExtractAsync(Source source, CancellationToken ct = default)
    {
        using var schemaDoc = JsonDocument.Parse(InputSchemaJson);

        var result = await SchemaRetry.InvokeAsync(
            anthropic: _anthropic,
            model: _model,
            systemPrompt: SystemPrompt,
            userMessage: source.Body,
            toolName: ToolName,
            toolDescription: ToolDescription,
            inputSchema: schemaDoc.RootElement,
            requiredArrayProperty: "concepts",
            ct: ct);

        var concepts = new List<Concept>();
        var ordinal = 1;
        foreach (var item in result.GetProperty("concepts").EnumerateArray())
        {
            concepts.Add(new Concept
            {
                SourceId = source.Id,
                Label    = item.GetProperty("label").GetString() ?? "",
                Summary  = item.GetProperty("summary").GetString() ?? "",
                Ordinal  = ordinal++,
            });
        }

        _db.Concepts.AddRange(concepts);
        await _db.SaveChangesAsync(ct);
        return concepts;
    }
}
