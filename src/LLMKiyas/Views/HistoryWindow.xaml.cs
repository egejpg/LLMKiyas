using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using LLMKiyas.ViewModels;

namespace LLMKiyas.Views;

public partial class HistoryWindow : Window
{
    public HistoryWindow()
    {
        InitializeComponent();
        ThemeMode = Application.Current.ThemeMode;
        Helpers.LocalizationSource.ApplyTo(this);
        Loaded += (_, _) => SearchBox.Focus();
        DataContextChanged += (_, e) =>
        {
            if (e.NewValue is HistoryViewModel vm) vm.CloseRequested += (_, _) => Close();
        };
        PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape) Close();
            else if (e.Key == Key.Delete && Keyboard.FocusedElement is not TextBox &&
                     DataContext is HistoryViewModel vm && vm.DeleteCommand.CanExecute(null))
            {
                vm.DeleteCommand.Execute(null);
                e.Handled = true;
            }
        };
    }

    private void OnItemDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (DataContext is HistoryViewModel vm && vm.LoadCommand.CanExecute(null))
            vm.LoadCommand.Execute(null);
    }

    private void OnExportAllClick(object sender, RoutedEventArgs e) => OpenMenu(ExportAllButton);
    private void OnExportOneClick(object sender, RoutedEventArgs e) => OpenMenu(ExportOneButton);

    private void OpenMenu(Button button)
    {
        if (button.ContextMenu is not { } menu) return;
        menu.PlacementTarget = button;
        menu.Placement = PlacementMode.Bottom;
        menu.DataContext = DataContext;
        menu.IsOpen = true;
    }
}
