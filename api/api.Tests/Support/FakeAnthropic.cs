// Fake IAnthropicClient for tests.
// Configured by QuizMakerFactory.WithFakeAnthropic before each scenario.

using System.Text.Json;
using QuizMaker.Api.Endpoints.Generation;

namespace QuizMaker.Api.Tests;

/// <summary>
/// Returns canned responses for Anthropic API calls, keyed by tool name.
/// Mutated by <see cref="QuizMakerFactory.WithFakeAnthropic"/> before each
/// test scenario.
/// </summary>
public sealed class FakeAnthropic : IAnthropicClient
{
    // Keyed by tool name → canned tool-input JSON the model "returns".
    private readonly Dictionary<string, string> _responsesByTool = new();

    /// <summary>Sets the canned tool-input JSON for a given tool name. Fluent.</summary>
    public FakeAnthropic WithToolResponse(string toolName, string inputJson)
    {
        _responsesByTool[toolName] = inputJson;
        return this;
    }

    /// <summary>Configures a concepts response for ReturnConcepts (ordinal order = array order).</summary>
    public static FakeAnthropic WithConcepts(params (string label, string summary)[] concepts)
    {
        var items = string.Join(",", concepts.Select(c =>
            $"{{\"label\":{JsonSerializer.Serialize(c.label)},\"summary\":{JsonSerializer.Serialize(c.summary)}}}"));
        return new FakeAnthropic().WithToolResponse("ReturnConcepts", $"{{\"concepts\":[{items}]}}");
    }

    /// <summary>Back-compat: one concept + one MC question scenario (T10 CreateSource spec).</summary>
    public static FakeAnthropic OneConceptOneMcQuestion()
        => WithConcepts(("Photosynthesis", "Plants convert light to energy."))
            .AndMcQuestions(("Photosynthesis", "What do plants convert light into?",
                new[] { "Energy", "Water", "Soil", "Air" }, 0));

    /// <summary>Anthropic must not be called in this scenario.</summary>
    public static FakeAnthropic Unused() => new();

    /// <summary>
    /// Sets a ReturnQuestions response: MC questions tagged by concept label.
    /// Composes with <see cref="WithConcepts"/> — call this on the returned instance.
    /// </summary>
    public FakeAnthropic AndMcQuestions(
        params (string conceptLabel, string prompt, string[] choices, int answerIndex)[] questions)
    {
        var items = string.Join(",", questions.Select(q =>
        {
            var choices = string.Join(",", q.choices.Select(c => JsonSerializer.Serialize(c)));
            return $"{{\"concept_label\":{JsonSerializer.Serialize(q.conceptLabel)}," +
                   $"\"kind\":\"multiple_choice\"," +
                   $"\"prompt\":{JsonSerializer.Serialize(q.prompt)}," +
                   $"\"body\":{{\"choices\":[{choices}],\"answer_index\":{q.answerIndex}}}}}";
        }));
        return WithToolResponse("ReturnQuestions", $"{{\"questions\":[{items}]}}");
    }

    /// <summary>Pushes settings into the shared singleton.</summary>
    public void Configure(FakeAnthropic settings)
    {
        _responsesByTool.Clear();
        foreach (var kv in settings._responsesByTool)
            _responsesByTool[kv.Key] = kv.Value;
    }

    public Task<JsonElement> CallToolAsync(
        string model,
        string systemPrompt,
        string userMessage,
        string toolName,
        string toolDescription,
        JsonElement inputSchema,
        CancellationToken ct = default)
    {
        if (!_responsesByTool.TryGetValue(toolName, out var json))
            throw new InvalidOperationException(
                $"FakeAnthropic has no configured response for tool '{toolName}'.");
        using var doc = JsonDocument.Parse(json);
        return Task.FromResult(doc.RootElement.Clone());
    }
}
