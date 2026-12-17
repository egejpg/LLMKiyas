using System.Globalization;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Markup;
using System.Windows.Threading;
using LLMKiyas.Core.Localization;
using LLMKiyas.Core.Storage;
using LLMKiyas.Services;
using LLMKiyas.ViewModels;
using LLMKiyas.Views;

namespace LLMKiyas;

public partial class App : Application
{
    public static AppServices Services { get; private set; } = null!;

    protected override void OnStartup(StartupEventArgs e)
    {
        // Ayarlar okunana kadar Windows'un diline göre başla (başlatma hata mesajı da doğru dilde çıksın).
        Loc.Language = Loc.DetectSystemLanguage();
        Loc.ApplyCulture();

        DispatcherUnhandledException += OnDispatcherUnhandledException;
        TaskScheduler.UnobservedTaskException += (_, args) =>
        {
            Logger.Log("Gözlemlenmeyen görev hatası", args.Exception);
            args.SetObserved();
        };
        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
            Logger.Log("Kritik hata", args.ExceptionObject as Exception);

        base.OnStartup(e);

        try
        {
            Services = new AppServices();
        }
        catch (Exception ex)
        {
            Logger.Log("Başlatma hatası", ex);
            MessageBox.Show(Loc.T("App.StartFailed", ex.Message, AppPaths.DataDirectory),
                "LLM Kıyas", MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown(1);
            return;
        }

        // Arayüz dili: kayıtlıysa o, değilse (ilk açılış) Windows'un dili. Sayı/tarih biçimleri de bu dile uyar.
        var settings = Services.Settings;
        if (settings.Language is null)
        {
            settings.Language = Loc.DetectSystemLanguage();
            Services.SaveSettings();
        }
        Loc.Language = settings.Language.Value;
        Loc.ApplyCulture();

        // Sıra önemli: önce Fluent teması + palet, sonra Fluent stillerine dayanan kendi stillerimiz.
        ThemeService.Apply(Services.Settings.Theme);
        Resources.MergedDictionaries.Add(new ResourceDictionary
        {
            Source = new Uri("pack://application:,,,/LLMKiyas;component/Themes/Styles.xaml"),
        });

        if (Services.Secrets.LastLoadFailed)
        {
            MessageBox.Show(
                Loc.T("App.SecretsUnreadable"),
                "LLM Kıyas", MessageBoxButton.OK, MessageBoxImage.Warning);
        }

        var window = new MainWindow { DataContext = new MainViewModel(Services) };
        MainWindow = window;
        window.Show();
    }

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        Logger.Log("Arayüz hatası", e.Exception);
        MessageBox.Show(
            Loc.T("App.UnexpectedError", e.Exception.Message, AppPaths.ErrorLog),
            "LLM Kıyas", MessageBoxButton.OK, MessageBoxImage.Warning);
        e.Handled = true;
    }
}
