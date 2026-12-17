using System.Windows;

namespace LLMKiyas.Views;

/// <summary>Kullanıcıdan tek satırlık metin isteyen basit pencere.</summary>
public partial class InputDialog : Window
{
    public InputDialog(string question, string initialValue)
    {
        InitializeComponent();
        ThemeMode = Application.Current.ThemeMode;
        Helpers.LocalizationSource.ApplyTo(this);
        QuestionText.Text = question;
        ValueBox.Text = initialValue;
        Loaded += (_, _) =>
        {
            ValueBox.Focus();
            ValueBox.SelectAll();
        };
    }

    public string Value => ValueBox.Text;

    private void OnOkClick(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(ValueBox.Text))
        {
            ValueBox.Focus();
            return;
        }
        DialogResult = true;
    }
}
