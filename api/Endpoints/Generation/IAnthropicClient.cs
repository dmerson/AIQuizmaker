namespace QuizMaker.Api.Endpoints.Generation;

// Minimal interface — real implementation is T13. Stubbed here so the
// FakeAnthropic test helper can compile without T13.
public interface IAnthropicClient { }

// No-op production placeholder until T13 supplies the real Anthropic adapter.
internal sealed class NoOpAnthropicClient : IAnthropicClient { }
