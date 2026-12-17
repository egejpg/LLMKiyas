using System.ComponentModel;
using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using LLMKiyas.Core.Localization;
using LLMKiyas.Helpers;
using LLMKiyas.ViewModels;

namespace LLMKiyas.Views;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();

        // Sayı/tarih biçimleri etkin dile uysun; dil değişince de güncellensin.
        LocalizationSource.ApplyTo(this);
        Loc.LanguageChanged += (_, _) => LocalizationSource.ApplyTo(this);

        // Son pencere boyutunu geri yükle (ekrandan taşmayacak şekilde).
        var s = App.Services.Settings;
        Width = Math.Min(s.WindowWidth, SystemParameters.WorkArea.Width);
        Height = Math.Min(s.WindowHeight, SystemParameters.WorkArea.Height);
        if (s.WindowMaximized) WindowState = WindowState.Maximized;

        Loaded += (_, _) => PromptBox.Focus();
    }

    private MainViewModel? Vm => DataContext as MainViewModel;

    private void OnSizeChanged(object sender, SizeChangedEventArgs e) => Vm?.UpdateLayout(ActualWidth);

    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (Vm is not { } vm) return;
        var ctrl = Keyboard.Modifiers.HasFlag(ModifierKeys.Control);

        if (ctrl && e.Key == Key.Enter)
        {
            // Prompt kutusundaki son değişikliği hemen modele aktar.
            PromptBox.GetBindingExpression(System.Windows.Controls.TextBox.TextProperty)?.UpdateSource();
            if (vm.SendCommand.CanExecute(null)) vm.SendCommand.Execute(null);
            e.Handled = true;
        }
        else if (e.Key == Key.Escape && vm.IsRunning)
        {
            vm.StopCommand.Execute(null);
            e.Handled = true;
        }
        else if (ctrl && e.Key == Key.H)
        {
            vm.OpenHistoryCommand.Execute(null);
            e.Handled = true;
        }
        else if (ctrl && e.Key == Key.OemComma)
        {
            vm.OpenSettingsCommand.Execute(null);
            e.Handled = true;
        }
        else if (ctrl && e.Key is Key.OemPlus or Key.Add)
        {
            vm.ChangeFontSizeCommand.Execute("1");
            e.Handled = true;
        }
        else if (ctrl && e.Key is Key.OemMinus or Key.Subtract)
        {
            vm.ChangeFontSizeCommand.Execute("-1");
            e.Handled = true;
        }
    }

    private void OnExportClick(object sender, RoutedEventArgs e)
    {
        if (ExportButton.ContextMenu is not { } menu) return;
        menu.PlacementTarget = ExportButton;
        menu.Placement = PlacementMode.Bottom;
        menu.DataContext = DataContext;
        menu.IsOpen = true;
    }

    private void OnClosing(object? sender, CancelEventArgs e)
    {
        var bounds = WindowState == WindowState.Normal ? new Rect(Left, Top, Width, Height) : RestoreBounds;
        Vm?.OnClosing(bounds.Width, bounds.Height, WindowState == WindowState.Maximized);
    }
}
