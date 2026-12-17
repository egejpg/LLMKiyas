using LLMKiyas.Core.Localization;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace LLMKiyas.Core.Providers;

/// <summary>OpenAI Chat Completions uyumlu API'ler: OpenAI, Groq, OpenRouter, DeepSeek, LM Studio...</summary>
public sealed class OpenAiCompatibleProvider(ProviderInfo info, HttpClient http, string? baseUrl, string? apiKey)
    : LlmProviderBase(info, http, baseUrl, apiKey)
{
    public override async IAsyncEnumerable<StreamChunk> StreamAsync(
        ChatRequest request, [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        EnsureApiKey();

        using var response = await SendWithTemperatureFallbackAsync(withTemp =>
        {
            var req = new HttpRequestMessage(HttpMethod.Post, $"{BaseUrl}/chat/completions")
            {
                Content = JsonContent(BuildBody(request, withTemp)),
            };
            SetBearer(req, ApiKey);
            if (Info.Id == ProviderCatalog.OpenRouter.Id)
            {
                req.Headers.TryAddWithoutValidation("X-Title", "LLM Kiyas");
            }
            return req;
        }, cancellationToken).ConfigureAwait(false);

        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        await foreach (var data in ReadSseDataAsync(stream, cancellationToken).ConfigureAwait(false))
        {
            if (data == "[DONE]") yield break;
            foreach (var chunk in ParseChunk(data))
                yield return chunk;
        }
    }

    internal JsonObject BuildBody(ChatRequest request, bool includeTemperature)
    {
        var messages = new JsonArray();
        if (!string.IsNullOrWhiteSpace(request.SystemPrompt))
            messages.Add(new JsonObject { ["role"] = "system", ["content"] = request.SystemPrompt });
        messages.Add(new JsonObject { ["role"] = "user", ["content"] = request.Prompt });

        var body = new JsonObject
        {
            ["model"] = request.Model,
            ["messages"] = messages,
            ["stream"] = true,
            [Info.MaxTokensField] = request.MaxTokens,
        };
        if (includeTemperature) body["temperature"] = request.Temperature;
        if (Info.RequestStreamUsage) body["stream_options"] = new JsonObject { ["include_usage"] = true };
        return body;
    }

    /// <summary>Tek bir SSE "data" yükünü parçalara çevirir.</summary>
    public static IEnumerable<StreamChunk> ParseChunk(string data)
    {
        if (TryParseJson(data) is not { } doc) yield break;

        using (doc)
        {
            var root = doc.RootElement;

            var error = GetObject(root, "error");
            if (error.ValueKind != JsonValueKind.Undefined)
            {
                var msg = error.ValueKind == JsonValueKind.String ? error.GetString() : GetString(error, "message");
                throw new LlmException(Loc.T("Error.StreamError", Loc.T("Report.ColProvider"), msg ?? error.ToString()));
            }

            if (root.TryGetProperty("choices", out var choices) && choices.ValueKind == JsonValueKind.Array)
            {
                foreach (var choice in choices.EnumerateArray())
                {
                    var delta = GetObject(choice, "delta");
                    var reasoning = GetString(delta, "reasoning_content") ?? GetString(delta, "reasoning");
                    if (!string.IsNullOrEmpty(reasoning)) yield return StreamChunk.FromReasoning(reasoning);

                    var content = GetString(delta, "content");
                    if (!string.IsNullOrEmpty(content)) yield return StreamChunk.FromText(content);

                    var finish = GetString(choice, "finish_reason");
                    if (finish is not null) yield return new StreamChunk { FinishReason = finish };
                }
            }

            // Kullanım bilgisi: standart "usage" veya Groq'un "x_groq.usage" alanı.
            var usage = GetObject(root, "usage");
            if (usage.ValueKind != JsonValueKind.Object)
                usage = GetObject(GetObject(root, "x_groq"), "usage");
            if (usage.ValueKind == JsonValueKind.Object)
            {
                yield return new StreamChunk
                {
                    Usage = new TokenUsage(GetInt(usage, "prompt_tokens"), GetInt(usage, "completion_tokens")),
                };
            }
        }
    }

    public override async Task<IReadOnlyList<string>> ListModelsAsync(CancellationToken cancellationToken = default)
    {
        EnsureApiKey();
        using var req = new HttpRequestMessage(HttpMethod.Get, $"{BaseUrl}/models");
        SetBearer(req, ApiKey);
        using var response = await SendAsync(req, cancellationToken).ConfigureAwait(false);
        var json = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        using var doc = JsonDocument.Parse(json);

        var list = new List<string>();
        if (doc.RootElement.TryGetProperty("data", out var data) && data.ValueKind == JsonValueKind.Array)
        {
            foreach (var m in data.EnumerateArray())
                if (GetString(m, "id") is { } id) list.Add(id);
        }
        list.Sort(StringComparer.OrdinalIgnoreCase);
        return list;
    }
}
