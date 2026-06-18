// Set via: dotnet user-secrets set "Anthropic:ApiKey" "sk-ant-..." --project api/

using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace QuizMaker.Api.Endpoints.Generation;

internal sealed class AnthropicHttpClient : IAnthropicClient
{
    private const string BaseUrl = "https://api.anthropic.com/v1/messages";
    private const string AnthropicVersion = "2023-06-01";
    private const int MaxRetries = 3;
    private static readonly TimeSpan RetryDelay = TimeSpan.FromSeconds(1);

    private readonly HttpClient _http;
    private readonly string _apiKey;

    public AnthropicHttpClient(HttpClient http, IConfiguration config)
    {
        _http = http;
        _apiKey = config["Anthropic:ApiKey"]
            ?? throw new InvalidOperationException(
                "Anthropic:ApiKey is missing from configuration.");
    }

    public async Task<JsonElement> CallToolAsync(
        string model,
        string systemPrompt,
        string userMessage,
        string toolName,
        string toolDescription,
        JsonElement inputSchema,
        CancellationToken ct = default)
    {
        var body = new JsonObject
        {
            ["model"] = model,
            ["max_tokens"] = 4096,
            ["system"] = systemPrompt,
            ["messages"] = new JsonArray
            {
                new JsonObject { ["role"] = "user", ["content"] = userMessage }
            },
            ["tools"] = new JsonArray
            {
                new JsonObject
                {
                    ["name"] = toolName,
                    ["description"] = toolDescription,
                    ["input_schema"] = JsonNode.Parse(inputSchema.GetRawText())
                }
            },
            ["tool_choice"] = new JsonObject
            {
                ["type"] = "tool",
                ["name"] = toolName
            }
        };

        for (var attempt = 0; attempt < MaxRetries; attempt++)
        {
            HttpResponseMessage? response = null;
            try
            {
                using var request = new HttpRequestMessage(HttpMethod.Post, BaseUrl)
                {
                    Content = JsonContent.Create(body)
                };
                request.Headers.Add("x-api-key", _apiKey);
                request.Headers.Add("anthropic-version", AnthropicVersion);

                response = await _http.SendAsync(request, ct);

                if ((int)response.StatusCode >= 500 && attempt < MaxRetries - 1)
                {
                    await Task.Delay(RetryDelay, ct);
                    continue;
                }

                if (!response.IsSuccessStatusCode)
                    throw new AiUnavailableException(
                        $"Anthropic API returned non-success status {(int)response.StatusCode}.");

                var doc = await response.Content.ReadFromJsonAsync<JsonDocument>(cancellationToken: ct)
                    ?? throw new InvalidOperationException("Anthropic returned empty response.");

                var toolUseBlock = doc.RootElement
                    .GetProperty("content")
                    .EnumerateArray()
                    .FirstOrDefault(b =>
                        b.TryGetProperty("type", out var t) && t.GetString() == "tool_use");

                if (toolUseBlock.ValueKind == JsonValueKind.Undefined)
                    throw new InvalidOperationException(
                        $"Anthropic response contained no tool_use block. stop_reason=" +
                        $"{doc.RootElement.GetProperty("stop_reason")}");

                return toolUseBlock.GetProperty("input").Clone();
            }
            catch (AiUnavailableException)
            {
                // Non-success HTTP status — propagate immediately (already past retries).
                throw;
            }
            catch (HttpRequestException ex) when (attempt < MaxRetries - 1)
            {
                await Task.Delay(RetryDelay, ct);
                _ = ex; // suppress unused-variable warning
            }
            catch (HttpRequestException ex)
            {
                throw new AiUnavailableException("Anthropic API request failed.", ex);
            }
            finally
            {
                response?.Dispose();
            }
        }

        throw new AiUnavailableException("Anthropic API unavailable after retries.");
    }
}
