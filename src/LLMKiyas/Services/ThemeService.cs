using System.Windows;
using LLMKiyas.Core.Storage;

namespace LLMKiyas.Services;

/// <summary>Koyu/açık tema geçişi: WPF Fluent temasını ve uygulamanın kendi renk paletini birlikte değiştirir.</summary>
public static class ThemeService
{
    private static ResourceDictionary? _palette;

    public static AppTheme Current { get; private set; } = AppTheme.Dark;

    public static void Apply(AppTheme theme)
    {
        var app = Application.Current;
        if (app is null) return;
        Current = theme;

        var mode = theme == AppTheme.Dark ? ThemeMode.Dark : ThemeMode.Light;
        app.ThemeMode = mode;

        var palette = new ResourceDictionary
        {
            Source = new Uri($"pack://application:,,,/LLMKiyas;component/Themes/{(theme == AppTheme.Dark ? "Dark" : "Light")}.xaml"),
        };
        var dictionaries = app.Resources.MergedDictionaries;
        if (_palette is not null) dictionaries.Remove(_palette);
        dictionaries.Add(palette);
        _palette = palette;

        foreach (Window w in app.Windows)
            w.ThemeMode = mode;
    }
}
