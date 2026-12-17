namespace LLMKiyas.Core.Providers;

/// <summary>Sağlayıcı tanımından çalışan bir istemci üretir.</summary>
public static class ProviderFactory
{
    private static readonly Lazy<HttpClient> SharedClient = new(() =>
    {
        var handler = new SocketsHttpHandler
        {
            PooledConnectionLifetime = TimeSpan.FromMinutes(5),
            ConnectTimeout = TimeSpan.FromSeconds(15),
        };
        // Zaman aşımını her istek için ayrı ayrı (CancellationToken ile) yönetiyoruz.
        var client = new HttpClient(handler) { Timeout = Timeout.InfiniteTimeSpan };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("LLMKiyas/1.0");
        return client;
    });

    /// <summary>Uygulama boyunca paylaşılan HttpClient (soket tükenmesini önler).</summary>
    public static HttpClient SharedHttpClient => SharedClient.Value;

    public static ILlmProvider Create(ProviderInfo info, string? baseUrl, string? apiKey, HttpClient? http = null)
    {
        http ??= SharedHttpClient;
        return info.Kind switch
        {
            ProviderKind.OpenAiCompatible => new OpenAiCompatibleProvider(info, http, baseUrl, apiKey),
            ProviderKind.Gemini => new GeminiProvider(info, http, baseUrl, apiKey),
            ProviderKind.Anthropic => new AnthropicProvider(info, http, baseUrl, apiKey),
            ProviderKind.Ollama => new OllamaProvider(info, http, baseUrl, apiKey),
            _ => throw new ArgumentOutOfRangeException(nameof(info), info.Kind, "Bilinmeyen sağlayıcı türü"),
        };
    }
}
