namespace LLMKiyas.Core.Comparison;

/// <summary>Bir modelin yanıtına ait performans ölçümleri.</summary>
public sealed record ResponseMetrics
{
    /// <summary>İlk görünür yanıt token'ının gelme süresi (ms).</summary>
    public long? TimeToFirstTokenMs { get; init; }
    /// <summary>İstek gönderiminden akışın bitişine kadar geçen süre (ms).</summary>
    public long TotalMs { get; init; }
    public int? InputTokens { get; init; }
    public int? OutputTokens { get; init; }
    /// <summary>Sağlayıcı token sayısı bildirmediyse metin uzunluğundan tahmin edildi.</summary>
    public bool TokensEstimated { get; init; }
    /// <summary>Üretim hızı (çıktı token / saniye).</summary>
    public double? TokensPerSecond { get; init; }
    /// <summary>Tahmini maliyet (USD); fiyat bilinmiyorsa null.</summary>
    public decimal? CostUsd { get; init; }

    /// <summary>Yaklaşık token sayısı: ortalama 4 karakter ≈ 1 token.</summary>
    public static int EstimateTokens(string? text) =>
        string.IsNullOrEmpty(text) ? 0 : Math.Max(1, (int)Math.Ceiling(text.Length / 4.0));

    /// <summary>Ham ölçümlerden metrikleri hesaplar.</summary>
    public static ResponseMetrics Calculate(
        long? ttftMs, long totalMs, int? inputTokens, int? outputTokens,
        string prompt, string? systemPrompt, string output, ModelPrice? price)
    {
        var estimated = false;
        if (outputTokens is null && output.Length > 0)
        {
            outputTokens = EstimateTokens(output);
            estimated = true;
        }
        // Hiç yanıt gelmediyse (ör. hata) token ve maliyet tahmini yapılmaz.
        if (inputTokens is null && output.Length > 0)
        {
            inputTokens = EstimateTokens(prompt) + EstimateTokens(systemPrompt);
            estimated = true;
        }

        double? tps = null;
        if (outputTokens is > 0)
        {
            // Üretim hızı: ilk token geldikten sonraki süre baz alınır (bekleme süresi hariç).
            var genMs = ttftMs is { } t && totalMs - t > 50 ? totalMs - t : totalMs;
            if (genMs > 0) tps = outputTokens.Value / (genMs / 1000.0);
        }

        return new ResponseMetrics
        {
            TimeToFirstTokenMs = ttftMs,
            TotalMs = totalMs,
            InputTokens = inputTokens,
            OutputTokens = outputTokens,
            TokensEstimated = estimated,
            TokensPerSecond = tps,
            CostUsd = inputTokens is null && outputTokens is null ? null : price?.Calculate(inputTokens ?? 0, outputTokens ?? 0),
        };
    }
}

/// <summary>Bir modelin 1 milyon token başına USD fiyatı.</summary>
public sealed record ModelPrice(decimal InputPerMillion, decimal OutputPerMillion)
{
    public static readonly ModelPrice Free = new(0, 0);

    public decimal Calculate(int inputTokens, int outputTokens) =>
        inputTokens * InputPerMillion / 1_000_000m + outputTokens * OutputPerMillion / 1_000_000m;
}
