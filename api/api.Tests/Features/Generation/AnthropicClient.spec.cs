// GEN — AnthropicHttpClient wire-format and response-parsing
//
// Unit-level spec: builds AnthropicHttpClient directly with a stub
// HttpMessageHandler so no real HTTP is performed. Verifies:
//   1. The correct endpoint is called
//   2. Required Anthropic headers are sent
//   3. The request body contains the model and tool metadata
//   4. The tool's input field is extracted and returned

using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using QuizMaker.Api.Endpoints.Generation;
using Xunit;

namespace QuizMaker.Api.Tests.Features.Generation;

// ── Stub handler ──────────────────────────────────────────────────────────────

internal sealed class StubHttpHandler : HttpMessageHandler
{
    private readonly HttpResponseMessage _response;
    public HttpRequestMessage? LastRequest { get; private set; }

    /// <summary>
    /// Raw request body captured synchronously before the content is disposed.
    /// </summary>
    public string? LastRequestBody { get; private set; }

    public StubHttpHandler(string json)
        => _response = new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json")
        };

    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request, CancellationToken cancellationToken)
    {
        LastRequest = request;
        // Read the body here — the HttpRequestMessage content will be disposed
        // by the caller after SendAsync returns.
        if (request.Content is not null)
            LastRequestBody = await request.Content.ReadAsStringAsync(cancellationToken);
        return _response;
    }
}

// ── Canned Anthropic fixture ──────────────────────────────────────────────────

file static class Fixtures
{
    public const string ToolUseResponse = """
        {
          "content": [
            {
              "type": "tool_use",
              "id": "toolu_test",
              "name": "ReturnConcepts",
              "input": { "concepts": [{ "label": "Photosynthesis", "summary": "Plants convert light", "ordinal": 1 }] }
            }
          ],
          "stop_reason": "tool_use"
        }
        """;

    public static JsonElement EmptyObjectSchema =>
        JsonDocument.Parse("{\"type\":\"object\",\"properties\":{},\"required\":[]}").RootElement;
}

// ── Feature ───────────────────────────────────────────────────────────────────

public sealed class AnthropicClientFeature
{
    public sealed class ToolCallWithValidResponse
    {
        private readonly StubHttpHandler _handler;
        private readonly JsonElement _result;

        public ToolCallWithValidResponse()
        {
            _handler = new StubHttpHandler(Fixtures.ToolUseResponse);

            var httpClient = new HttpClient(_handler);

            var config = new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["Anthropic:ApiKey"] = "test-api-key"
                })
                .Build();

            var client = new AnthropicHttpClient(httpClient, config);

            _result = client.CallToolAsync(
                model: "claude-haiku-4-5-20251001",
                systemPrompt: "You are a quiz generator.",
                userMessage: "Extract concepts from this text.",
                toolName: "ReturnConcepts",
                toolDescription: "Returns a list of concepts.",
                inputSchema: Fixtures.EmptyObjectSchema)
                .GetAwaiter().GetResult();
        }

        [Fact]
        public void sends_post_to_messages_endpoint()
        {
            Assert.Equal(
                "https://api.anthropic.com/v1/messages",
                _handler.LastRequest!.RequestUri!.ToString());
        }

        [Fact]
        public void includes_api_key_header()
        {
            Assert.True(
                _handler.LastRequest!.Headers.TryGetValues("x-api-key", out var values)
                && values.Contains("test-api-key"));
        }

        [Fact]
        public void includes_anthropic_version_header()
        {
            Assert.True(
                _handler.LastRequest!.Headers.TryGetValues("anthropic-version", out var values)
                && values.Contains("2023-06-01"));
        }

        [Fact]
        public void request_body_contains_model()
        {
            var body = ReadRequestBody();
            Assert.Equal("claude-haiku-4-5-20251001", body.GetProperty("model").GetString());
        }

        [Fact]
        public void request_body_contains_tool_name()
        {
            var body = ReadRequestBody();
            var toolName = body
                .GetProperty("tools")[0]
                .GetProperty("name")
                .GetString();
            Assert.Equal("ReturnConcepts", toolName);
        }

        [Fact]
        public void request_body_forces_tool_via_tool_choice()
        {
            var body = ReadRequestBody();
            var toolChoice = body.GetProperty("tool_choice");
            Assert.Equal("tool", toolChoice.GetProperty("type").GetString());
        }

        [Fact]
        public void returns_decoded_tool_input()
        {
            var concepts = _result.GetProperty("concepts");
            Assert.Equal(JsonValueKind.Array, concepts.ValueKind);
            Assert.Equal("Photosynthesis", concepts[0].GetProperty("label").GetString());
        }

        // ── Helper ────────────────────────────────────────────────────────────

        private JsonElement ReadRequestBody()
        {
            var json = _handler.LastRequestBody
                ?? throw new InvalidOperationException("No request body captured.");
            return JsonDocument.Parse(json).RootElement;
        }
    }
}
