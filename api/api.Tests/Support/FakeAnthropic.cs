// Fake IAnthropicClient for tests.
// Configured by QuizMakerFactory.WithFakeAnthropic before each scenario.
//
// Supports sequenced responses per tool: each call to CallToolAsync consumes
// the next response in the list for that tool; if calls exceed the list, the
// LAST entry is reused. This lets tests script multi-call scenarios (e.g. two
// sequential ReturnQuestions calls with different payloads).

using System.Text.Json;
using QuizMaker.Api.Endpoints.Generation;

namespace QuizMaker.Api.Tests;

/// <summary>
/// Returns canned responses for Anthropic API calls, keyed by tool name.
/// Each tool can have an ordered list of responses consumed in sequence.
/// Mutated by <see cref="QuizMakerFactory.WithFakeAnthropic"/> before each
/// test scenario.
/// <para>
/// Call counts are tracked in a shared <see cref="Dictionary{TKey,TValue}"/> so
/// that reading <see cref="FillGapCallCount"/> on the settings instance (the one
/// the spec holds) reflects calls made through the injected singleton — after
/// <see cref="Configure"/> links both instances to the same dictionary.
/// </para>
/// </summary>
public sealed class FakeAnthropic : IAnthropicClient
{
    // Keyed by tool name → ordered list of canned tool-input JSON responses.
    // Calls consume responses in order; extra calls reuse the last entry.
    private readonly Dictionary<string, List<string>> _responsesByTool = new();

    // Shared call-count dictionary — linked between settings and singleton by Configure().
    private Dictionary<string, int> _callCountByTool = new();

    // When set, CallToolAsync invokes this action (which throws) before any response lookup.
    private Action? _throwOnCall;

    /// <summary>
    /// Appends a canned tool-input JSON response for the given tool name. Fluent.
    /// Multiple calls for the same tool name queue up responses consumed in order.
    /// </summary>
    public FakeAnthropic WithToolResponse(string toolName, string inputJson)
    {
        if (!_responsesByTool.TryGetValue(toolName, out var list))
        {
            list = new List<string>();
            _responsesByTool[toolName] = list;
        }
        list.Add(inputJson);
        return this;
    }

    /// <summary>
    /// Number of fill-gap retry ReturnQuestions calls — i.e. ReturnQuestions calls
    /// beyond the first one. Zero when no retry was triggered.
    /// </summary>
    public int FillGapCallCount =>
        _callCountByTool.TryGetValue("ReturnQuestions", out var n) ? Math.Max(0, n - 1) : 0;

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

    /// <summary>Simulates the AI provider being unreachable (transport/5xx after retries).</summary>
    public static FakeAnthropic TransportFailure()
    {
        var fake = new FakeAnthropic();
        fake._throwOnCall = () => throw new AiUnavailableException("Simulated transport failure.");
        return fake;
    }

    /// <summary>Simulates a schema-violating ReturnConcepts response (missing "concepts" array).</summary>
    public static FakeAnthropic InvalidConceptsResponse()
        => new FakeAnthropic().WithToolResponse("ReturnConcepts", "{\"unexpected\":\"shape\"}");

    /// <summary>
    /// 3 concepts; first ReturnQuestions covers Alpha+Beta; the fill-gap retry covers Gamma.
    /// Expects FillGapCallCount == 1 and all concepts covered after the retry.
    /// </summary>
    public static FakeAnthropic ThreeConceptsCoverTwoOnFirstPassFillRestOnRetry()
        => WithConcepts(("Alpha", "a"), ("Beta", "b"), ("Gamma", "g"))
            .AndMcQuestions(   // first ReturnQuestions response — covers Alpha + Beta only
                ("Alpha", "Qa?", new[] { "a", "b", "c", "d" }, 0),
                ("Beta",  "Qb?", new[] { "a", "b", "c", "d" }, 1))
            .AndMcQuestions(   // second ReturnQuestions response (fill-gap) — covers Gamma
                ("Gamma", "Qg?", new[] { "a", "b", "c", "d" }, 2));

    /// <summary>
    /// 3 concepts; first pass covers Alpha+Beta; retry ALSO fails to cover Gamma.
    /// The retry response references "Alpha" which is not in the uncovered subset,
    /// so QuestionGenerator skips it and Gamma stays uncovered.
    /// </summary>
    public static FakeAnthropic ThreeConceptsRetryAlsoFails()
        => WithConcepts(("Alpha", "a"), ("Beta", "b"), ("Gamma", "g"))
            .AndMcQuestions(
                ("Alpha", "Qa?",  new[] { "a", "b", "c", "d" }, 0),
                ("Beta",  "Qb?",  new[] { "a", "b", "c", "d" }, 1))
            .AndMcQuestions(   // retry returns a question for Alpha (NOT Gamma) → Gamma stays uncovered
                ("Alpha", "Qa2?", new[] { "a", "b", "c", "d" }, 0));

    /// <summary>
    /// Appends a ReturnQuestions response: MC questions tagged by concept label.
    /// Composes with <see cref="WithConcepts"/> — call this on the returned instance.
    /// Calling this method twice queues two sequential responses for ReturnQuestions.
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

    /// <summary>
    /// Appends a ReturnQuestions response containing a mix of all three question kinds.
    /// Each entry in <paramref name="questions"/> is a pre-serialized JSON item string
    /// (the element of the "questions" array). Use the static helpers
    /// <see cref="McItem"/>, <see cref="ClozeItem"/>, and <see cref="OpenRecallItem"/>
    /// to build each item without hand-rolling JSON.
    /// Composes with <see cref="WithConcepts"/> — call this on the returned instance.
    /// </summary>
    public FakeAnthropic AndMixedQuestions(params string[] questionItems)
    {
        var items = string.Join(",", questionItems);
        return WithToolResponse("ReturnQuestions", $"{{\"questions\":[{items}]}}");
    }

    /// <summary>Builds a multiple_choice item JSON string for use with <see cref="AndMixedQuestions"/>.</summary>
    public static string McItem(string conceptLabel, string prompt, string[] choices, int answerIndex)
    {
        var choicesJson = string.Join(",", choices.Select(c => JsonSerializer.Serialize(c)));
        return $"{{\"concept_label\":{JsonSerializer.Serialize(conceptLabel)}," +
               $"\"kind\":\"multiple_choice\"," +
               $"\"prompt\":{JsonSerializer.Serialize(prompt)}," +
               $"\"body\":{{\"choices\":[{choicesJson}],\"answer_index\":{answerIndex}}}}}";
    }

    /// <summary>
    /// Builds a cloze item JSON string for use with <see cref="AndMixedQuestions"/>.
    /// <paramref name="segments"/> is an alternating sequence of (isBlank, text) tuples
    /// where isBlank=true emits {"blank":"text"} and isBlank=false emits {"text":"text"}.
    /// </summary>
    public static string ClozeItem(string conceptLabel, string prompt,
        params (bool isBlank, string text)[] segments)
    {
        var segsJson = string.Join(",", segments.Select(s =>
            s.isBlank
                ? $"{{\"blank\":{JsonSerializer.Serialize(s.text)}}}"
                : $"{{\"text\":{JsonSerializer.Serialize(s.text)}}}"));
        return $"{{\"concept_label\":{JsonSerializer.Serialize(conceptLabel)}," +
               $"\"kind\":\"cloze\"," +
               $"\"prompt\":{JsonSerializer.Serialize(prompt)}," +
               $"\"body\":{{\"segments\":[{segsJson}]}}}}";
    }

    /// <summary>Builds an open_recall item JSON string for use with <see cref="AndMixedQuestions"/>.</summary>
    public static string OpenRecallItem(string conceptLabel, string prompt,
        string expectedAnswer, string gradingNotes)
    {
        return $"{{\"concept_label\":{JsonSerializer.Serialize(conceptLabel)}," +
               $"\"kind\":\"open_recall\"," +
               $"\"prompt\":{JsonSerializer.Serialize(prompt)}," +
               $"\"body\":{{\"expected_answer\":{JsonSerializer.Serialize(expectedAnswer)}," +
               $"\"grading_notes\":{JsonSerializer.Serialize(gradingNotes)}}}}}";
    }

    /// <summary>
    /// Pushes settings into the shared singleton and links the settings instance's
    /// call-count dictionary to the singleton's, so <see cref="FillGapCallCount"/>
    /// read on the settings instance reflects calls made through the singleton.
    /// </summary>
    public void Configure(FakeAnthropic settings)
    {
        _responsesByTool.Clear();
        foreach (var kv in settings._responsesByTool)
            _responsesByTool[kv.Key] = new List<string>(kv.Value);

        // Copy the throw-on-call action (null = no throwing).
        _throwOnCall = settings._throwOnCall;

        // Create a fresh shared call-count dictionary and link it to both instances
        // so that FillGapCallCount on the settings object reflects singleton calls.
        var sharedCounts = new Dictionary<string, int>();
        _callCountByTool = sharedCounts;
        settings._callCountByTool = sharedCounts;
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
        // If a transport-failure simulation is configured, throw before any response lookup.
        _throwOnCall?.Invoke();

        if (!_responsesByTool.TryGetValue(toolName, out var list) || list.Count == 0)
            throw new InvalidOperationException(
                $"FakeAnthropic has no configured response for tool '{toolName}'.");

        var idx = _callCountByTool.TryGetValue(toolName, out var c) ? c : 0;
        _callCountByTool[toolName] = idx + 1;

        // Reuse last entry if calls exceed the configured list length.
        var json = idx < list.Count ? list[idx] : list[^1];
        using var doc = JsonDocument.Parse(json);
        return Task.FromResult(doc.RootElement.Clone());
    }
}
