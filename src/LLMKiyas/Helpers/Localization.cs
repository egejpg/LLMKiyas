using System.ComponentModel;
using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Markup;
using LLMKiyas.Core.Localization;
using LLMKiyas.Core.Providers;

namespace LLMKiyas.Helpers;

/// <summary>
/// XAML'in çevirilere bağlanabilmesi için tekil kaynak. Dil değişince "Item[]" bildirimi yayınlanır,
/// böylece <c>{l:Tr Anahtar}</c> ile bağlanan tüm metinler uygulama yeniden başlatılmadan güncellenir.
/// </summary>
public sealed class LocalizationSource : INotifyPropertyChanged
{
    public static LocalizationSource Instance { get; } = new();

    private LocalizationSource()
    {
        Loc.LanguageChanged += (_, _) =>
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(Binding.IndexerName));
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Language)));
        };
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public string this[string key] => Loc.T(key);

    /// <summary>Etkin dil; dile bağlı dönüştürücülerin yeniden çalışması için bağlanılabilir.</summary>
    public AppLanguage Language => Loc.Language;

    /// <summary>Bir pencerenin sayı/tarih biçimlerini (ör. tablolardaki ondalık ayırıcı) etkin dile ayarlar.</summary>
    public static void ApplyTo(FrameworkElement element) =>
        element.Language = XmlLanguage.GetLanguage(Loc.Culture.IetfLanguageTag);
}

/// <summary>
/// Çeviri işaretleme uzantısı. Kullanım: <c>Text="{l:Tr Main.Send}"</c>.
/// </summary>
[MarkupExtensionReturnType(typeof(object))]
public sealed class TrExtension : MarkupExtension
{
    public TrExtension() { }

    public TrExtension(string key) => Key = key;

    [ConstructorArgument("key")]
    public string Key { get; set; } = "";

    public override object ProvideValue(IServiceProvider serviceProvider)
    {
        var binding = new Binding($"[{Key}]")
        {
            Source = LocalizationSource.Instance,
            Mode = BindingMode.OneWay,
        };
        return binding.ProvideValue(serviceProvider);
    }
}

/// <summary>
/// [ProviderInfo, dil] → sağlayıcının etkin dildeki adı. Dil değişince açılır listelerdeki
/// "Ollama (yerel)" / "Ollama (local)" gibi adların da güncellenmesini sağlar.
/// </summary>
public sealed class ProviderNameConverter : IMultiValueConverter
{
    public static readonly ProviderNameConverter Instance = new();

    public object Convert(object[] values, Type targetType, object? parameter, CultureInfo culture) =>
        values.Length > 0 && values[0] is ProviderInfo info ? info.DisplayName : "";

    public object[] ConvertBack(object? value, Type[] targetTypes, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
