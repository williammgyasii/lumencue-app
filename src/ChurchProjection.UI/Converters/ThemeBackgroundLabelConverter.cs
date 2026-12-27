using System;
using System.Globalization;
using Avalonia.Data.Converters;
using ChurchProjection.Core.Models.Theme;

namespace ChurchProjection.UI.Converters;

/// <summary>Shows a background type by its Theme Studio label instead of its enum name.</summary>
public sealed class ThemeBackgroundLabelConverter : IValueConverter
{
    public static readonly ThemeBackgroundLabelConverter Instance = new();

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        => value is ThemeBackgroundKind kind ? ThemeBackgroundStudio.Label(kind) : "";

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotSupportedException();
}
