using System.Windows;
using System.Windows.Controls;

namespace LLMKiyas.Helpers;

/// <summary>Metin eklendikçe TextBox'ı en alta kaydırır (kullanıcı yukarı kaydırdıysa rahatsız etmez).</summary>
public static class AutoScrollBehavior
{
    public static readonly DependencyProperty IsEnabledProperty = DependencyProperty.RegisterAttached(
        "IsEnabled", typeof(bool), typeof(AutoScrollBehavior), new PropertyMetadata(false, OnChanged));

    public static bool GetIsEnabled(DependencyObject d) => (bool)d.GetValue(IsEnabledProperty);
    public static void SetIsEnabled(DependencyObject d, bool value) => d.SetValue(IsEnabledProperty, value);

    private static void OnChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not TextBox box) return;
        box.TextChanged -= OnTextChanged;
        if (e.NewValue is true) box.TextChanged += OnTextChanged;
    }

    private static void OnTextChanged(object sender, TextChangedEventArgs e)
    {
        var box = (TextBox)sender;
        // Kullanıcı en alttaysa (veya metin yeni başladıysa) takip et.
        var nearBottom = box.VerticalOffset + box.ViewportHeight >= box.ExtentHeight - 40;
        if (nearBottom || box.Text.Length < 2) box.ScrollToEnd();
    }
}

/// <summary>PasswordBox.Password özelliğini bağlanabilir (binding) hâle getirir.</summary>
public static class PasswordBoxHelper
{
    public static readonly DependencyProperty BoundPasswordProperty = DependencyProperty.RegisterAttached(
        "BoundPassword", typeof(string), typeof(PasswordBoxHelper),
        // Varsayılan değer bilerek null: bağlanan ilk değer boş metin ("") olsa bile değişiklik geri çağrısı çalışır
        // ve PasswordChanged olayı dinlenmeye başlar. Varsayılan "" olsaydı, kayıtlı anahtar yokken geri çağrı hiç
        // çalışmaz, kutuya yazılan anahtar ViewModel'e hiç ulaşmazdı.
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, OnBoundPasswordChanged));

    private static readonly DependencyProperty IsUpdatingProperty = DependencyProperty.RegisterAttached(
        "IsUpdating", typeof(bool), typeof(PasswordBoxHelper));

    public static string? GetBoundPassword(DependencyObject d) => (string?)d.GetValue(BoundPasswordProperty);
    public static void SetBoundPassword(DependencyObject d, string value) => d.SetValue(BoundPasswordProperty, value);

    private static void OnBoundPasswordChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not PasswordBox box) return;
        box.PasswordChanged -= OnPasswordChanged;
        if (!(bool)box.GetValue(IsUpdatingProperty) && box.Password != (e.NewValue as string ?? ""))
            box.Password = e.NewValue as string ?? "";
        box.PasswordChanged += OnPasswordChanged;
    }

    private static void OnPasswordChanged(object sender, RoutedEventArgs e)
    {
        var box = (PasswordBox)sender;
        box.SetValue(IsUpdatingProperty, true);
        SetBoundPassword(box, box.Password);
        box.SetValue(IsUpdatingProperty, false);
    }
}
