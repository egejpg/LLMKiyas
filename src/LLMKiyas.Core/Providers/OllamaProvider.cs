using System.Net;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace LLMKiyas.Core.Providers;

/// <summary>Ollama yerel sunucusu (/api/chat, satır satır JSON akışı).</summary>
public sealed class OllamaProvider(ProviderInfo info, HttpClient http, string? baseUrl, string? apiKey)
    : LlmProviderBase(info, http, baseUrl, apiKey)
{
    public override async IAsyncEnumerable<StreamChunk> StreamAsync(
        ChatRequest request, [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        using var req = new HttpRequestMessage(HttpMethod.Post, $"{BaseUrl}/api/chat")
        {
            Content = JsonContent(BuildBody(request)),
        };
        SetBearer(req, ApiKey); // uzak/korumalı Ollama sunucuları için isteğe bağlı

        using var response = await SendAsync(req, cancellationToken).ConfigureAwait(false);
        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        await foreach (var line in ReadLinesAsync(stream, cancellationToken).ConfigureAwait(false))
        {
            foreach (var chunk in ParseLine(line))
                yield return chunk;
        }
    }

    internal static JsonObject BuildBody(ChatRequest request)
    {
        var messages = new JsonArray();
        if (!string.IsNullOrWhiteSpace(request.SystemPrompt))
            messages.Add(new JsonObject { ["role"] = "system", ["content"] = request.SystemPrompt });
        messages.Add(new JsonObject { ["role"] = "user", ["content"] = request.Prompt });

        return new JsonObject
        {
            ["model"] = request.Model,
            ["messages"] = messages,
            ["stream"] = true,
            ["options"] = new JsonObject
            {
                ["temperature"] = request.Temperature,
                ["num_predict"] = request.MaxTokens,
            },
        };
    }

    public static IEnumerable<StreamChunk> ParseLine(string line)
    {
        if (TryParseJson(line) is not { } doc) yield break;

        using (doc)
        {
            var root = doc.RootElement;
            if (GetString(root, "error") is { } error)
                throw new LlmException($"Ollama hata bildirdi: {error}");

            var message = GetObject(root, "message");
            if (GetString(message, "thinking") is { Length: > 0 } thinking)
                yield return StreamChunk.FromReasoning(thinking);
            if (GetString(message, "content") is { Length: > 0 } content)
                yield return StreamChunk.FromText(content);

            if (root.TryGetProperty("done", out var done) && done.ValueKind == JsonValueKind.True)
            {
                yield return new StreamChunk
                {
                    Usage = new TokenUsage(GetInt(root, "prompt_eval_count"), GetInt(root, "eval_count")),
                    FinishReason = GetString(root, "done_reason") ?? "stop",
                };
            }
        }
    }

    protected override string DescribeError(HttpStatusCode status, string body)
    {
        var message = base.DescribeError(status, body);
        if (status == HttpStatusCode.NotFound && body.Contains("not found", StringComparison.OrdinalIgnoreCase))
            message += " — Modeli indirmek için terminalde: ollama pull <model-adı>";
        return message;
    }

    public override async Task<IReadOnlyList<string>> ListModelsAsync(CancellationToken cancellationToken = default)
    {
        using var req = new HttpRequestMessage(HttpMethod.Get, $"{BaseUrl}/api/tags");
        SetBearer(req, ApiKey);
        using var response = await SendAsync(req, cancellationToken).ConfigureAwait(false);
        var json = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        using var doc = JsonDocument.Parse(json);

        var list = new List<string>();
        if (doc.RootElement.TryGetProperty("models", out var models) && models.ValueKind == JsonValueKind.Array)
        {
            foreach (var m in models.EnumerateArray())
                if (GetString(m, "name") is { } name) list.Add(name);
        }
        list.Sort(StringComparer.OrdinalIgnoreCase);
        return list;
    }
}
