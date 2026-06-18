// Pass 2 of generation: generate one question per concept (mixed kinds) using
// the ReturnQuestions tool, tag each to its concept, and persist Question rows.

using System.Text.Json;
using Microsoft.Extensions.Configuration;
using QuizMaker.Api.Data;
using QuizMaker.Api.Models;

namespace QuizMaker.Api.Endpoints.Generation;

/// <summary>
/// Pass 2 of generation: writes one question per concept (picking the best kind —
/// multiple_choice, cloze, or open_recall) using the ReturnQuestions tool, tags
/// each to its concept by label, and persists Question rows. All questions are
/// committed in a single SaveChanges (atomic).
/// </summary>
public sealed class QuestionGenerator
{
    private const string ToolName = "ReturnQuestions";
    private const string ToolDescription =
        "Write one question per concept that tests understanding of it. " +
        "Choose the most effective kind for each concept: " +
        "multiple_choice for recognition, cloze for fill-in-the-blank recall, " +
        "open_recall for deep explanation.";
    private const string SystemPrompt =
        "Write one question per concept that best tests that concept. " +
        "Cover every concept. Choose the kind that best fits each concept: " +
        "- multiple_choice: provide exactly four choices and one correct answer_index (0-based). " +
        "- cloze: provide segments as an array where each element is either {\"text\":\"...\"} or {\"blank\":\"...\"} — the blank is the key term to recall. " +
        "- open_recall: provide expected_answer (the ideal answer) and grading_notes (how to evaluate responses). " +
        "Use a mix of kinds across concepts.";

    // Accepts all three question kinds. The body is a generic object (no required
    // sub-properties) so cloze and open_recall shapes are not rejected by schema validation.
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
              "kind":          { "type": "string", "enum": ["multiple_choice", "cloze", "open_recall"] },
              "prompt":        { "type": "string", "description": "The question text" },
              "body":          { "type": "object", "description": "Kind-specific body: multiple_choice has choices+answer_index; cloze has segments array; open_recall has expected_answer+grading_notes" }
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
    /// Generates and persists questions for the given source and concepts.
    /// Each question is tagged to its concept by label. Questions whose
    /// concept_label does not match a known concept are skipped. Questions
    /// whose kind is not a recognized value are also skipped (defensive).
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

            // Map the kind string to the enum. Skip genuinely unknown kinds (defensive).
            var kindStr = item.GetProperty("kind").GetString();
            if (!TryParseKind(kindStr, out var kind))
                continue;

            var body = item.GetProperty("body");

            questions.Add(new Question
            {
                SourceId  = source.Id,
                ConceptId = conceptId,
                Kind      = kind,
                Prompt    = item.GetProperty("prompt").GetString() ?? "",
                Body      = body.GetRawText(), // persist body JSON verbatim regardless of kind
            });
        }

        _db.Questions.AddRange(questions);
        await _db.SaveChangesAsync(ct); // atomic: all questions in one transaction
        return questions;
    }

    /// <summary>
    /// Maps a kind string from the tool response to <see cref="QuestionKind"/>.
    /// Returns false for genuinely unknown strings so the caller can skip them defensively.
    /// </summary>
    private static bool TryParseKind(string? kindStr, out QuestionKind kind)
    {
        kind = kindStr switch
        {
            "multiple_choice" => QuestionKind.MultipleChoice,
            "cloze"           => QuestionKind.Cloze,
            "open_recall"     => QuestionKind.OpenRecall,
            _                 => default,
        };
        return kindStr is "multiple_choice" or "cloze" or "open_recall";
    }
}
