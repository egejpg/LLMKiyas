using System.Windows;
using System.Windows.Controls;
using LLMKiyas.ViewModels;

namespace LLMKiyas.Views;

public partial class SettingsWindow : Window
{
    public SettingsWindow()
    {
        InitializeComponent();
        ThemeMode = Application.Current.ThemeMode;
        Helpers.LocalizationSource.ApplyTo(this);
    }

    private void OnSaveClick(object sender, RoutedEventArgs e)
    {
        // Odaktaki metin kutusunun ve tablodaki düzenlenen hücrenin değeri modele yazılsın.
        foreach (var grid in FindChildren<DataGrid>(this))
        {
            grid.CommitEdit(DataGridEditingUnit.Cell, true);
            grid.CommitEdit(DataGridEditingUnit.Row, true);
        }
        if (System.Windows.Input.Keyboard.FocusedElement is TextBox box)
            box.GetBindingExpression(TextBox.TextProperty)?.UpdateSource();

        if (DataContext is SettingsViewModel vm && vm.Save())
            DialogResult = true;
    }

    private static IEnumerable<T> FindChildren<T>(DependencyObject parent) where T : DependencyObject
    {
        foreach (var child in LogicalTreeHelper.GetChildren(parent).OfType<DependencyObject>())
        {
            if (child is T t) yield return t;
            foreach (var nested in FindChildren<T>(child)) yield return nested;
        }
    }
}
