// Fake IAnthropicClient for tests.
// Configured by QuizMakerFactory.WithFakeAnthropic before each scenario.

using QuizMaker.Api.Endpoints.Generation;

namespace QuizMaker.Api.Tests;

/// <summary>
/// Returns canned responses for Anthropic API calls regardless of input.
/// Mutated by <see cref="QuizMakerFactory.WithFakeAnthropic"/> before each
/// test scenario. T13 will add real method stubs.
/// </summary>
public sealed class FakeAnthropic : IAnthropicClient
{
    // Factory methods used by specs:

    /// <summary>
    /// Configures the fake to simulate one concept + one MC question scenario.
    /// </summary>
    public static FakeAnthropic OneConceptOneMcQuestion() => new();

    /// <summary>
    /// Configures the fake for scenarios where Anthropic must not be called.
    /// </summary>
    public static FakeAnthropic Unused() => new();

    /// <summary>
    /// Called by <see cref="QuizMakerFactory.WithFakeAnthropic"/> to push
    /// settings into the shared singleton. No-op until T13.
    /// </summary>
    public void Configure(FakeAnthropic settings) { /* no-op until T13 */ }
}
