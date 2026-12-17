using System.Diagnostics;
using System.Windows;
using LLMKiyas.Core.Localization;
using LLMKiyas.Views;
using Microsoft.Win32;

namespace LLMKiyas.Services;

/// <summary>Mesaj kutuları, dosya kaydetme ve metin girişi pencereleri.</summary>
public static class Dialogs
{
    private const string Title = "LLM Kıyas";

    private static Window? Owner =>
        Application.Current?.Windows.OfType<Window>().FirstOrDefault(w => w.IsActive) ?? Application.Current?.MainWindow;

    public static void Info(string message) =>
        Show(message, MessageBoxButton.OK, MessageBoxImage.Information);

    public static void Error(string message) =>
        Show(message, MessageBoxButton.OK, MessageBoxImage.Error);

    public static bool Confirm(string message) =>
        Show(message, MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes;

    private static MessageBoxResult Show(string message, MessageBoxButton buttons, MessageBoxImage image) =>
        Owner is { } owner
            ? MessageBox.Show(owner, message, Title, buttons, image)
            : MessageBox.Show(message, Title, buttons, image);

    /// <summary>Kaydetme penceresi açar; iptal edilirse null döner.</summary>
    public static string? SaveFile(string filter, string defaultFileName)
    {
        var dialog = new SaveFileDialog
        {
            Filter = filter,
            FileName = defaultFileName,
            AddExtension = true,
            OverwritePrompt = true,
            InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
        };
        return dialog.ShowDialog(Owner) == true ? dialog.FileName : null;
    }

    /// <summary>Kullanıcıdan kısa bir metin ister; iptal edilirse null döner.</summary>
    public static string? AskText(string question, string initialValue = "")
    {
        var dialog = new InputDialog(question, initialValue) { Owner = Owner };
        return dialog.ShowDialog() == true ? dialog.Value : null;
    }

    /// <summary>Bir web sayfasını veya dosyayı varsayılan uygulamayla açar.</summary>
    public static void OpenUrl(string url)
    {
        try
        {
            Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            Error(Loc.T("Common.OpenFailed", url, ex.Message));
        }
    }
}
