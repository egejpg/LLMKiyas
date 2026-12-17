using System.Globalization;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Markup;
using System.Windows.Threading;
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
        // Sayı/tarih biçimleri Türkçe olsun (0,7 gibi).
        var tr = CultureInfo.GetCultureInfo("tr-TR");
        CultureInfo.DefaultThreadCurrentCulture = tr;
        CultureInfo.DefaultThreadCurrentUICulture = tr;
        var language = XmlLanguage.GetLanguage(tr.IetfLanguageTag);
        FrameworkElement.LanguageProperty.OverrideMetadata(typeof(FrameworkElement), new FrameworkPropertyMetadata(language));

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
            MessageBox.Show($"Uygulama başlatılamadı:\n{ex.Message}\n\nVeri klasörü: {AppPaths.DataDirectory}",
                "LLM Kıyas", MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown(1);
            return;
        }

        // Sıra önemli: önce Fluent teması + palet, sonra Fluent stillerine dayanan kendi stillerimiz.
        ThemeService.Apply(Services.Settings.Theme);
        Resources.MergedDictionaries.Add(new ResourceDictionary
        {
            Source = new Uri("pack://application:,,,/LLMKiyas;component/Themes/Styles.xaml"),
        });

        if (Services.Secrets.LastLoadFailed)
        {
            MessageBox.Show(
                "Kayıtlı API anahtarları çözülemedi (dosya başka bir Windows kullanıcısına ait veya bozuk). " +
                "Lütfen anahtarları Ayarlar penceresinden yeniden girin.",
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
            $"Beklenmeyen bir hata oluştu, ancak uygulama çalışmaya devam ediyor.\n\n{e.Exception.Message}\n\n" +
            $"Ayrıntılar: {AppPaths.ErrorLog}",
            "LLM Kıyas", MessageBoxButton.OK, MessageBoxImage.Warning);
        e.Handled = true;
    }
}
