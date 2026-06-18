using System.Text.Json;

namespace QuizMaker.Api.Endpoints.Generation;

public interface IAnthropicClient
{
    /// <summary>
    /// Calls the Anthropic Messages API with a single required tool.
    /// Forces the model to call the named tool and returns its input field.
    /// </summary>
    Task<JsonElement> CallToolAsync(
        string model,
        string systemPrompt,
        string userMessage,
        string toolName,
        string toolDescription,
        JsonElement inputSchema,
        CancellationToken ct = default);
}
