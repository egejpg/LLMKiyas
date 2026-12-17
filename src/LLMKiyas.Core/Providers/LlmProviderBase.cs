using System.Net;
using System.Net.Http.Headers;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace LLMKiyas.Core.Providers;

/// <summary>Tüm sağlayıcıların ortak arayüzü.</summary>
public interface ILlmProvider
{
    ProviderInfo Info { get; }

    /// <summary>İsteği gönderir ve yanıtı parça parça döndürür.</summary>
    IAsyncEnumerable<StreamChunk> StreamAsync(ChatRequest request, CancellationToken cancellationToken = default);

    /// <summary>Sağlayıcıda kullanılabilen modelleri listeler (anahtar testi için de kullanılır).</summary>
    Task<IReadOnlyList<string>> ListModelsAsync(CancellationToken cancellationToken = default);
}

/// <summary>HTTP, SSE okuma ve hata çevirisi gibi ortak işleri yapan temel sınıf.</summary>
public abstract class LlmProviderBase : ILlmProvider
{
    protected LlmProviderBase(ProviderInfo info, HttpClient http, string? baseUrl, string? apiKey)
    {
        Info = info;
        Http = http;
        BaseUrl = (string.IsNullOrWhiteSpace(baseUrl) ? info.DefaultBaseUrl : baseUrl.Trim()).TrimEnd('/');
        ApiKey = string.IsNullOrWhiteSpace(apiKey) ? null : apiKey.Trim();
    }

    public ProviderInfo Info { get; }
    protected HttpClient Http { get; }
    protected string BaseUrl { get; }
    protected string? ApiKey { get; }

    public abstract IAsyncEnumerable<StreamChunk> StreamAsync(ChatRequest request, CancellationToken cancellationToken = default);
    public abstract Task<IReadOnlyList<string>> ListModelsAsync(CancellationToken cancellationToken = default);

    /// <summary>API anahtarı gerekiyorsa ve girilmemişse anlaşılır bir hata fırlatır.</summary>
    protected void EnsureApiKey()
    {
        if (Info.RequiresApiKey && ApiKey is null)
            throw new LlmException($"{Info.DisplayName} için API anahtarı girilmemiş. Ayarlar > API Anahtarları bölümünden ekleyin.");
    }

    protected static StringContent JsonContent(JsonNode body) =>
        new(body.ToJsonString(), Encoding.UTF8, "application/json");

    /// <summary>
    /// İsteği gönderir; yanıt başlıkları gelince döner (gövde akış olarak okunur).
    /// Başarısız durum kodlarında ve bağlantı hatalarında <see cref="LlmException"/> fırlatır.
    /// </summary>
    protected async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        HttpResponseMessage response;
        try
        {
            response = await Http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
        }
        catch (HttpRequestException ex)
        {
            var hint = Info.IsLocal
                ? $" {Info.DisplayName} çalışıyor mu? Adres: {BaseUrl}"
                : " İnternet bağlantınızı kontrol edin.";
            throw new LlmException($"Sunucuya bağlanılamadı.{hint} ({ex.Message})", null, ex);
        }

        if (response.IsSuccessStatusCode)
            return response;

        string body;
        try { body = await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false); }
        catch { body = ""; }
        var status = (int)response.StatusCode;
        response.Dispose();
        throw new LlmException(DescribeError(response.StatusCode, body), status);
    }

    /// <summary>HTTP hata kodunu ve gövdesini Türkçe, anlaşılır bir mesaja çevirir.</summary>
    protected virtual string DescribeError(HttpStatusCode status, string body)
    {
        var apiMessage = ExtractErrorMessage(body);
        var hint = (int)status switch
        {
            400 => "İstek geçersiz",
            401 => "API anahtarı geçersiz",
            403 => "Erişim reddedildi (anahtar yetkisi/bölge kısıtı)",
            404 => "Bulunamadı (model adı veya adres hatalı olabilir)",
            408 => "Sunucu zaman aşımı",
            413 => "İstek çok büyük",
            429 => "Hız veya kota sınırı aşıldı, biraz bekleyip tekrar deneyin",
            >= 500 => "Sağlayıcı sunucusunda hata",
            _ => "İstek başarısız",
        };
        return string.IsNullOrWhiteSpace(apiMessage)
            ? $"{hint} (HTTP {(int)status})."
            : $"{hint} (HTTP {(int)status}): {apiMessage}";
    }

    /// <summary>Farklı API'lerin hata JSON'larından mesajı çıkarır.</summary>
    public static string? ExtractErrorMessage(string? body)
    {
        if (string.IsNullOrWhiteSpace(body)) return null;
        try
        {
            var node = JsonNode.Parse(body);
            if (node is JsonArray arr && arr.Count > 0) node = arr[0]; // Gemini bazen dizi döndürür
            var error = node?["error"];
            if (error is JsonValue v && v.TryGetValue<string>(out var s)) return s; // Ollama
            if (error?["message"] is JsonValue m && m.TryGetValue<string>(out var msg)) return msg;
            if (node?["message"] is JsonValue m2 && m2.TryGetValue<string>(out var msg2)) return msg2;
        }
        catch (JsonException) { }
        var trimmed = body.Trim();
        return trimmed.Length > 300 ? trimmed[..300] + "…" : trimmed;
    }

    /// <summary>Server-Sent Events akışındaki "data:" satırlarını döndürür.</summary>
    public static async IAsyncEnumerable<string> ReadSseDataAsync(Stream stream, [EnumeratorCancellation] CancellationToken ct)
    {
        using var reader = new StreamReader(stream, Encoding.UTF8);
        var data = new StringBuilder();
        while (true)
        {
            ct.ThrowIfCancellationRequested();
            var line = await reader.ReadLineAsync(ct).ConfigureAwait(false);
            if (line is null) break;

            if (line.Length == 0)
            {
                if (data.Length > 0)
                {
                    yield return data.ToString();
                    data.Clear();
                }
                continue;
            }

            if (line.StartsWith("data:", StringComparison.Ordinal))
            {
                var payload = line.AsSpan(5);
                if (payload.Length > 0 && payload[0] == ' ') payload = payload[1..];
                if (data.Length > 0) data.Append('\n');
                data.Append(payload);
            }
            // "event:", "id:", ":" (yorum) satırları yok sayılır; tür bilgisi JSON içinde de var.
        }
        if (data.Length > 0) yield return data.ToString();
    }

    /// <summary>Satır satır JSON (NDJSON) akışını okur.</summary>
    public static async IAsyncEnumerable<string> ReadLinesAsync(Stream stream, [EnumeratorCancellation] CancellationToken ct)
    {
        using var reader = new StreamReader(stream, Encoding.UTF8);
        while (true)
        {
            ct.ThrowIfCancellationRequested();
            var line = await reader.ReadLineAsync(ct).ConfigureAwait(false);
            if (line is null) break;
            if (!string.IsNullOrWhiteSpace(line)) yield return line;
        }
    }

    /// <summary>Bir istek, hata mesajı "temperature" parametresinden şikayet ediyorsa o parametre olmadan tekrar dener.</summary>
    protected async Task<HttpResponseMessage> SendWithTemperatureFallbackAsync(
        Func<bool, HttpRequestMessage> buildRequest, CancellationToken ct)
    {
        try
        {
            return await SendAsync(buildRequest(true), ct).ConfigureAwait(false);
        }
        catch (LlmException ex) when (ex.StatusCode == 400 &&
                                      ex.Message.Contains("temperature", StringComparison.OrdinalIgnoreCase))
        {
            // Bazı akıl yürütme (reasoning) modelleri sıcaklık ayarını kabul etmiyor.
            return await SendAsync(buildRequest(false), ct).ConfigureAwait(false);
        }
    }

    protected static void SetBearer(HttpRequestMessage req, string? key)
    {
        if (key is not null) req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", key);
    }

    /// <summary>Bozuk JSON parçalarını sessizce atlamak için güvenli ayrıştırma.</summary>
    protected static JsonDocument? TryParseJson(string data)
    {
        try { return JsonDocument.Parse(data); }
        catch (JsonException) { return null; }
    }

    protected static string? GetString(JsonElement el, string name) =>
        el.ValueKind == JsonValueKind.Object && el.TryGetProperty(name, out var p) && p.ValueKind == JsonValueKind.String
            ? p.GetString()
            : null;

    protected static int? GetInt(JsonElement el, string name) =>
        el.ValueKind == JsonValueKind.Object && el.TryGetProperty(name, out var p) && p.ValueKind == JsonValueKind.Number &&
        p.TryGetInt32(out var i)
            ? i
            : null;

    protected static JsonElement GetObject(JsonElement el, string name) =>
        el.ValueKind == JsonValueKind.Object && el.TryGetProperty(name, out var p) ? p : default;
}
