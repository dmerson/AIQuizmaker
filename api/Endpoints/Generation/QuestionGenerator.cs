// Pass 2 of generation: generate one MC question per concept using
// the ReturnQuestions tool, tag each to its concept, and persist Question rows.

using System.Text.Json;
using Microsoft.Extensions.Configuration;
using QuizMaker.Api.Data;
using QuizMaker.Api.Models;

namespace QuizMaker.Api.Endpoints.Generation;

/// <summary>
/// Pass 2 of generation: writes one multiple-choice question per concept using
/// the ReturnQuestions tool, tags each to its concept by label, and persists
/// Question rows. All questions are committed in a single SaveChanges (atomic).
/// </summary>
public sealed class QuestionGenerator
{
    private const string ToolName = "ReturnQuestions";
    private const string ToolDescription =
        "Write one multiple-choice question per concept that tests understanding of it.";
    private const string SystemPrompt =
        "Write one multiple_choice question per concept that best tests that concept. " +
        "Cover every concept. Each question has exactly four choices and one correct answer.";

    // MC-ONLY: kind enum restricted to a single value so the model cannot pick cloze/open_recall.
    private static readonly string InputSchemaJson = """
    {
      "type": "object",
      "properties": {
        "questions": {
          "type": "array",
          "items": {
            "type": "object",
            "properties": {
              "concept_label": { "type": "string", "description": "Label of the concept this question tests" },
              "kind":          { "type": "string", "enum": ["multiple_choice"] },
              "prompt":        { "type": "string", "description": "The question text" },
              "body": {
                "type": "object",
                "properties": {
                  "choices":      { "type": "array", "items": { "type": "string" } },
                  "answer_index": { "type": "integer" }
                },
                "required": ["choices", "answer_index"]
              }
            },
            "required": ["concept_label", "kind", "prompt", "body"]
          }
        }
      },
      "required": ["questions"]
    }
    """;

    private readonly IAnthropicClient _anthropic;
    private readonly AppDbContext _db;
    private readonly string _model;

    public QuestionGenerator(IAnthropicClient anthropic, AppDbContext db, IConfiguration config)
    {
        _anthropic = anthropic;
        _db = db;
        _model = config["Anthropic:Model"] ?? "claude-haiku-4-5-20251001";
    }

    /// <summary>
    /// Generates and persists MC questions for the given source and concepts.
    /// Each question is tagged to its concept by label. Questions whose
    /// concept_label does not match a known concept are skipped. Questions
    /// whose kind is not multiple_choice are also skipped (defensive).
    /// All persisted in a single SaveChanges (atomic).
    /// </summary>
    public async Task<IReadOnlyList<Question>> GenerateAsync(
        Source source, IReadOnlyList<Concept> concepts, CancellationToken ct = default)
    {
        using var schemaDoc = JsonDocument.Parse(InputSchemaJson);

        // Build user message: source text + concept list from pass 1.
        var conceptList = string.Join("\n", concepts.Select(c => $"- {c.Label}: {c.Summary}"));
        var userMessage = $"Passage:\n{source.Body}\n\nConcepts:\n{conceptList}";

        var result = await SchemaRetry.InvokeAsync(
            anthropic: _anthropic,
            model: _model,
            systemPrompt: SystemPrompt,
            userMessage: userMessage,
            toolName: ToolName,
            toolDescription: ToolDescription,
            inputSchema: schemaDoc.RootElement,
            requiredArrayProperty: "questions",
            ct: ct);

        // Map concept label → id for tagging (case-insensitive to be robust).
        var conceptIdByLabel = concepts.ToDictionary(
            c => c.Label,
            c => c.Id,
            StringComparer.OrdinalIgnoreCase);

        var questions = new List<Question>();
        foreach (var item in result.GetProperty("questions").EnumerateArray())
        {
            var label = item.GetProperty("concept_label").GetString() ?? "";
            if (!conceptIdByLabel.TryGetValue(label, out var conceptId))
                continue; // skip questions referencing an unknown concept

            // MC-only: read and validate kind so persisted Kind reflects the response.
            var kindStr = item.GetProperty("kind").GetString();
            if (kindStr != "multiple_choice")
                continue; // defensive: skip anything not MC in the MC-only pass

            var body = item.GetProperty("body");

            questions.Add(new Question
            {
                SourceId  = source.Id,
                ConceptId = conceptId,
                Kind      = QuestionKind.MultipleChoice,
                Prompt    = item.GetProperty("prompt").GetString() ?? "",
                Body      = body.GetRawText(), // persist MC body JSON verbatim
            });
        }

        _db.Questions.AddRange(questions);
        await _db.SaveChangesAsync(ct); // atomic: all questions in one transaction
        return questions;
    }
}
