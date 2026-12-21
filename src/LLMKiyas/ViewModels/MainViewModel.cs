using System.Collections.ObjectModel;
using System.IO;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LLMKiyas.Core.Comparison;
using LLMKiyas.Core.Export;
using LLMKiyas.Core.Localization;
using LLMKiyas.Core.Providers;
using LLMKiyas.Core.Storage;
using LLMKiyas.Core.Templates;
using LLMKiyas.Services;
using LLMKiyas.Views;

namespace LLMKiyas.ViewModels;

public sealed partial class MainViewModel : ObservableObject
{
    private const double CompactWidthThreshold = 1100;

    private readonly AppServices _services;
    private CancellationTokenSource? _runCts;
    private double _windowWidth = 1400;
    private bool _applyingTemplate;

    public MainViewModel(AppServices services)
    {
        _services = services;
        var s = services.Settings;

        for (var i = 0; i < 3; i++)
        {
            var panel = new PanelViewModel(i + 1, services, s.Panels[i]);
            panel.RetryRequested += async (sender, _) => await RetryPanelAsync((PanelViewModel)sender!);
            panel.PropertyChanged += (_, e) =>
            {
                if (e.PropertyName is nameof(PanelViewModel.IsEnabled) or nameof(PanelViewModel.Model))
                    SendCommand.NotifyCanExecuteChanged();
            };
            Panels.Add(panel);
        }

        Temperature = s.Temperature;
        MaxTokens = s.MaxTokens;
        TimeoutSeconds = s.TimeoutSeconds;
        SystemPrompt = s.SystemPrompt;
        ResponseFontSize = s.ResponseFontSize;
        RenderMarkdown = s.RenderMarkdown;
        IsSystemPromptExpanded = !string.IsNullOrWhiteSpace(SystemPrompt);
        IsDarkTheme = s.Theme == AppTheme.Dark;

        ReloadTemplates();
        UpdateLayout(s.WindowWidth);
        StatusText = BuildReadyStatus();
        Loc.LanguageChanged += (_, _) => OnLanguageChanged();
    }

    public ObservableCollection<PanelViewModel> Panels { get; } = [];
    public ObservableCollection<PromptTemplate> Templates { get; } = [];

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SendCommand))]
    public partial string Prompt { get; set; } = "";

    [ObservableProperty] public partial string SystemPrompt { get; set; } = "";
    [ObservableProperty] public partial bool IsSystemPromptExpanded { get; set; }
    [ObservableProperty] public partial double Temperature { get; set; }
    [ObservableProperty] public partial int MaxTokens { get; set; }
    [ObservableProperty] public partial int TimeoutSeconds { get; set; }
    [ObservableProperty] public partial double ResponseFontSize { get; set; }
    [ObservableProperty] public partial bool RenderMarkdown { get; set; }
    [ObservableProperty] public partial bool IsDarkTheme { get; set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SendCommand), nameof(StopCommand), nameof(ExportCommand))]
    public partial bool IsRunning { get; set; }

    [ObservableProperty] public partial string StatusText { get; set; } = "";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(DeleteTemplateCommand))]
    public partial PromptTemplate? SelectedTemplate { get; set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ExportCommand))]
    public partial ComparisonRecord? LastComparison { get; set; }

    /// <summary>Panellerin sütun sayısı: 3 = yan yana, 1 = alt alta.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsStackedLayout))]
    public partial int PanelColumns { get; set; } = 3;

    public bool IsStackedLayout => PanelColumns == 1;

    public string TemperatureText => Temperature.ToString("0.0", Loc.Culture);

    /// <summary>Araç çubuğundaki dil düğmesinde görünen kod.</summary>
    public string LanguageCode => Loc.Language == AppLanguage.English ? "EN" : "TR";

    partial void OnTemperatureChanged(double value)
    {
        OnPropertyChanged(nameof(TemperatureText));
        _services.Settings.Temperature = value;
    }

    partial void OnMaxTokensChanged(int value) => _services.Settings.MaxTokens = value;
    partial void OnTimeoutSecondsChanged(int value) => _services.Settings.TimeoutSeconds = value;
    partial void OnSystemPromptChanged(string value) => _services.Settings.SystemPrompt = value ?? "";
    partial void OnResponseFontSizeChanged(double value) => _services.Settings.ResponseFontSize = value;

    partial void OnSelectedTemplateChanged(PromptTemplate? value)
    {
        if (value is null || _applyingTemplate) return;
        Prompt = value.Prompt;
        SystemPrompt = value.SystemPrompt ?? "";
        IsSystemPromptExpanded = !string.IsNullOrWhiteSpace(SystemPrompt);
        StatusText = Loc.T("Main.TemplateLoaded", value.DisplayName);
    }

    // ---------------- Düzen ----------------

    /// <summary>Pencere genişliğine ve ayara göre panel düzenini belirler.</summary>
    public void UpdateLayout(double windowWidth)
    {
        _windowWidth = windowWidth;
        PanelColumns = _services.Settings.LayoutMode switch
        {
            PanelLayoutMode.Horizontal => 3,
            PanelLayoutMode.Vertical => 1,
            _ => windowWidth >= CompactWidthThreshold ? 3 : 1,
        };
    }

    // ---------------- Karşılaştırma ----------------

    private bool CanSend() =>
        !IsRunning && !string.IsNullOrWhiteSpace(Prompt) && Panels.Any(p => p.IsEnabled);

    [RelayCommand(CanExecute = nameof(CanSend))]
    private async Task SendAsync()
    {
        var active = Panels.Where(p => p.IsEnabled).ToList();
        foreach (var p in Panels.Except(active)) p.Reset();

        var missing = active.Where(p => !_services.HasApiKey(p.SelectedProvider)).Select(p => p.SelectedProvider.DisplayName).Distinct().ToList();
        if (missing.Count > 0 &&
            !Dialogs.Confirm(Loc.T("Main.MissingKeysConfirm", string.Join(", ", missing))))
        {
            return;
        }

        PersistPanels();
        var request = BuildRequest();
        _runCts = new CancellationTokenSource();
        IsRunning = true;
        StatusText = Loc.T("Main.Sending", active.Count);

        try
        {
            var timeout = TimeSpan.FromSeconds(TimeoutSeconds);
            // Tüm paneller aynı anda (paralel) çalışır.
            var tasks = active.Select(p => RunPanelAndReportAsync(p, request, timeout, _runCts.Token)).ToList();
            var results = await Task.WhenAll(tasks);

            var record = new ComparisonRecord
            {
                CreatedAt = DateTime.Now,
                Prompt = request.Prompt,
                SystemPrompt = request.SystemPrompt,
                Temperature = request.Temperature,
                MaxTokens = request.MaxTokens,
                Results = results.Where(r => r is not null).Select(r => r!).OrderBy(r => r.Slot).ToList(),
            };
            LastComparison = record;
            MarkWinners();
            SaveToHistory(record);

            var ok = record.Results.Count(r => r.Status == RunStatus.Completed);
            StatusText = _runCts.IsCancellationRequested
                ? Loc.T("Main.StoppedSummary", ok, active.Count)
                : Loc.T("Main.DoneSummary", ok, active.Count, DateTime.Now);
        }
        catch (Exception ex)
        {
            Logger.Log("Karşılaştırma hatası", ex);
            StatusText = Loc.T("Main.Error", ex.Message);
        }
        finally
        {
            IsRunning = false;
            _runCts.Dispose();
            _runCts = null;
        }
    }

    private async Task<ResultRecord?> RunPanelAndReportAsync(PanelViewModel panel, ChatRequest request, TimeSpan timeout, CancellationToken ct)
    {
        var result = await panel.RunAsync(request, timeout, ct);
        var running = Panels.Count(p => p.IsBusy);
        if (running > 0) StatusText = Loc.T("Main.PanelDone", panel.Title, running);
        return result;
    }

    private ChatRequest BuildRequest() => new()
    {
        Model = "",
        Prompt = Prompt.Trim(),
        SystemPrompt = string.IsNullOrWhiteSpace(SystemPrompt) ? null : SystemPrompt.Trim(),
        Temperature = Math.Round(Temperature, 2),
        MaxTokens = MaxTokens,
    };

    private bool CanStop() => IsRunning;

    [RelayCommand(CanExecute = nameof(CanStop))]
    private void Stop()
    {
        _runCts?.Cancel();
        StatusText = Loc.T("Main.Stopping");
    }

    /// <summary>Tek bir paneli mevcut prompt ile tekrar çalıştırır ve geçmişteki kaydı günceller.</summary>
    private async Task RetryPanelAsync(PanelViewModel panel)
    {
        if (IsRunning) return;
        if (string.IsNullOrWhiteSpace(Prompt))
        {
            Dialogs.Info(Loc.T("Main.WritePromptFirst"));
            return;
        }

        PersistPanels();
        var request = BuildRequest();
        _runCts = new CancellationTokenSource();
        IsRunning = true;
        StatusText = Loc.T("Main.Retrying", panel.Title);
        try
        {
            panel.IsEnabled = true;
            var result = await panel.RunAsync(request, TimeSpan.FromSeconds(TimeoutSeconds), _runCts.Token);
            if (result is null) return;

            // Aynı prompt'un önceki karşılaştırmasıysa o kaydı güncelle, değilse yeni kayıt oluştur.
            var record = LastComparison is { } last && last.Prompt == request.Prompt && last.SystemPrompt == request.SystemPrompt
                ? last
                : new ComparisonRecord
                {
                    Prompt = request.Prompt, SystemPrompt = request.SystemPrompt,
                    Temperature = request.Temperature, MaxTokens = request.MaxTokens,
                };
            record.CreatedAt = DateTime.Now;
            record.Results.RemoveAll(r => r.Slot == panel.Slot);
            record.Results.Add(result);
            record.Results.Sort((a, b) => a.Slot.CompareTo(b.Slot));

            if (record.Id != 0) TryDeleteHistory(record.Id);
            record.Id = 0;
            LastComparison = record;
            MarkWinners();
            SaveToHistory(record);
            StatusText = Loc.T("Main.Retried", panel.Title, panel.StatusText);
        }
        finally
        {
            IsRunning = false;
            _runCts.Dispose();
            _runCts = null;
        }
    }

    /// <summary>Başarılı yanıtlar arasında en hızlı, en erken başlayan ve en ucuz olanı işaretler.</summary>
    private void MarkWinners()
    {
        foreach (var p in Panels) p.IsFastest = p.IsQuickestStart = p.IsCheapest = false;
        var done = Panels.Where(p => p.LastResult is { Status: RunStatus.Completed }).ToList();
        if (done.Count < 2) return;

        done.MinBy(p => p.LastResult!.TotalMs)!.IsFastest = true;
        var withTtft = done.Where(p => p.LastResult!.TtftMs is not null).ToList();
        if (withTtft.Count >= 2) withTtft.MinBy(p => p.LastResult!.TtftMs)!.IsQuickestStart = true;
        var priced = done.Where(p => p.LastResult!.CostUsd is not null).ToList();
        if (priced.Count >= 2 && priced.Select(p => p.LastResult!.CostUsd).Distinct().Count() > 1)
            priced.MinBy(p => p.LastResult!.CostUsd)!.IsCheapest = true;
    }

    private void SaveToHistory(ComparisonRecord record)
    {
        if (!_services.Settings.AutoSaveHistory || record.Results.Count == 0) return;
        try
        {
            _services.History.Save(record);
        }
        catch (Exception ex)
        {
            Logger.Log("Geçmiş kaydedilemedi", ex);
            StatusText = Loc.T("Main.HistorySaveFailed", ex.Message);
        }
    }

    private void TryDeleteHistory(long id)
    {
        try { _services.History.Delete(id); }
        catch (Exception ex) { Logger.Log("Geçmiş kaydı silinemedi", ex); }
    }

    [RelayCommand]
    private void ClearAll()
    {
        if (IsRunning) return;
        Prompt = "";
        foreach (var p in Panels) p.Reset();
        LastComparison = null;
        SelectedTemplate = null;
        StatusText = BuildReadyStatus();
    }

    // ---------------- Dışa aktarma ----------------

    private bool CanExport(ExportFormat format) => !IsRunning && LastComparison is not null;

    [RelayCommand(CanExecute = nameof(CanExport))]
    private void Export(ExportFormat format)
    {
        if (LastComparison is null) return;
        ExportRecords([LastComparison], format, $"llm-kiyas-{LastComparison.CreatedAt:yyyyMMdd-HHmm}");
    }

    public static void ExportRecords(IReadOnlyList<ComparisonRecord> records, ExportFormat format, string baseName)
    {
        var path = Dialogs.SaveFile(ComparisonExporter.FileFilter(format), baseName + ComparisonExporter.FileExtension(format));
        if (path is null) return;
        try
        {
            ComparisonExporter.ExportToFile(records, format, path);
            if (Dialogs.Confirm(Loc.T("Export.SavedOpen", path)))
                Dialogs.OpenUrl(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Dialogs.Error(Loc.T("Export.SaveFailed", ex.Message));
        }
    }

    // ---------------- Şablonlar ----------------

    private void ReloadTemplates(string? selectName = null)
    {
        _applyingTemplate = true;
        Templates.Clear();
        foreach (var t in _services.Templates.LoadAll()) Templates.Add(t);
        SelectedTemplate = selectName is null ? null : Templates.FirstOrDefault(t => !t.IsBuiltIn && t.Name == selectName);
        _applyingTemplate = false;
    }

    [RelayCommand]
    private void SaveTemplate()
    {
        if (string.IsNullOrWhiteSpace(Prompt))
        {
            Dialogs.Info(Loc.T("Templates.NeedPrompt"));
            return;
        }
        var name = Dialogs.AskText(Loc.T("Templates.AskName"), SelectedTemplate is { IsBuiltIn: false } t ? t.Name : "")?.Trim();
        if (string.IsNullOrEmpty(name)) return;

        var user = _services.Templates.LoadUserTemplates();
        var existing = user.FindIndex(x => string.Equals(x.Name, name, StringComparison.CurrentCultureIgnoreCase));
        if (existing >= 0 && !Dialogs.Confirm(Loc.T("Templates.OverwriteConfirm", name))) return;

        var template = new PromptTemplate
        {
            Name = name,
            Prompt = Prompt,
            SystemPrompt = string.IsNullOrWhiteSpace(SystemPrompt) ? null : SystemPrompt,
        };
        if (existing >= 0) user[existing] = template;
        else user.Add(template);

        try
        {
            _services.Templates.SaveUserTemplates(user);
            ReloadTemplates(name);
            StatusText = Loc.T("Templates.Saved", name);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Dialogs.Error(Loc.T("Templates.SaveFailed", ex.Message));
        }
    }

    private bool CanDeleteTemplate() => SelectedTemplate is { IsBuiltIn: false };

    [RelayCommand(CanExecute = nameof(CanDeleteTemplate))]
    private void DeleteTemplate()
    {
        if (SelectedTemplate is not { IsBuiltIn: false } t) return;
        if (!Dialogs.Confirm(Loc.T("Templates.DeleteConfirm", t.Name))) return;
        var user = _services.Templates.LoadUserTemplates();
        user.RemoveAll(x => x.Name == t.Name);
        _services.Templates.SaveUserTemplates(user);
        ReloadTemplates();
        StatusText = Loc.T("Templates.Deleted", t.Name);
    }

    // ---------------- Pencereler ----------------

    [RelayCommand]
    private void OpenSettings()
    {
        var vm = new SettingsViewModel(_services);
        var window = new SettingsWindow { DataContext = vm, Owner = Application.Current.MainWindow };
        if (window.ShowDialog() != true) return;

        ResponseFontSize = _services.Settings.ResponseFontSize;
        RenderMarkdown = _services.Settings.RenderMarkdown;
        TimeoutSeconds = _services.Settings.TimeoutSeconds;
        IsDarkTheme = _services.Settings.Theme == AppTheme.Dark;
        UpdateLayout(_windowWidth);
        foreach (var p in Panels) p.RefreshProviderHint();
        StatusText = Loc.T("Main.SettingsSaved");
    }

    [RelayCommand]
    private void OpenHistory()
    {
        var vm = new HistoryViewModel(_services, LoadFromHistory);
        var window = new HistoryWindow { DataContext = vm, Owner = Application.Current.MainWindow };
        window.ShowDialog();
    }

    /// <summary>Geçmişteki bir karşılaştırmayı ana ekrana yükler; istenirse tekrar çalıştırır.</summary>
    private void LoadFromHistory(ComparisonRecord record, bool rerun)
    {
        if (IsRunning) return;
        _applyingTemplate = true;
        SelectedTemplate = null;
        _applyingTemplate = false;

        Prompt = record.Prompt;
        SystemPrompt = record.SystemPrompt ?? "";
        IsSystemPromptExpanded = !string.IsNullOrWhiteSpace(SystemPrompt);
        Temperature = record.Temperature;
        MaxTokens = record.MaxTokens;

        foreach (var p in Panels)
        {
            var r = record.Results.FirstOrDefault(x => x.Slot == p.Slot);
            if (r is null)
            {
                p.Reset();
                p.IsEnabled = false;
            }
            else if (rerun)
            {
                p.Reset();
                p.ApplyConfig(r.ProviderId, r.Model);
            }
            else
            {
                p.ShowRecord(r);
            }
        }

        if (rerun)
        {
            LastComparison = null;
            _ = SendCommand.ExecuteAsync(null);
        }
        else
        {
            LastComparison = record;
            MarkWinners();
            StatusText = Loc.T("Main.LoadedFromHistory", record.CreatedAtText);
        }
    }

    [RelayCommand]
    private void ToggleTheme()
    {
        _services.Settings.Theme = _services.Settings.Theme == AppTheme.Dark ? AppTheme.Light : AppTheme.Dark;
        ThemeService.Apply(_services.Settings.Theme);
        IsDarkTheme = _services.Settings.Theme == AppTheme.Dark;
        _services.SaveSettings();
    }

    [RelayCommand]
    private void ToggleLanguage()
    {
        var next = Loc.Language == AppLanguage.English ? AppLanguage.Turkish : AppLanguage.English;
        _services.Settings.Language = next;
        _services.SaveSettings();
        Loc.Language = next; // LanguageChanged → OnLanguageChanged
    }

    /// <summary>Dil değişince kodda üretilen metinleri ve şablon listesini yeni dile göre yeniler.</summary>
    private void OnLanguageChanged()
    {
        // Seçili hazır şablon hiç değiştirilmeden duruyorsa, yeni dildeki karşılığı yüklenir (prompt da çevrilir).
        var old = SelectedTemplate;
        var oldIndex = old is { IsBuiltIn: true } ? Templates.IndexOf(old) : -1;
        var untouched = old is not null && Prompt == old.Prompt && SystemPrompt == (old.SystemPrompt ?? "");

        ReloadTemplates(old is { IsBuiltIn: false } ? old.Name : null);
        if (oldIndex >= 0 && untouched && !IsRunning && oldIndex < Templates.Count && Templates[oldIndex].IsBuiltIn)
            SelectedTemplate = Templates[oldIndex];

        OnPropertyChanged(nameof(TemperatureText));
        OnPropertyChanged(nameof(LanguageCode));
        foreach (var p in Panels) p.RefreshTexts();
        if (!IsRunning) StatusText = Loc.T("Main.LanguageChanged");
    }

    [RelayCommand]
    private void ChangeFontSize(string delta)
    {
        if (!double.TryParse(delta, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var d)) return;
        ResponseFontSize = Math.Clamp(ResponseFontSize + d, 10, 28);
    }

    [RelayCommand]
    private void OpenDataFolder() => Dialogs.OpenUrl(AppPaths.DataDirectory);

    // ---------------- Kalıcılık ----------------

    private void PersistPanels()
    {
        _services.Settings.Panels = Panels.Select(p => p.ToConfig()).ToList();
        _services.SaveSettings();
    }

    /// <summary>Pencere kapanırken çağrılır.</summary>
    public void OnClosing(double width, double height, bool maximized)
    {
        _runCts?.Cancel();
        var s = _services.Settings;
        s.Panels = Panels.Select(p => p.ToConfig()).ToList();
        if (!maximized && width > 0 && height > 0)
        {
            s.WindowWidth = width;
            s.WindowHeight = height;
        }
        s.WindowMaximized = maximized;
        _services.SaveSettings();
    }

    private string BuildReadyStatus()
    {
        var configured = ProviderCatalog.All.Count(p => p.RequiresApiKey && _services.HasApiKey(p));
        return configured == 0
            ? Loc.T("Main.ReadyNoKeys")
            : Loc.T("Main.ReadyWithKeys", configured);
    }
}
