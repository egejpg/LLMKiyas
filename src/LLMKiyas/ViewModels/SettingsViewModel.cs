using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LLMKiyas.Core.Local;
using LLMKiyas.Core.Localization;
using LLMKiyas.Core.Providers;
using LLMKiyas.Core.Storage;
using LLMKiyas.Services;

namespace LLMKiyas.ViewModels;

/// <summary>Ayarlar penceresindeki bir sağlayıcı satırı (anahtar + adres).</summary>
public sealed partial class ProviderSettingsRow : ObservableObject
{
    public ProviderSettingsRow(ProviderInfo info, string apiKey, string baseUrl)
    {
        Info = info;
        ApiKey = apiKey;
        BaseUrl = baseUrl;
    }

    public ProviderInfo Info { get; }
    public string Name => Info.DisplayName;
    public string Description => Info.Description;
    public bool RequiresApiKey => Info.RequiresApiKey;
    public string LinkText => Loc.T(Info.IsLocal ? "Settings.Download" : "Settings.GetKey");
    public bool IsOllama => Info.Id == ProviderCatalog.Ollama.Id;

    [ObservableProperty] public partial string ApiKey { get; set; }
    [ObservableProperty] public partial string BaseUrl { get; set; }
    [ObservableProperty] public partial bool ShowKey { get; set; }
    [ObservableProperty] public partial string? TestResult { get; set; }
    [ObservableProperty] public partial bool TestSucceeded { get; set; }
    [ObservableProperty] public partial bool IsTesting { get; set; }

    partial void OnApiKeyChanged(string value) => TestResult = null;
    partial void OnBaseUrlChanged(string value) => TestResult = null;

    [RelayCommand]
    private void OpenLink()
    {
        if (Info.ApiKeyUrl is { } url) Dialogs.OpenUrl(url);
    }

    [RelayCommand]
    private void ResetBaseUrl() => BaseUrl = Info.DefaultBaseUrl;

    /// <summary>Ollama satırı: sorulan modeli hazır hâle getirir (gerekirse Ollama'yı kurar/başlatır, modeli indirir).</summary>
    [RelayCommand]
    private async Task SetupOllamaAsync()
    {
        var model = Dialogs.AskText(Loc.T("Ollama.AskModel"), ProviderCatalog.Ollama.SuggestedModels[0])?.Trim();
        if (string.IsNullOrEmpty(model)) return;

        var setup = new OllamaSetup(ProviderFactory.SharedHttpClient, BaseUrl.Trim());
        IsTesting = true;
        TestSucceeded = true;
        TestResult = Loc.T("Settings.Testing");
        try
        {
            var status = await setup.GetStatusAsync(model);
            if (status == OllamaStatus.RemoteUnreachable)
            {
                TestSucceeded = false;
                TestResult = "✗ " + Loc.T("Ollama.Status.Remote");
                return;
            }
            var action = OllamaSetupFlow.ActionFor(status);
            if (action != LocalAction.None && !OllamaSetupFlow.Confirm(action, model))
            {
                TestResult = null;
                return;
            }
            var progress = new Progress<OllamaProgress>(p =>
                TestResult = p.Fraction is { } f ? $"{p.Message} · %{f * 100:0}" : p.Message);
            if (await OllamaSetupFlow.RunAsync(setup, action, model, progress, CancellationToken.None))
                TestResult = "✓ " + Loc.T("Ollama.Done.Ready", model);
        }
        catch (Exception ex)
        {
            TestSucceeded = false;
            TestResult = "✗ " + ex.Message;
        }
        finally
        {
            IsTesting = false;
        }
    }

    /// <summary>Model listesini çekerek anahtarın/adresin çalıştığını doğrular.</summary>
    [RelayCommand]
    private async Task TestAsync()
    {
        if (!Uri.TryCreate(BaseUrl.Trim(), UriKind.Absolute, out var uri) || (uri.Scheme != "http" && uri.Scheme != "https"))
        {
            TestSucceeded = false;
            TestResult = Loc.T("Settings.InvalidUrlShort");
            return;
        }

        IsTesting = true;
        TestResult = Loc.T("Settings.Testing");
        try
        {
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(20));
            var provider = ProviderFactory.Create(Info, BaseUrl, ApiKey);
            var models = await provider.ListModelsAsync(cts.Token);
            TestSucceeded = true;
            TestResult = models.Count > 0 ? Loc.T("Settings.TestOk", models.Count) : Loc.T("Settings.TestOkNoModels");
        }
        catch (OperationCanceledException)
        {
            TestSucceeded = false;
            TestResult = Loc.T("Settings.TestTimeout");
        }
        catch (Exception ex)
        {
            TestSucceeded = false;
            TestResult = "✗ " + ex.Message;
        }
        finally
        {
            IsTesting = false;
        }
    }
}

/// <summary>Fiyat tablosundaki bir satır.</summary>
public sealed partial class PriceRow : ObservableObject
{
    [ObservableProperty] public partial ProviderInfo? Provider { get; set; }
    [ObservableProperty] public partial string Model { get; set; } = "";
    [ObservableProperty] public partial decimal InputPerMillion { get; set; }
    [ObservableProperty] public partial decimal OutputPerMillion { get; set; }
}

public sealed partial class SettingsViewModel : ObservableObject
{
    private readonly AppServices _services;

    public SettingsViewModel(AppServices services)
    {
        _services = services;
        var s = services.Settings;

        foreach (var info in ProviderCatalog.All)
            Providers.Add(new ProviderSettingsRow(info, services.GetApiKey(info.Id) ?? "", s.GetBaseUrl(info)));

        foreach (var p in s.Prices)
        {
            Prices.Add(new PriceRow
            {
                Provider = ProviderCatalog.Find(p.ProviderId),
                Model = p.Model,
                InputPerMillion = p.InputPerMillion,
                OutputPerMillion = p.OutputPerMillion,
            });
        }

        IsDarkTheme = s.Theme == AppTheme.Dark;
        Language = Loc.Language;
        LayoutMode = s.LayoutMode;
        ResponseFontSize = s.ResponseFontSize;
        AutoSaveHistory = s.AutoSaveHistory;
        RenderMarkdown = s.RenderMarkdown;
        TimeoutSeconds = s.TimeoutSeconds;
    }

    public ObservableCollection<ProviderSettingsRow> Providers { get; } = [];
    public IEnumerable<ProviderSettingsRow> KeyProviders => Providers.Where(p => p.RequiresApiKey);
    public ObservableCollection<PriceRow> Prices { get; } = [];
    public IReadOnlyList<ProviderInfo> AllProviders => ProviderCatalog.All.Where(p => !p.IsLocal).ToList();
    public string DataDirectory => AppPaths.DataDirectory;

    public IReadOnlyList<KeyValuePair<PanelLayoutMode, string>> LayoutModes { get; } =
    [
        new(PanelLayoutMode.Auto, Loc.T("Settings.LayoutAuto")),
        new(PanelLayoutMode.Horizontal, Loc.T("Settings.LayoutHorizontal")),
        new(PanelLayoutMode.Vertical, Loc.T("Settings.LayoutVertical")),
    ];

    /// <summary>Dil seçenekleri, her biri kendi dilindeki adıyla (Türkçe / English).</summary>
    public IReadOnlyList<KeyValuePair<AppLanguage, string>> Languages { get; } =
        Enum.GetValues<AppLanguage>().Select(l => new KeyValuePair<AppLanguage, string>(l, Loc.Get(l, "Language.Name"))).ToList();

    [ObservableProperty] public partial AppLanguage Language { get; set; }
    [ObservableProperty] public partial bool IsDarkTheme { get; set; }
    [ObservableProperty] public partial PanelLayoutMode LayoutMode { get; set; }
    [ObservableProperty] public partial double ResponseFontSize { get; set; }
    [ObservableProperty] public partial bool AutoSaveHistory { get; set; }
    [ObservableProperty] public partial bool RenderMarkdown { get; set; }
    [ObservableProperty] public partial int TimeoutSeconds { get; set; }
    [ObservableProperty] public partial PriceRow? SelectedPrice { get; set; }

    [RelayCommand]
    private void AddPrice()
    {
        var row = new PriceRow { Provider = ProviderCatalog.Groq };
        Prices.Add(row);
        SelectedPrice = row;
    }

    [RelayCommand]
    private void RemovePrice()
    {
        if (SelectedPrice is not null) Prices.Remove(SelectedPrice);
    }

    [RelayCommand]
    private void OpenDataFolder() => Dialogs.OpenUrl(AppPaths.DataDirectory);

    /// <summary>Doğrulama yapar ve ayarları kaydeder. Başarılıysa true.</summary>
    public bool Save()
    {
        foreach (var row in Providers)
        {
            var url = row.BaseUrl.Trim();
            if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || (uri.Scheme != "http" && uri.Scheme != "https"))
            {
                Dialogs.Error(Loc.T("Settings.InvalidUrl", row.Name, url));
                return false;
            }
        }

        foreach (var price in Prices)
        {
            if (price.Provider is null || string.IsNullOrWhiteSpace(price.Model))
            {
                Dialogs.Error(Loc.T("Settings.PriceRowEmpty"));
                return false;
            }
            if (price.InputPerMillion < 0 || price.OutputPerMillion < 0)
            {
                Dialogs.Error(Loc.T("Settings.PriceNegative"));
                return false;
            }
        }

        var s = _services.Settings;
        s.Language = Language;
        s.Theme = IsDarkTheme ? AppTheme.Dark : AppTheme.Light;
        s.LayoutMode = LayoutMode;
        s.ResponseFontSize = Math.Clamp(ResponseFontSize, 10, 28);
        s.AutoSaveHistory = AutoSaveHistory;
        s.RenderMarkdown = RenderMarkdown;
        s.TimeoutSeconds = Math.Clamp(TimeoutSeconds, 10, 1800);

        s.BaseUrls.Clear();
        foreach (var row in Providers)
        {
            var url = row.BaseUrl.Trim().TrimEnd('/');
            if (!string.Equals(url, row.Info.DefaultBaseUrl, StringComparison.OrdinalIgnoreCase))
                s.BaseUrls[row.Info.Id] = url;
        }

        s.Prices = Prices.Select(p => new PriceEntry
        {
            ProviderId = p.Provider!.Id,
            Model = p.Model.Trim(),
            InputPerMillion = p.InputPerMillion,
            OutputPerMillion = p.OutputPerMillion,
        }).ToList();

        try
        {
            _services.SetApiKeys(Providers.Where(p => p.RequiresApiKey)
                .ToDictionary(p => p.Info.Id, p => p.ApiKey.Trim()));
        }
        catch (Exception ex)
        {
            Logger.Log("Anahtarlar kaydedilemedi", ex);
            Dialogs.Error(Loc.T("Settings.KeysSaveFailed", ex.Message));
            return false;
        }

        _services.SaveSettings();
        ThemeService.Apply(s.Theme);
        Loc.Language = Language; // değiştiyse ana ekran anında yeni dile geçer
        return true;
    }
}
