using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace LLMKiyas.Helpers;

/// <summary>true → Visible, false → Collapsed. ConverterParameter="Invert" ile tersine çevrilir.</summary>
public sealed class BoolToVisibilityConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var b = value is true;
        if (parameter is "Invert") b = !b;
        return b ? Visibility.Visible : Visibility.Collapsed;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

/// <summary>Boş olmayan metin → Visible.</summary>
public sealed class StringToVisibilityConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        string.IsNullOrWhiteSpace(value as string) ? Visibility.Collapsed : Visibility.Visible;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

/// <summary>null olmayan nesne → Visible (ConverterParameter="Invert" ile tersi).</summary>
public sealed class NullToVisibilityConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var visible = value is not null;
        if (parameter is "Invert") visible = !visible;
        return visible ? Visibility.Visible : Visibility.Collapsed;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

/// <summary>Bool değeri tersine çevirir.</summary>
public sealed class InverseBoolConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) => value is not true;
    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => value is not true;
}

/// <summary>Metin boşsa Visible (yer tutucu yazılar için).</summary>
public sealed class EmptyStringToVisibilityConverter : IValueConverter
{
    public static readonly EmptyStringToVisibilityConverter Instance = new();

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        string.IsNullOrEmpty(value as string) ? Visibility.Visible : Visibility.Collapsed;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

/// <summary>[metin, meşgul] → metin boş ve meşgul değilse Visible.</summary>
public sealed class EmptyAndIdleToVisibilityConverter : IMultiValueConverter
{
    public static readonly EmptyAndIdleToVisibilityConverter Instance = new();

    public object Convert(object[] values, Type targetType, object? parameter, CultureInfo culture) =>
        values.Length >= 2 && string.IsNullOrEmpty(values[0] as string) && values[1] is false
            ? Visibility.Visible
            : Visibility.Collapsed;

    public object[] ConvertBack(object? value, Type[] targetTypes, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

/// <summary>null değilse true.</summary>
public sealed class NotNullToBoolConverter : IValueConverter
{
    public static readonly NotNullToBoolConverter Instance = new();

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) => value is not null;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

/// <summary>Geçmiş ekranında bir sonucun ölçümlerini tek satır metne çevirir.</summary>
public sealed class ResultMetricsTextConverter : IValueConverter
{
    public static readonly ResultMetricsTextConverter Instance = new();

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is not LLMKiyas.Core.Comparison.ResultRecord r) return "";
        return $"İlk token {LLMKiyas.Core.Export.ComparisonExporter.FormatMs(r.TtftMs)} · " +
               $"Toplam {LLMKiyas.Core.Export.ComparisonExporter.FormatMs(r.TotalMs)} · " +
               $"{LLMKiyas.Core.Export.ComparisonExporter.FormatTokens(r.InputTokens, r.TokensEstimated)} → " +
               $"{LLMKiyas.Core.Export.ComparisonExporter.FormatTokens(r.OutputTokens, r.TokensEstimated)} token · " +
               $"{LLMKiyas.Core.Export.ComparisonExporter.FormatTps(r.TokensPerSecond)} · " +
               $"{(r.CostUsd is null ? "Fiyat yok" : LLMKiyas.Core.Export.ComparisonExporter.FormatCost(r.CostUsd))}";
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
