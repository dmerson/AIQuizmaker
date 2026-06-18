// Fake IAnthropicClient for tests.
// Configured by QuizMakerFactory.WithFakeAnthropic before each scenario.

using System.Text.Json;
using QuizMaker.Api.Endpoints.Generation;

namespace QuizMaker.Api.Tests;

/// <summary>
/// Returns canned responses for Anthropic API calls regardless of input.
/// Mutated by <see cref="QuizMakerFactory.WithFakeAnthropic"/> before each
/// test scenario.
/// </summary>
public sealed class FakeAnthropic : IAnthropicClient
{
    private Func<Task<JsonElement>>? _responseFactory;

    /// <summary>
    /// Configures the fake to simulate one concept + one MC question scenario.
    /// </summary>
    public static FakeAnthropic OneConceptOneMcQuestion()
    {
        var fake = new FakeAnthropic();
        // Returns a canned concepts-like response — shape doesn't matter for T10's tests.
        fake._responseFactory = () => Task.FromResult(
            JsonDocument.Parse(
                "{\"concepts\":[{\"label\":\"Photosynthesis\",\"summary\":\"Plants convert light to energy.\",\"ordinal\":1}]}")
            .RootElement.Clone());
        return fake;
    }

    /// <summary>
    /// Configures the fake for scenarios where Anthropic must not be called.
    /// </summary>
    public static FakeAnthropic Unused() => new();

    /// <summary>
    /// Called by <see cref="QuizMakerFactory.WithFakeAnthropic"/> to push
    /// settings into the shared singleton.
    /// </summary>
    public void Configure(FakeAnthropic settings)
    {
        _responseFactory = settings._responseFactory;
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
        if (_responseFactory is null)
            throw new InvalidOperationException(
                "FakeAnthropic not configured — call Configure() first.");
        return _responseFactory();
    }
}
