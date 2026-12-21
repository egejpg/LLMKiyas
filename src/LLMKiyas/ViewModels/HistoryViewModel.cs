using System.Collections.ObjectModel;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LLMKiyas.Core.Comparison;
using LLMKiyas.Core.Export;
using LLMKiyas.Core.History;
using LLMKiyas.Core.Localization;
using LLMKiyas.Services;

namespace LLMKiyas.ViewModels;

public sealed partial class HistoryViewModel : ObservableObject
{
    private readonly AppServices _services;
    private readonly Action<ComparisonRecord, bool> _loadIntoMain;
    private readonly DispatcherTimer _searchDebounce;

    public HistoryViewModel(AppServices services, Action<ComparisonRecord, bool> loadIntoMain)
    {
        _services = services;
        _loadIntoMain = loadIntoMain;
        RenderMarkdown = services.Settings.RenderMarkdown;
        _searchDebounce = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(300) };
        _searchDebounce.Tick += (_, _) =>
        {
            _searchDebounce.Stop();
            Refresh();
        };
        Refresh();
    }

    /// <summary>Pencere kapanmasını isteyen olay (ana ekrana yükleme sonrası).</summary>
    public event EventHandler? CloseRequested;

    public ObservableCollection<ComparisonSummary> Items { get; } = [];

    /// <summary>Yanıtlar Markdown olarak biçimlendirilsin mi (Ayarlar → Genel).</summary>
    public bool RenderMarkdown { get; }

    [ObservableProperty] public partial string Query { get; set; } = "";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(DeleteCommand), nameof(LoadCommand), nameof(RerunCommand), nameof(ExportSelectedCommand))]
    public partial ComparisonSummary? SelectedItem { get; set; }

    [ObservableProperty] public partial ComparisonRecord? Detail { get; set; }
    [ObservableProperty] public partial string CountText { get; set; } = "";

    partial void OnQueryChanged(string value)
    {
        _searchDebounce.Stop();
        _searchDebounce.Start();
    }

    partial void OnSelectedItemChanged(ComparisonSummary? value)
    {
        try
        {
            Detail = value is null ? null : _services.History.Get(value.Id);
        }
        catch (Exception ex)
        {
            Logger.Log("Geçmiş kaydı okunamadı", ex);
            Detail = null;
        }
    }

    [RelayCommand]
    private void Refresh()
    {
        var selectedId = SelectedItem?.Id;
        try
        {
            var items = _services.History.Search(Query);
            Items.Clear();
            foreach (var i in items) Items.Add(i);
            var total = _services.History.Count();
            CountText = string.IsNullOrWhiteSpace(Query)
                ? Loc.T("History.Count", total)
                : Loc.T("History.CountFiltered", items.Count, total);
        }
        catch (Exception ex)
        {
            Logger.Log("Geçmiş okunamadı", ex);
            CountText = Loc.T("History.ReadFailed", ex.Message);
        }
        SelectedItem = Items.FirstOrDefault(i => i.Id == selectedId) ?? Items.FirstOrDefault();
        ExportAllCommand.NotifyCanExecuteChanged();
        ClearAllCommand.NotifyCanExecuteChanged();
    }

    private bool HasSelection() => SelectedItem is not null;
    private bool HasItems() => Items.Count > 0;

    [RelayCommand(CanExecute = nameof(HasSelection))]
    private void Delete()
    {
        if (SelectedItem is not { } item) return;
        if (!Dialogs.Confirm(Loc.T("History.DeleteConfirm", item.PromptPreview))) return;
        var index = Items.IndexOf(item);
        _services.History.Delete(item.Id);
        Refresh();
        if (Items.Count > 0) SelectedItem = Items[Math.Clamp(index, 0, Items.Count - 1)];
    }

    [RelayCommand(CanExecute = nameof(HasItems))]
    private void ClearAll()
    {
        if (!Dialogs.Confirm(Loc.T("History.ClearConfirm", _services.History.Count()))) return;
        _services.History.Clear();
        Refresh();
    }

    [RelayCommand(CanExecute = nameof(HasSelection))]
    private void Load() => LoadIntoMain(false);

    [RelayCommand(CanExecute = nameof(HasSelection))]
    private void Rerun() => LoadIntoMain(true);

    private void LoadIntoMain(bool rerun)
    {
        if (Detail is null) return;
        CloseRequested?.Invoke(this, EventArgs.Empty);
        _loadIntoMain(Detail, rerun);
    }

    [RelayCommand(CanExecute = nameof(HasSelection))]
    private void ExportSelected(ExportFormat format)
    {
        if (Detail is null) return;
        MainViewModel.ExportRecords([Detail], format, $"llm-kiyas-{Detail.CreatedAt:yyyyMMdd-HHmm}");
    }

    /// <summary>Listede görünen (arama sonucuna uyan) tüm kayıtları tek dosyaya aktarır.</summary>
    [RelayCommand(CanExecute = nameof(HasItems))]
    private void ExportAll(ExportFormat format)
    {
        var records = _services.History.GetMany(Items.Select(i => i.Id));
        MainViewModel.ExportRecords(records, format, $"{Loc.T("Export.HistoryFileName")}-{DateTime.Now:yyyyMMdd}");
    }
}
