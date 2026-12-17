using System.Globalization;
using System.Reflection;
using System.Text.Json;

namespace LLMKiyas.Core.Localization;

/// <summary>Uygulamanın desteklediği arayüz dilleri.</summary>
public enum AppLanguage
{
    Turkish,
    English,
}

/// <summary>
/// Arayüz metinlerinin çevirisi. Metinler gömülü <c>tr.json</c> ve <c>en.json</c> dosyalarındadır;
/// yeni bir dil eklemek için yeni bir JSON dosyası ve <see cref="AppLanguage"/> değeri eklemek yeterlidir.
/// </summary>
public static class Loc
{
    private static readonly Dictionary<AppLanguage, IReadOnlyDictionary<string, string>> Tables = new()
    {
        [AppLanguage.Turkish] = LoadTable("tr"),
        [AppLanguage.English] = LoadTable("en"),
    };

    private static AppLanguage _language = AppLanguage.Turkish;

    /// <summary>Etkin dil değiştiğinde (arayüzün metinleri yenileyebilmesi için) tetiklenir.</summary>
    public static event EventHandler? LanguageChanged;

    public static AppLanguage Language
    {
        get => _language;
        set
        {
            if (_language == value) return;
            _language = value;
            ApplyCulture();
            LanguageChanged?.Invoke(null, EventArgs.Empty);
        }
    }

    /// <summary>Sayı, tarih ve para biçimleri için etkin dilin kültürü (tr-TR veya en-US).</summary>
    public static CultureInfo Culture => CultureFor(_language);

    public static CultureInfo CultureFor(AppLanguage language) =>
        CultureInfo.GetCultureInfo(language == AppLanguage.English ? "en-US" : "tr-TR");

    /// <summary>Kısa dil kodu: "tr" veya "en".</summary>
    public static string Code => _language == AppLanguage.English ? "en" : "tr";

    /// <summary>Windows'un görüntüleme dili Türkçeyse Türkçe, değilse İngilizce.</summary>
    public static AppLanguage DetectSystemLanguage() =>
        CultureInfo.InstalledUICulture.TwoLetterISOLanguageName == "tr" ||
        CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "tr"
            ? AppLanguage.Turkish
            : AppLanguage.English;

    /// <summary>Anahtarın etkin dildeki karşılığı. Yoksa Türkçesi, o da yoksa anahtarın kendisi döner.</summary>
    public static string T(string key) => Get(_language, key);

    /// <summary>Biçimlendirilmiş çeviri: <c>{0}</c>, <c>{1}</c>… yer tutucuları doldurulur.</summary>
    public static string T(string key, params object?[] args) =>
        string.Format(Culture, T(key), args);

    public static string Get(AppLanguage language, string key) =>
        Tables[language].TryGetValue(key, out var value) ? value
        : Tables[AppLanguage.Turkish].TryGetValue(key, out var fallback) ? fallback
        : key;

    /// <summary>Bir dilin tüm çeviri tablosu (testler için).</summary>
    public static IReadOnlyDictionary<string, string> GetTable(AppLanguage language) => Tables[language];

    /// <summary>İş parçacıklarının varsayılan kültürünü etkin dile göre ayarlar.</summary>
    public static void ApplyCulture()
    {
        var culture = Culture;
        CultureInfo.DefaultThreadCurrentCulture = culture;
        CultureInfo.DefaultThreadCurrentUICulture = culture;
        CultureInfo.CurrentCulture = culture;
        CultureInfo.CurrentUICulture = culture;
    }

    private static IReadOnlyDictionary<string, string> LoadTable(string code)
    {
        var assembly = typeof(Loc).Assembly;
        var name = $"LLMKiyas.Core.Localization.{code}.json";
        using var stream = assembly.GetManifestResourceStream(name)
            ?? throw new InvalidOperationException($"Çeviri dosyası bulunamadı: {name}");
        return JsonSerializer.Deserialize<Dictionary<string, string>>(stream)
            ?? throw new InvalidOperationException($"Çeviri dosyası okunamadı: {name}");
    }
}
