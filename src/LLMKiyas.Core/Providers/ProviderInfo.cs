using LLMKiyas.Core.Localization;

namespace LLMKiyas.Core.Providers;

/// <summary>Sağlayıcının konuştuğu API ailesi.</summary>
public enum ProviderKind
{
    /// <summary>OpenAI Chat Completions uyumlu API (OpenAI, Groq, OpenRouter, DeepSeek, LM Studio...).</summary>
    OpenAiCompatible,
    /// <summary>Google Gemini (generativelanguage.googleapis.com).</summary>
    Gemini,
    /// <summary>Anthropic Messages API (Claude).</summary>
    Anthropic,
    /// <summary>Ollama yerel sunucusu (/api/chat).</summary>
    Ollama,
}

/// <summary>Bir LLM sağlayıcısının sabit tanımı.</summary>
public sealed record ProviderInfo
{
    public required string Id { get; init; }
    /// <summary>Sağlayıcının adı (ör. "Ollama").</summary>
    public required string Name { get; init; }

    /// <summary>Arayüzde gösterilen ad; yerel sağlayıcılarda etkin dilde "(yerel)/(local)" eki alır.</summary>
    public string DisplayName => IsLocal ? Loc.T("Provider.LocalName", Name) : Name;

    public required ProviderKind Kind { get; init; }
    public required string DefaultBaseUrl { get; init; }
    public bool RequiresApiKey { get; init; } = true;
    /// <summary>Bilgisayarda çalışan (ücretsiz, internetsiz) bir sunucu mu?</summary>
    public bool IsLocal { get; init; }
    public string[] SuggestedModels { get; init; } = [];
    /// <summary>API anahtarının alındığı sayfa (yerel sağlayıcılar için indirme sayfası).</summary>
    public string? ApiKeyUrl { get; init; }
    /// <summary>Etkin dildeki kısa açıklama (çeviri tablosundaki "Provider.&lt;id&gt;" anahtarı).</summary>
    public string Description => Loc.T("Provider." + Id);
    /// <summary>OpenAI uyumlu API'lerde maksimum token alanının adı.</summary>
    public string MaxTokensField { get; init; } = "max_tokens";
    /// <summary>OpenAI uyumlu API'lerde akış sonunda kullanım (token) bilgisi istensin mi?</summary>
    public bool RequestStreamUsage { get; init; } = true;

    public override string ToString() => DisplayName;
}

/// <summary>Uygulamanın tanıdığı tüm sağlayıcılar.</summary>
public static class ProviderCatalog
{
    public static readonly ProviderInfo Gemini = new()
    {
        Id = "gemini",
        Name = "Google Gemini",
        Kind = ProviderKind.Gemini,
        DefaultBaseUrl = "https://generativelanguage.googleapis.com/v1beta",
        SuggestedModels = ["gemini-flash-latest", "gemini-flash-lite-latest", "gemini-pro-latest"],
        ApiKeyUrl = "https://aistudio.google.com/apikey",
    };

    public static readonly ProviderInfo Groq = new()
    {
        Id = "groq",
        Name = "Groq",
        Kind = ProviderKind.OpenAiCompatible,
        DefaultBaseUrl = "https://api.groq.com/openai/v1",
        SuggestedModels = ["openai/gpt-oss-20b", "openai/gpt-oss-120b"],
        ApiKeyUrl = "https://console.groq.com/keys",
        MaxTokensField = "max_completion_tokens",
    };

    public static readonly ProviderInfo Ollama = new()
    {
        Id = "ollama",
        Name = "Ollama",
        Kind = ProviderKind.Ollama,
        DefaultBaseUrl = "http://localhost:11434",
        RequiresApiKey = false,
        IsLocal = true,
        SuggestedModels = ["llama3.2", "qwen3", "gemma3", "mistral"],
        ApiKeyUrl = "https://ollama.com/download",
    };

    public static readonly ProviderInfo OpenRouter = new()
    {
        Id = "openrouter",
        Name = "OpenRouter",
        Kind = ProviderKind.OpenAiCompatible,
        DefaultBaseUrl = "https://openrouter.ai/api/v1",
        SuggestedModels = ["openrouter/auto"],
        ApiKeyUrl = "https://openrouter.ai/keys",
    };

    public static readonly ProviderInfo OpenAI = new()
    {
        Id = "openai",
        Name = "OpenAI",
        Kind = ProviderKind.OpenAiCompatible,
        DefaultBaseUrl = "https://api.openai.com/v1",
        SuggestedModels = ["gpt-5-mini", "gpt-5"],
        ApiKeyUrl = "https://platform.openai.com/api-keys",
        MaxTokensField = "max_completion_tokens",
    };

    public static readonly ProviderInfo DeepSeek = new()
    {
        Id = "deepseek",
        Name = "DeepSeek",
        Kind = ProviderKind.OpenAiCompatible,
        DefaultBaseUrl = "https://api.deepseek.com/v1",
        SuggestedModels = ["deepseek-chat", "deepseek-reasoner"],
        ApiKeyUrl = "https://platform.deepseek.com/api_keys",
    };

    public static readonly ProviderInfo Anthropic = new()
    {
        Id = "anthropic",
        Name = "Anthropic Claude",
        Kind = ProviderKind.Anthropic,
        DefaultBaseUrl = "https://api.anthropic.com/v1",
        SuggestedModels = ["claude-haiku-5-5", "claude-sonnet-5-5", "claude-opus-5-5"],
        ApiKeyUrl = "https://console.anthropic.com/settings/keys",
    };

    public static readonly ProviderInfo LmStudio = new()
    {
        Id = "lmstudio",
        Name = "LM Studio",
        Kind = ProviderKind.OpenAiCompatible,
        DefaultBaseUrl = "http://localhost:1234/v1",
        RequiresApiKey = false,
        IsLocal = true,
        ApiKeyUrl = "https://lmstudio.ai",
        RequestStreamUsage = false,
    };

    public static IReadOnlyList<ProviderInfo> All { get; } =
        [Gemini, Groq, Ollama, OpenRouter, OpenAI, DeepSeek, Anthropic, LmStudio];

    public static ProviderInfo? Find(string? id) =>
        All.FirstOrDefault(p => string.Equals(p.Id, id, StringComparison.OrdinalIgnoreCase));
}
