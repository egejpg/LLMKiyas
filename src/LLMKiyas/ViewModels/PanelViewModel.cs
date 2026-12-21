using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Text;
using System.Windows;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LLMKiyas.Core.Comparison;
using LLMKiyas.Core.Export;
using LLMKiyas.Core.Local;
using LLMKiyas.Core.Localization;
using LLMKiyas.Core.Providers;
using LLMKiyas.Core.Storage;
using LLMKiyas.Services;

namespace LLMKiyas.ViewModels;

public enum PanelState
{
    Idle,
    Waiting,
    Thinking,
    Streaming,
    Completed,
    Error,
    Cancelled,
}

/// <summary>Ekrandaki üç model panelinden biri.</summary>
public sealed partial class PanelViewModel : ObservableObject
{
    private readonly AppServices _services;
    private readonly DispatcherTimer _flushTimer;
    private readonly StringBuilder _pendingText = new();
    private readonly StringBuilder _pendingReasoning = new();
    private readonly Lock _bufferLock = new();
    private readonly Stopwatch _elapsed = new();
    private readonly Dictionary<string, IReadOnlyList<string>> _fetchedModels = new(StringComparer.OrdinalIgnoreCase);
    private CancellationTokenSource? _modelFetchCts;
    private readonly DispatcherTimer _localCheckTimer;
    private CancellationTokenSource? _setupCts;
    private int _localCheckVersion;

    // Bilgi notu çeviri anahtarıyla saklanır ki dil değişince yeniden yazılabilsin.
    private string? _noticeKey;
    private object?[] _noticeArgs = [];

    public PanelViewModel(int slot, AppServices services, PanelConfig config)
    {
        Slot = slot;
        _services = services;
        _flushTimer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(60) };
        _flushTimer.Tick += (_, _) => Flush();
        // Model adı yazılırken her tuşta değil, yazma bitince kontrol et.
        _localCheckTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(700) };
        _localCheckTimer.Tick += async (_, _) =>
        {
            _localCheckTimer.Stop();
            await CheckLocalSetupAsync(autoStart: false);
        };
        OllamaSetupFlow.Changed += async (_, _) =>
        {
            if (!IsSettingUp) await CheckLocalSetupAsync(autoStart: false);
        };

        SelectedProvider = ProviderCatalog.Find(config.ProviderId) ?? ProviderCatalog.Gemini;
        Model = string.IsNullOrWhiteSpace(config.Model) ? SelectedProvider.SuggestedModels.FirstOrDefault() ?? "" : config.Model;
        IsEnabled = config.Enabled;
        RefreshSuggestions();
        // Not: SelectedProvider atanınca OnSelectedProviderChanged, Ollama'nın durumunu kontrol eder (gerekirse başlatır).
    }

    public int Slot { get; }
    public string Title => Loc.T("Panel.Title", Slot);
    public IReadOnlyList<ProviderInfo> Providers => ProviderCatalog.All;
    public ObservableCollection<string> ModelSuggestions { get; } = [];

    /// <summary>Ana ekran bu paneli tek başına tekrar çalıştırmak için bu olayı dinler.</summary>
    public event EventHandler? RetryRequested;

    [ObservableProperty] public partial ProviderInfo SelectedProvider { get; set; }
    [ObservableProperty] public partial string Model { get; set; } = "";
    [ObservableProperty] public partial bool IsEnabled { get; set; } = true;

    [ObservableProperty] public partial string ResponseText { get; set; } = "";
    [ObservableProperty] public partial string ReasoningText { get; set; } = "";
    [ObservableProperty] public partial string? ErrorMessage { get; set; }
    [ObservableProperty] public partial string? Notice { get; set; }
    [ObservableProperty] public partial bool IsFetchingModels { get; set; }

    // ---- Ollama tek tık kurulum ----
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(LocalActionText), nameof(LocalStatusText), nameof(ShowLocalSetup))]
    public partial LocalAction LocalAction { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowLocalSetup))]
    public partial bool IsSettingUp { get; set; }

    [ObservableProperty] public partial string SetupText { get; set; } = "";
    [ObservableProperty] public partial double SetupProgress { get; set; }
    [ObservableProperty] public partial bool SetupIndeterminate { get; set; } = true;

    public bool ShowLocalSetup => LocalAction != LocalAction.None || IsSettingUp;

    public string LocalStatusText => LocalAction switch
    {
        LocalAction.Install => Loc.T("Ollama.Status.NotInstalled"),
        LocalAction.Start => Loc.T("Ollama.Status.NotRunning"),
        LocalAction.PullModel => Loc.T("Ollama.Status.ModelMissing", Model.Trim()),
        _ => "",
    };

    public string LocalActionText => LocalAction switch
    {
        LocalAction.Install => Loc.T("Ollama.Action.Install"),
        LocalAction.Start => Loc.T("Ollama.Action.Start"),
        LocalAction.PullModel => Loc.T("Ollama.Action.Pull"),
        _ => "",
    };

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StatusText), nameof(IsBusy), nameof(HasResult))]
    public partial PanelState State { get; set; } = PanelState.Idle;

    [ObservableProperty] public partial string ElapsedText { get; set; } = "";
    [ObservableProperty] public partial string TtftText { get; set; } = "—";
    [ObservableProperty] public partial string TotalText { get; set; } = "—";
    [ObservableProperty] public partial string TokensText { get; set; } = "—";
    [ObservableProperty] public partial string SpeedText { get; set; } = "—";
    [ObservableProperty] public partial string CostText { get; set; } = "—";
    [ObservableProperty] public partial bool IsFastest { get; set; }
    [ObservableProperty] public partial bool IsQuickestStart { get; set; }
    [ObservableProperty] public partial bool IsCheapest { get; set; }

    /// <summary>Son çalıştırmanın sonucu (geçmişe kaydetme ve dışa aktarma için).</summary>
    public ResultRecord? LastResult { get; private set; }

    public bool IsBusy => State is PanelState.Waiting or PanelState.Thinking or PanelState.Streaming;
    public bool HasResult => State is PanelState.Completed or PanelState.Error or PanelState.Cancelled;
    public bool HasReasoning => ReasoningText.Length > 0;

    public string StatusText => State switch
    {
        PanelState.Idle => Loc.T(IsEnabled ? "State.Idle" : "State.Disabled"),
        PanelState.Waiting => Loc.T("State.Waiting"),
        PanelState.Thinking => Loc.T("State.Thinking"),
        PanelState.Streaming => Loc.T("State.Streaming"),
        PanelState.Completed => Loc.T("State.Completed"),
        PanelState.Error => Loc.T("State.Error"),
        PanelState.Cancelled => Loc.T("State.Cancelled"),
        _ => "",
    };

    public string ProviderHint => SelectedProvider.IsLocal
        ? Loc.T("Panel.LocalServer", _services.Settings.GetBaseUrl(SelectedProvider))
        : _services.HasApiKey(SelectedProvider) ? SelectedProvider.Description : Loc.T("Panel.NoKeyHint");

    public bool ProviderNeedsKey => !_services.HasApiKey(SelectedProvider);

    partial void OnSelectedProviderChanged(ProviderInfo oldValue, ProviderInfo newValue)
    {
        // Sağlayıcı değişince eski sağlayıcının modeli artık geçerli değildir.
        if (oldValue is not null && oldValue.Id != newValue.Id)
            Model = newValue.SuggestedModels.FirstOrDefault() ?? "";
        RefreshSuggestions();
        RefreshProviderHint();
        _ = CheckLocalSetupAsync(autoStart: true);
    }

    partial void OnModelChanged(string value)
    {
        if (SelectedProvider?.Id != ProviderCatalog.Ollama.Id) return;
        _localCheckTimer.Stop();
        _localCheckTimer.Start();
    }

    partial void OnIsEnabledChanged(bool value) => OnPropertyChanged(nameof(StatusText));
    partial void OnReasoningTextChanged(string value) => OnPropertyChanged(nameof(HasReasoning));

    /// <summary>Dil değişince kodda üretilen metinleri (durum, ipucu, ölçümler, bilgi notu) yeniden yazar.</summary>
    public void RefreshTexts()
    {
        OnPropertyChanged(nameof(Title));
        OnPropertyChanged(nameof(StatusText));
        RefreshProviderHint();
        if (LastResult is not null && !IsBusy) ShowMetrics(LastResult);
        if (_noticeKey is not null) Notice = Loc.T(_noticeKey, _noticeArgs);
        OnPropertyChanged(nameof(LocalStatusText));
        OnPropertyChanged(nameof(LocalActionText));
    }

    /// <summary>
    /// Ollama seçiliyse durumunu kontrol eder ve gerekirse "Kur / Başlat / Modeli indir" düğmesini gösterir.
    /// <paramref name="autoStart"/> true ise kurulu ama kapalı Ollama sessizce başlatılır.
    /// </summary>
    public async Task CheckLocalSetupAsync(bool autoStart)
    {
        var version = ++_localCheckVersion;
        if (SelectedProvider?.Id != ProviderCatalog.Ollama.Id)
        {
            LocalAction = LocalAction.None;
            return;
        }
        try
        {
            var setup = OllamaSetupFlow.Create(_services);
            var status = await setup.GetStatusAsync(Model.Trim());
            if (status == OllamaStatus.NotRunning && autoStart && IsEnabled && !OllamaSetupFlow.IsBusy)
            {
                IsSettingUp = true;
                SetupIndeterminate = true;
                SetupText = Loc.T("Ollama.Step.Start");
                try
                {
                    if (await OllamaSetupFlow.EnsureStartedAsync(_services))
                        status = await setup.GetStatusAsync(Model.Trim());
                }
                finally
                {
                    IsSettingUp = false;
                }
            }
            if (version == _localCheckVersion) LocalAction = OllamaSetupFlow.ActionFor(status);
        }
        catch (Exception ex)
        {
            Logger.Log("Ollama durumu kontrol edilemedi", ex);
        }
    }

    /// <summary>Paneldeki tek tık düğmesi: onay al, kur/başlat/indir, ilerlemeyi göster.</summary>
    [RelayCommand]
    private async Task RunLocalActionAsync()
    {
        var action = LocalAction;
        var model = Model.Trim();
        if (action == LocalAction.None || !OllamaSetupFlow.Confirm(action, model)) return;

        // Önceki "kurulu değil / model yok" hatası artık geçersiz: kurulum başlıyor.
        ErrorMessage = null;
        if (State == PanelState.Error) State = PanelState.Idle;
        _setupCts = new CancellationTokenSource();
        IsSettingUp = true;
        SetupIndeterminate = true;
        SetupProgress = 0;
        var progress = new Progress<OllamaProgress>(p =>
        {
            SetupText = p.Message;
            SetupIndeterminate = p.Fraction is null;
            if (p.Fraction is { } f) SetupProgress = f;
        });
        try
        {
            if (await OllamaSetupFlow.RunAsync(OllamaSetupFlow.Create(_services), action, model, progress, _setupCts.Token))
            {
                // Akış her durumda modeli de hazır hâle getirir (Başlat sonrası eksikse indirir), o yüzden sonuç hep "hazır".
                SetNotice("Ollama.Done.Ready", model);
                _fetchedModels.Remove(SelectedProvider.Id); // yeni indirilen model listede görünsün
            }
        }
        catch (OperationCanceledException)
        {
            SetNotice("Ollama.Cancelled");
        }
        catch (Exception ex)
        {
            if (ex is not LlmException) Logger.Log("Ollama kurulumu başarısız", ex);
            Dialogs.Error(Loc.T("Ollama.Failed", ex.Message, OllamaSetup.DownloadPageUrl));
        }
        finally
        {
            IsSettingUp = false;
            _setupCts.Dispose();
            _setupCts = null;
            await CheckLocalSetupAsync(autoStart: false);
        }
    }

    [RelayCommand]
    private void CancelLocalAction() => _setupCts?.Cancel();

    private void SetNotice(string? key, params object?[] args)
    {
        _noticeKey = key;
        _noticeArgs = args;
        Notice = key is null ? null : Loc.T(key, args);
    }

    public void RefreshProviderHint()
    {
        OnPropertyChanged(nameof(ProviderHint));
        OnPropertyChanged(nameof(ProviderNeedsKey));
    }

    private void RefreshSuggestions()
    {
        if (SelectedProvider is null) return;
        var current = Model;
        ModelSuggestions.Clear();
        var models = _fetchedModels.TryGetValue(SelectedProvider.Id, out var fetched) && fetched.Count > 0
            ? fetched
            : SelectedProvider.SuggestedModels;
        foreach (var m in models) ModelSuggestions.Add(m);
        Model = current; // ComboBox metnini koru
    }

    public PanelConfig ToConfig() => new() { ProviderId = SelectedProvider.Id, Model = Model.Trim(), Enabled = IsEnabled };

    public void ApplyConfig(string providerId, string model)
    {
        SelectedProvider = ProviderCatalog.Find(providerId) ?? SelectedProvider;
        Model = model;
        IsEnabled = true;
    }

    /// <summary>Sağlayıcının API'sinden güncel model listesini çeker.</summary>
    [RelayCommand]
    private async Task RefreshModelsAsync()
    {
        _modelFetchCts?.Cancel();
        _modelFetchCts = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        IsFetchingModels = true;
        try
        {
            var provider = _services.CreateProvider(SelectedProvider);
            var models = await provider.ListModelsAsync(_modelFetchCts.Token);
            if (models.Count == 0)
            {
                Dialogs.Info(Loc.T("Panel.NoModelsReturned", SelectedProvider.DisplayName) +
                             (SelectedProvider.Id == ProviderCatalog.Ollama.Id ? "\n\n" + Loc.T("Panel.OllamaPullHint") : ""));
                return;
            }
            _fetchedModels[SelectedProvider.Id] = models;
            RefreshSuggestions();
            SetNotice("Panel.ModelsFound", models.Count);
        }
        catch (OperationCanceledException)
        {
            Dialogs.Error(Loc.T("Panel.ModelListTimeout"));
        }
        catch (LlmException ex)
        {
            Dialogs.Error(Loc.T("Panel.ModelListFailed", ex.Message));
        }
        catch (Exception ex)
        {
            Logger.Log("Model listesi hatası", ex);
            Dialogs.Error(Loc.T("Panel.ModelListFailed", ex.Message));
        }
        finally
        {
            IsFetchingModels = false;
        }
    }

    [RelayCommand]
    private void Copy()
    {
        var text = string.IsNullOrEmpty(ResponseText) ? ErrorMessage : ResponseText;
        if (string.IsNullOrEmpty(text)) return;
        try
        {
            Clipboard.SetText(text);
            SetNotice("Panel.Copied");
        }
        catch (Exception ex)
        {
            // Pano başka bir uygulama tarafından kilitliyse
            SetNotice("Panel.CopyFailed", ex.Message);
        }
    }

    [RelayCommand]
    private void Retry() => RetryRequested?.Invoke(this, EventArgs.Empty);

    public void Reset()
    {
        lock (_bufferLock)
        {
            _pendingText.Clear();
            _pendingReasoning.Clear();
        }
        ResponseText = "";
        ReasoningText = "";
        ErrorMessage = null;
        SetNotice(null);
        ElapsedText = "";
        TtftText = TotalText = TokensText = SpeedText = CostText = "—";
        IsFastest = IsQuickestStart = IsCheapest = false;
        LastResult = null;
        State = PanelState.Idle;
    }

    /// <summary>Bu paneldeki modeli çalıştırır; sonuç <see cref="LastResult"/> içinde saklanır.</summary>
    public async Task<ResultRecord?> RunAsync(ChatRequest baseRequest, TimeSpan timeout, CancellationToken ct)
    {
        Reset();
        var model = Model.Trim();
        if (string.IsNullOrEmpty(model))
        {
            ErrorMessage = Loc.T("Panel.EmptyModel");
            State = PanelState.Error;
            return null;
        }

        var isOllama = SelectedProvider.Id == ProviderCatalog.Ollama.Id;
        if (isOllama)
        {
            State = PanelState.Waiting;
            await OllamaSetupFlow.EnsureStartedAsync(_services, ct);
        }

        var provider = _services.CreateProvider(SelectedProvider);
        var request = baseRequest with { Model = model };
        var price = _services.Settings.GetPrice(SelectedProvider, model);

        State = PanelState.Waiting;
        _elapsed.Restart();
        _flushTimer.Start();

        RunOutcome outcome;
        try
        {
            // Akış arka planda okunur; arayüz zamanlayıcı ile toplu güncellenir (akıcı kalır).
            outcome = await Task.Run(() => StreamRunner.RunAsync(provider, request, timeout, price,
                text => { lock (_bufferLock) _pendingText.Append(text); },
                reasoning => { lock (_bufferLock) _pendingReasoning.Append(reasoning); },
                ct), CancellationToken.None);
        }
        finally
        {
            _flushTimer.Stop();
            _elapsed.Stop();
        }

        Flush();
        ResponseText = outcome.Text; // son hâl: tamponda kalan bir şey olmasın
        ReasoningText = outcome.Reasoning;
        ElapsedText = "";

        var m = outcome.Metrics;
        ErrorMessage = outcome.Error is not null && outcome.Status != RunStatus.Cancelled ? outcome.Error : null;
        if (outcome.Status == RunStatus.Cancelled) SetNotice("Panel.NoticeStopped");
        else if (outcome.WasTruncated && outcome.Text.Length > 0) SetNotice("Panel.NoticeTruncated");
        else if (m.TokensEstimated && outcome.Status == RunStatus.Completed) SetNotice("Panel.NoticeEstimated");

        State = outcome.Status switch
        {
            RunStatus.Completed => PanelState.Completed,
            RunStatus.Cancelled => PanelState.Cancelled,
            _ => PanelState.Error,
        };

        LastResult = ResultRecord.From(Slot, SelectedProvider.Id, SelectedProvider.DisplayName, model, outcome);
        ShowMetrics(LastResult);

        if (isOllama && outcome.Status == RunStatus.Error)
        {
            // Bağlantı/model hatasıysa ham hata yerine ne yapılacağını söyle ve tek tık düğmesini göster.
            await CheckLocalSetupAsync(autoStart: false);
            if (LocalAction != LocalAction.None) ErrorMessage = LocalStatusText + " " + Loc.T("Ollama.UseButton", LocalActionText);
        }
        return LastResult;
    }

    /// <summary>Bir sonucun ölçümlerini etkin dilin biçimleriyle panele yazar.</summary>
    private void ShowMetrics(ResultRecord r)
    {
        TtftText = ComparisonExporter.FormatMs(r.TtftMs);
        TotalText = ComparisonExporter.FormatMs(r.TotalMs);
        TokensText = $"{ComparisonExporter.FormatTokens(r.InputTokens, r.TokensEstimated)} → {ComparisonExporter.FormatTokens(r.OutputTokens, r.TokensEstimated)}";
        SpeedText = ComparisonExporter.FormatTps(r.TokensPerSecond);
        CostText = r.CostUsd is not null ? ComparisonExporter.FormatCost(r.CostUsd)
            : r.InputTokens is null && r.OutputTokens is null ? "—" : Loc.T("Cost.None");
    }

    /// <summary>Arka planda biriken metni arayüze aktarır.</summary>
    private void Flush()
    {
        string text, reasoning;
        lock (_bufferLock)
        {
            text = _pendingText.ToString();
            reasoning = _pendingReasoning.ToString();
            _pendingText.Clear();
            _pendingReasoning.Clear();
        }

        if (reasoning.Length > 0) ReasoningText += reasoning;
        if (text.Length > 0) ResponseText += text;

        if (IsBusy)
        {
            if (ResponseText.Length > 0) State = PanelState.Streaming;
            else if (ReasoningText.Length > 0) State = PanelState.Thinking;
            ElapsedText = ComparisonExporter.FormatSeconds(_elapsed.Elapsed.TotalSeconds);
        }
    }

    /// <summary>Geçmişten yüklenen bir sonucu panelde gösterir.</summary>
    public void ShowRecord(ResultRecord r)
    {
        Reset();
        ApplyConfig(r.ProviderId, r.Model);
        ResponseText = r.Response;
        ErrorMessage = r.Status == RunStatus.Error ? r.Error : null;
        ShowMetrics(r);
        LastResult = r;
        State = r.Status switch
        {
            RunStatus.Completed => PanelState.Completed,
            RunStatus.Cancelled => PanelState.Cancelled,
            _ => PanelState.Error,
        };
        SetNotice("Panel.NoticeFromHistory");
    }
}
