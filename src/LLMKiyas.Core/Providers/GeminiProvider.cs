using LLMKiyas.Core.Localization;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace LLMKiyas.Core.Providers;

/// <summary>Google Gemini API (generateContent, SSE akışı).</summary>
public sealed class GeminiProvider(ProviderInfo info, HttpClient http, string? baseUrl, string? apiKey)
    : LlmProviderBase(info, http, baseUrl, apiKey)
{
    public override async IAsyncEnumerable<StreamChunk> StreamAsync(
        ChatRequest request, [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        EnsureApiKey();
        var model = NormalizeModel(request.Model);

        using var response = await SendWithTemperatureFallbackAsync(withTemp =>
        {
            var req = new HttpRequestMessage(HttpMethod.Post,
                $"{BaseUrl}/models/{Uri.EscapeDataString(model)}:streamGenerateContent?alt=sse")
            {
                Content = JsonContent(BuildBody(request, withTemp)),
            };
            req.Headers.TryAddWithoutValidation("x-goog-api-key", ApiKey);
            return req;
        }, cancellationToken).ConfigureAwait(false);

        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        await foreach (var data in ReadSseDataAsync(stream, cancellationToken).ConfigureAwait(false))
        {
            foreach (var chunk in ParseChunk(data))
                yield return chunk;
        }
    }

    /// <summary>"models/gemini-x" biçiminde yazılmış model adını düzeltir.</summary>
    internal static string NormalizeModel(string model)
    {
        model = model.Trim();
        return model.StartsWith("models/", StringComparison.OrdinalIgnoreCase) ? model[7..] : model;
    }

    internal static JsonObject BuildBody(ChatRequest request, bool includeTemperature)
    {
        var generationConfig = new JsonObject { ["maxOutputTokens"] = request.MaxTokens };
        if (includeTemperature) generationConfig["temperature"] = request.Temperature;

        var body = new JsonObject
        {
            ["contents"] = new JsonArray
            {
                new JsonObject
                {
                    ["role"] = "user",
                    ["parts"] = new JsonArray { new JsonObject { ["text"] = request.Prompt } },
                },
            },
            ["generationConfig"] = generationConfig,
        };
        if (!string.IsNullOrWhiteSpace(request.SystemPrompt))
        {
            body["systemInstruction"] = new JsonObject
            {
                ["parts"] = new JsonArray { new JsonObject { ["text"] = request.SystemPrompt } },
            };
        }
        return body;
    }

    public static IEnumerable<StreamChunk> ParseChunk(string data)
    {
        if (TryParseJson(data) is not { } doc) yield break;

        using (doc)
        {
            var root = doc.RootElement;
            var error = GetObject(root, "error");
            if (error.ValueKind == JsonValueKind.Object)
                throw new LlmException(Loc.T("Error.StreamError", "Gemini", GetString(error, "message") ?? error.ToString()));

            var feedback = GetObject(root, "promptFeedback");
            if (GetString(feedback, "blockReason") is { } blockReason)
                throw new LlmException(Loc.T("Error.GeminiBlocked", blockReason));

            if (root.TryGetProperty("candidates", out var candidates) && candidates.ValueKind == JsonValueKind.Array)
            {
                foreach (var candidate in candidates.EnumerateArray())
                {
                    var content = GetObject(candidate, "content");
                    if (content.ValueKind == JsonValueKind.Object &&
                        content.TryGetProperty("parts", out var parts) && parts.ValueKind == JsonValueKind.Array)
                    {
                        foreach (var part in parts.EnumerateArray())
                        {
                            var text = GetString(part, "text");
                            if (string.IsNullOrEmpty(text)) continue;
                            var isThought = part.TryGetProperty("thought", out var t) && t.ValueKind == JsonValueKind.True;
                            yield return isThought ? StreamChunk.FromReasoning(text) : StreamChunk.FromText(text);
                        }
                    }

                    if (GetString(candidate, "finishReason") is { } finish)
                        yield return new StreamChunk { FinishReason = finish };
                    break; // yalnızca ilk aday
                }
            }

            var usage = GetObject(root, "usageMetadata");
            if (usage.ValueKind == JsonValueKind.Object)
            {
                int? output = GetInt(usage, "candidatesTokenCount");
                var thoughts = GetInt(usage, "thoughtsTokenCount");
                if (thoughts is not null) output = (output ?? 0) + thoughts; // düşünme token'ları da çıktı olarak ücretlendirilir
                yield return new StreamChunk { Usage = new TokenUsage(GetInt(usage, "promptTokenCount"), output) };
            }
        }
    }

    public override async Task<IReadOnlyList<string>> ListModelsAsync(CancellationToken cancellationToken = default)
    {
        EnsureApiKey();
        using var req = new HttpRequestMessage(HttpMethod.Get, $"{BaseUrl}/models?pageSize=1000");
        req.Headers.TryAddWithoutValidation("x-goog-api-key", ApiKey);
        using var response = await SendAsync(req, cancellationToken).ConfigureAwait(false);
        var json = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        using var doc = JsonDocument.Parse(json);

        var list = new List<string>();
        if (doc.RootElement.TryGetProperty("models", out var models) && models.ValueKind == JsonValueKind.Array)
        {
            foreach (var m in models.EnumerateArray())
            {
                var supportsGenerate = m.TryGetProperty("supportedGenerationMethods", out var methods) &&
                                       methods.ValueKind == JsonValueKind.Array &&
                                       methods.EnumerateArray().Any(x => x.GetString() == "generateContent");
                if (supportsGenerate && GetString(m, "name") is { } name)
                    list.Add(NormalizeModel(name));
            }
        }
        list.Sort(StringComparer.OrdinalIgnoreCase);
        return list;
    }
}
