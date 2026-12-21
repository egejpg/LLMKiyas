using LLMKiyas.Core.Localization;
using LLMKiyas.Core.Comparison;
using LLMKiyas.Core.Providers;

namespace LLMKiyas.Core.Storage;

public enum AppTheme
{
    Dark,
    Light,
}

public enum PanelLayoutMode
{
    /// <summary>Pencere genişse yan yana, darsa alt alta.</summary>
    Auto,
    Horizontal,
    Vertical,
}

/// <summary>Bir paneldeki sağlayıcı/model seçimi.</summary>
public sealed class PanelConfig
{
    public string ProviderId { get; set; } = ProviderCatalog.Gemini.Id;
    public string Model { get; set; } = "";
    public bool Enabled { get; set; } = true;
}

/// <summary>Bir model için kullanıcının girdiği fiyat.</summary>
public sealed class PriceEntry
{
    public string ProviderId { get; set; } = "";
    public string Model { get; set; } = "";
    public decimal InputPerMillion { get; set; }
    public decimal OutputPerMillion { get; set; }
}

/// <summary>settings.json içinde saklanan ayarlar. API anahtarları burada DEĞİL, şifreli ayrı dosyada tutulur.</summary>
public sealed class AppSettings
{
    /// <summary>Arayüz dili. İlk açılışta (null) Windows'un diline göre belirlenir.</summary>
    public AppLanguage? Language { get; set; }

    public AppTheme Theme { get; set; } = AppTheme.Dark;
    public PanelLayoutMode LayoutMode { get; set; } = PanelLayoutMode.Auto;
    public double ResponseFontSize { get; set; } = 14;

    public double Temperature { get; set; } = 0.7;
    public int MaxTokens { get; set; } = 4096;
    public int TimeoutSeconds { get; set; } = 120;
    public string SystemPrompt { get; set; } = "";
    public bool AutoSaveHistory { get; set; } = true;

    /// <summary>Yanıtlardaki Markdown (kalın, başlık, liste, kod, tablo) biçimlendirilerek gösterilsin mi?</summary>
    public bool RenderMarkdown { get; set; } = true;

    public List<PanelConfig> Panels { get; set; } = DefaultPanels();

    /// <summary>Sağlayıcı kimliği → kullanıcı tanımlı sunucu adresi.</summary>
    public Dictionary<string, string> BaseUrls { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    public List<PriceEntry> Prices { get; set; } = [];

    public double WindowWidth { get; set; } = 1400;
    public double WindowHeight { get; set; } = 860;
    public bool WindowMaximized { get; set; }

    public static List<PanelConfig> DefaultPanels() =>
    [
        new() { ProviderId = ProviderCatalog.Gemini.Id, Model = ProviderCatalog.Gemini.SuggestedModels[0] },
        new() { ProviderId = ProviderCatalog.Groq.Id, Model = ProviderCatalog.Groq.SuggestedModels[0] },
        // Üçüncü panel varsayılan olarak Groq'un büyük modeli: yeni kullanıcı hiçbir şey kurmadan iki ücretsiz anahtarla
        // üç modeli karşılaştırabilir (Groq'ta küçük ve büyük model). Ollama isteyen için panelde tek tık kurulum var.
        new() { ProviderId = ProviderCatalog.Groq.Id, Model = ProviderCatalog.Groq.SuggestedModels[1] },
    ];

    /// <summary>Okunan değerleri geçerli aralıklara çeker; eksik panelleri tamamlar.</summary>
    public AppSettings Normalize()
    {
        Temperature = double.IsFinite(Temperature) ? Math.Clamp(Temperature, 0, 2) : 0.7;
        MaxTokens = Math.Clamp(MaxTokens, 16, 200_000);
        TimeoutSeconds = Math.Clamp(TimeoutSeconds, 10, 1800);
        ResponseFontSize = double.IsFinite(ResponseFontSize) ? Math.Clamp(ResponseFontSize, 10, 28) : 14;
        SystemPrompt ??= "";
        BaseUrls = new Dictionary<string, string>(BaseUrls ?? [], StringComparer.OrdinalIgnoreCase);
        Prices ??= [];

        Panels ??= [];
        var defaults = DefaultPanels();
        for (var i = 0; i < 3; i++)
        {
            if (i >= Panels.Count) Panels.Add(defaults[i]);
            else if (Panels[i] is null || ProviderCatalog.Find(Panels[i].ProviderId) is null) Panels[i] = defaults[i];
        }
        if (Panels.Count > 3) Panels = Panels.Take(3).ToList();

        if (!double.IsFinite(WindowWidth) || WindowWidth < 600) WindowWidth = 1400;
        if (!double.IsFinite(WindowHeight) || WindowHeight < 400) WindowHeight = 860;
        return this;
    }

    public string GetBaseUrl(ProviderInfo info) =>
        BaseUrls.TryGetValue(info.Id, out var url) && !string.IsNullOrWhiteSpace(url) ? url : info.DefaultBaseUrl;

    /// <summary>Fiyat tablosundan modelin fiyatını bulur. Yerel sağlayıcılar ücretsizdir.</summary>
    public ModelPrice? GetPrice(ProviderInfo info, string model)
    {
        if (info.IsLocal) return ModelPrice.Free;
        var entry = Prices.FirstOrDefault(p =>
            string.Equals(p.ProviderId, info.Id, StringComparison.OrdinalIgnoreCase) &&
            string.Equals(p.Model?.Trim(), model.Trim(), StringComparison.OrdinalIgnoreCase));
        return entry is null ? null : new ModelPrice(entry.InputPerMillion, entry.OutputPerMillion);
    }
}

/// <summary>Uygulama verilerinin klasörleri.</summary>
public static class AppPaths
{
    /// <summary>
    /// Veri klasörü: LLMKIYAS_DATA_DIR ortam değişkeni varsa o, yoksa %APPDATA%\LLMKiyas.
    /// </summary>
    public static string DataDirectory { get; } = ResolveDataDirectory();

    public static string SettingsFile => Path.Combine(DataDirectory, "settings.json");
    public static string SecretsFile => Path.Combine(DataDirectory, "secrets.dat");
    public static string HistoryDatabase => Path.Combine(DataDirectory, "history.db");
    public static string TemplatesFile => Path.Combine(DataDirectory, "templates.json");
    public static string ErrorLog => Path.Combine(DataDirectory, "errors.log");

    private static string ResolveDataDirectory()
    {
        var overrideDir = Environment.GetEnvironmentVariable("LLMKIYAS_DATA_DIR");
        var dir = !string.IsNullOrWhiteSpace(overrideDir)
            ? overrideDir
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "LLMKiyas");
        Directory.CreateDirectory(dir);
        return dir;
    }
}
