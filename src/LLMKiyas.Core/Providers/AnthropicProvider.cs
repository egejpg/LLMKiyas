using LLMKiyas.Core.Localization;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace LLMKiyas.Core.Providers;

/// <summary>Anthropic Messages API (Claude), SSE akışı.</summary>
public sealed class AnthropicProvider(ProviderInfo info, HttpClient http, string? baseUrl, string? apiKey)
    : LlmProviderBase(info, http, baseUrl, apiKey)
{
    private const string ApiVersion = "2023-06-01";

    public override async IAsyncEnumerable<StreamChunk> StreamAsync(
        ChatRequest request, [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        EnsureApiKey();

        using var response = await SendWithTemperatureFallbackAsync(withTemp =>
        {
            var req = new HttpRequestMessage(HttpMethod.Post, $"{BaseUrl}/messages")
            {
                Content = JsonContent(BuildBody(request, withTemp)),
            };
            AddHeaders(req);
            return req;
        }, cancellationToken).ConfigureAwait(false);

        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        await foreach (var data in ReadSseDataAsync(stream, cancellationToken).ConfigureAwait(false))
        {
            foreach (var chunk in ParseChunk(data))
                yield return chunk;
        }
    }

    private void AddHeaders(HttpRequestMessage req)
    {
        req.Headers.TryAddWithoutValidation("x-api-key", ApiKey);
        req.Headers.TryAddWithoutValidation("anthropic-version", ApiVersion);
    }

    internal static JsonObject BuildBody(ChatRequest request, bool includeTemperature)
    {
        var body = new JsonObject
        {
            ["model"] = request.Model,
            ["max_tokens"] = request.MaxTokens,
            ["stream"] = true,
            ["messages"] = new JsonArray
            {
                new JsonObject { ["role"] = "user", ["content"] = request.Prompt },
            },
        };
        if (includeTemperature) body["temperature"] = Math.Clamp(request.Temperature, 0, 1); // Claude 0–1 aralığını kabul eder
        if (!string.IsNullOrWhiteSpace(request.SystemPrompt)) body["system"] = request.SystemPrompt;
        return body;
    }

    public static IEnumerable<StreamChunk> ParseChunk(string data)
    {
        if (TryParseJson(data) is not { } doc) yield break;

        using (doc)
        {
            var root = doc.RootElement;
            switch (GetString(root, "type"))
            {
                case "message_start":
                {
                    var usage = GetObject(GetObject(root, "message"), "usage");
                    if (usage.ValueKind == JsonValueKind.Object)
                        yield return new StreamChunk { Usage = new TokenUsage(GetInt(usage, "input_tokens"), GetInt(usage, "output_tokens")) };
                    break;
                }
                case "content_block_delta":
                {
                    var delta = GetObject(root, "delta");
                    switch (GetString(delta, "type"))
                    {
                        case "text_delta" when GetString(delta, "text") is { Length: > 0 } text:
                            yield return StreamChunk.FromText(text);
                            break;
                        case "thinking_delta" when GetString(delta, "thinking") is { Length: > 0 } thinking:
                            yield return StreamChunk.FromReasoning(thinking);
                            break;
                    }
                    break;
                }
                case "message_delta":
                {
                    var usage = GetObject(root, "usage");
                    if (usage.ValueKind == JsonValueKind.Object)
                        yield return new StreamChunk { Usage = new TokenUsage(GetInt(usage, "input_tokens"), GetInt(usage, "output_tokens")) };
                    if (GetString(GetObject(root, "delta"), "stop_reason") is { } stop)
                        yield return new StreamChunk { FinishReason = stop };
                    break;
                }
                case "error":
                {
                    var error = GetObject(root, "error");
                    throw new LlmException(Loc.T("Error.StreamError", "Claude", GetString(error, "message") ?? error.ToString()));
                }
            }
        }
    }

    public override async Task<IReadOnlyList<string>> ListModelsAsync(CancellationToken cancellationToken = default)
    {
        EnsureApiKey();
        using var req = new HttpRequestMessage(HttpMethod.Get, $"{BaseUrl}/models?limit=1000");
        AddHeaders(req);
        using var response = await SendAsync(req, cancellationToken).ConfigureAwait(false);
        var json = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        using var doc = JsonDocument.Parse(json);

        var list = new List<string>();
        if (doc.RootElement.TryGetProperty("data", out var data) && data.ValueKind == JsonValueKind.Array)
        {
            foreach (var m in data.EnumerateArray())
                if (GetString(m, "id") is { } id) list.Add(id);
        }
        return list;
    }
}
