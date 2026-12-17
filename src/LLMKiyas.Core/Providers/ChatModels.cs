namespace LLMKiyas.Core.Providers;

/// <summary>Bir modele gönderilecek istek.</summary>
public sealed record ChatRequest
{
    public required string Model { get; init; }
    public required string Prompt { get; init; }
    public string? SystemPrompt { get; init; }
    public double Temperature { get; init; } = 0.7;
    public int MaxTokens { get; init; } = 4096;
}

/// <summary>Akış sırasında gelen tek bir parça.</summary>
public readonly record struct StreamChunk
{
    /// <summary>Yanıta eklenecek görünür metin.</summary>
    public string? Text { get; init; }
    /// <summary>Modelin "düşünme" (reasoning) metni; yanıta eklenmez.</summary>
    public string? Reasoning { get; init; }
    /// <summary>Token kullanım bilgisi (genelde son parçada gelir).</summary>
    public TokenUsage? Usage { get; init; }
    /// <summary>Bitiş sebebi (stop, length, MAX_TOKENS, SAFETY...).</summary>
    public string? FinishReason { get; init; }

    public static StreamChunk FromText(string text) => new() { Text = text };
    public static StreamChunk FromReasoning(string text) => new() { Reasoning = text };
}

/// <summary>Sağlayıcının bildirdiği token sayıları.</summary>
public sealed record TokenUsage(int? InputTokens, int? OutputTokens)
{
    /// <summary>İki kullanım bilgisini birleştirir; yeni gelen boş olmayan değerler öncekinin yerine geçer.</summary>
    public TokenUsage Merge(TokenUsage? other) => other is null
        ? this
        : new TokenUsage(other.InputTokens ?? InputTokens, other.OutputTokens ?? OutputTokens);
}

/// <summary>Kullanıcıya gösterilebilir, anlaşılır hata.</summary>
public sealed class LlmException : Exception
{
    public int? StatusCode { get; }

    public LlmException(string message, int? statusCode = null, Exception? inner = null)
        : base(message, inner) => StatusCode = statusCode;
}
