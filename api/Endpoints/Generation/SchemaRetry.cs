using System.Text.Json;

namespace QuizMaker.Api.Endpoints.Generation;

/// <summary>
/// Invokes an Anthropic tool call and validates the response contains the required
/// top-level array property. Retries the call exactly once on a schema violation;
/// throws <see cref="AiInvalidResponseException"/> if the second attempt is also invalid.
/// </summary>
internal static class SchemaRetry
{
    public static async Task<JsonElement> InvokeAsync(
        IAnthropicClient anthropic,
        string model,
        string systemPrompt,
        string userMessage,
        string toolName,
        string toolDescription,
        JsonElement inputSchema,
        string requiredArrayProperty,
        CancellationToken ct)
    {
        for (var attempt = 0; attempt < 2; attempt++)
        {
            var result = await anthropic.CallToolAsync(
                model, systemPrompt, userMessage, toolName, toolDescription, inputSchema, ct);

            if (result.ValueKind == JsonValueKind.Object
                && result.TryGetProperty(requiredArrayProperty, out var prop)
                && prop.ValueKind == JsonValueKind.Array)
            {
                return result;
            }
            // Invalid shape — loop retries once, then falls through to throw.
        }

        throw new AiInvalidResponseException(
            $"Anthropic '{toolName}' response missing '{requiredArrayProperty}' array after one retry.");
    }
}
