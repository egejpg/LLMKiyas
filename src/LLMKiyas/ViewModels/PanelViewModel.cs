using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Text;
using System.Windows;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LLMKiyas.Core.Comparison;
using LLMKiyas.Core.Export;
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

    public PanelViewModel(int slot, AppServices services, PanelConfig config)
    {
        Slot = slot;
        _services = services;
        _flushTimer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(60) };
        _flushTimer.Tick += (_, _) => Flush();

        SelectedProvider = ProviderCatalog.Find(config.ProviderId) ?? ProviderCatalog.Gemini;
        Model = string.IsNullOrWhiteSpace(config.Model) ? SelectedProvider.SuggestedModels.FirstOrDefault() ?? "" : config.Model;
        IsEnabled = config.Enabled;
        RefreshSuggestions();
    }

    public int Slot { get; }
    public string Title => $"Panel {Slot}";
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
        PanelState.Idle => IsEnabled ? "Hazır" : "Devre dışı",
        PanelState.Waiting => "Yanıt bekleniyor…",
        PanelState.Thinking => "Model düşünüyor…",
        PanelState.Streaming => "Yazıyor…",
        PanelState.Completed => "Tamamlandı",
        PanelState.Error => "Hata",
        PanelState.Cancelled => "Durduruldu",
        _ => "",
    };

    public string ProviderHint => SelectedProvider.IsLocal
        ? $"Yerel sunucu: {_services.Settings.GetBaseUrl(SelectedProvider)}"
        : _services.HasApiKey(SelectedProvider) ? SelectedProvider.Description : "⚠ API anahtarı girilmemiş — Ayarlar'dan ekleyin.";

    public bool ProviderNeedsKey => !_services.HasApiKey(SelectedProvider);

    partial void OnSelectedProviderChanged(ProviderInfo oldValue, ProviderInfo newValue)
    {
        // Sağlayıcı değişince eski sağlayıcının modeli artık geçerli değildir.
        if (oldValue is not null && oldValue.Id != newValue.Id)
            Model = newValue.SuggestedModels.FirstOrDefault() ?? "";
        RefreshSuggestions();
        RefreshProviderHint();
    }

    partial void OnIsEnabledChanged(bool value) => OnPropertyChanged(nameof(StatusText));
    partial void OnReasoningTextChanged(string value) => OnPropertyChanged(nameof(HasReasoning));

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
                Dialogs.Info($"{SelectedProvider.DisplayName} hiç model döndürmedi." +
                             (SelectedProvider.Id == ProviderCatalog.Ollama.Id ? "\n\nTerminalde örneğin şunu çalıştırın:  ollama pull llama3.2" : ""));
                return;
            }
            _fetchedModels[SelectedProvider.Id] = models;
            RefreshSuggestions();
            Notice = $"{models.Count} model bulundu. Listeden seçebilirsiniz.";
        }
        catch (OperationCanceledException)
        {
            Dialogs.Error("Model listesi alınamadı: zaman aşımı.");
        }
        catch (LlmException ex)
        {
            Dialogs.Error($"Model listesi alınamadı.\n\n{ex.Message}");
        }
        catch (Exception ex)
        {
            Logger.Log("Model listesi hatası", ex);
            Dialogs.Error($"Model listesi alınamadı.\n\n{ex.Message}");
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
            Notice = "Yanıt panoya kopyalandı.";
        }
        catch (Exception ex)
        {
            // Pano başka bir uygulama tarafından kilitliyse
            Notice = $"Kopyalanamadı: {ex.Message}";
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
        Notice = null;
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
            ErrorMessage = "Model adı boş. Listeden bir model seçin veya adını yazın.";
            State = PanelState.Error;
            return null;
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
        TtftText = ComparisonExporter.FormatMs(m.TimeToFirstTokenMs);
        TotalText = ComparisonExporter.FormatMs(m.TotalMs);
        TokensText = $"{ComparisonExporter.FormatTokens(m.InputTokens, m.TokensEstimated)} → {ComparisonExporter.FormatTokens(m.OutputTokens, m.TokensEstimated)}";
        SpeedText = ComparisonExporter.FormatTps(m.TokensPerSecond);
        CostText = m.CostUsd is not null ? ComparisonExporter.FormatCost(m.CostUsd)
            : m.InputTokens is null && m.OutputTokens is null ? "—" : "Fiyat yok";

        ErrorMessage = outcome.Error is not null && outcome.Status != RunStatus.Cancelled ? outcome.Error : null;
        if (outcome.Status == RunStatus.Cancelled) Notice = "Durduruldu — o ana kadar gelen yanıt gösteriliyor.";
        else if (outcome.WasTruncated && outcome.Text.Length > 0) Notice = "Yanıt maksimum token sınırında kesildi.";
        else if (m.TokensEstimated && outcome.Status == RunStatus.Completed) Notice = "≈ Token sayıları tahminidir (sağlayıcı bildirmedi).";

        State = outcome.Status switch
        {
            RunStatus.Completed => PanelState.Completed,
            RunStatus.Cancelled => PanelState.Cancelled,
            _ => PanelState.Error,
        };

        LastResult = ResultRecord.From(Slot, SelectedProvider.Id, SelectedProvider.DisplayName, model, outcome);
        return LastResult;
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
            ElapsedText = $"{_elapsed.Elapsed.TotalSeconds:0.0} sn";
        }
    }

    /// <summary>Geçmişten yüklenen bir sonucu panelde gösterir.</summary>
    public void ShowRecord(ResultRecord r)
    {
        Reset();
        ApplyConfig(r.ProviderId, r.Model);
        ResponseText = r.Response;
        ErrorMessage = r.Status == RunStatus.Error ? r.Error : null;
        TtftText = ComparisonExporter.FormatMs(r.TtftMs);
        TotalText = ComparisonExporter.FormatMs(r.TotalMs);
        TokensText = $"{ComparisonExporter.FormatTokens(r.InputTokens, r.TokensEstimated)} → {ComparisonExporter.FormatTokens(r.OutputTokens, r.TokensEstimated)}";
        SpeedText = ComparisonExporter.FormatTps(r.TokensPerSecond);
        CostText = r.CostUsd is not null ? ComparisonExporter.FormatCost(r.CostUsd)
            : r.InputTokens is null && r.OutputTokens is null ? "—" : "Fiyat yok";
        LastResult = r;
        State = r.Status switch
        {
            RunStatus.Completed => PanelState.Completed,
            RunStatus.Cancelled => PanelState.Cancelled,
            _ => PanelState.Error,
        };
        Notice = "Geçmişten yüklendi.";
    }
}
