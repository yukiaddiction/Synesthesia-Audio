using System;
using System.Globalization;
using Microsoft.Maui.Controls;

namespace Synesthesia_Audio.Converters;

public sealed class InvertedBoolConverter : IValueConverter
{
    public static readonly InvertedBoolConverter Instance = new();

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is bool b) return !b;
        return true;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        Binding.DoNothing;
}

public sealed class EmptyStringToTrueConverter : IValueConverter
{
    public static readonly EmptyStringToTrueConverter Instance = new();

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        string.IsNullOrWhiteSpace(value as string);

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        Binding.DoNothing;
}

public sealed class EmptyStringToFalseConverter : IValueConverter
{
    public static readonly EmptyStringToFalseConverter Instance = new();

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        !string.IsNullOrWhiteSpace(value as string);

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        Binding.DoNothing;
}

public sealed class NotNullToTrueConverter : IValueConverter
{
    public static readonly NotNullToTrueConverter Instance = new();

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value != null;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        Binding.DoNothing;
}

public sealed class NotNullToFalseConverter : IValueConverter
{
    public static readonly NotNullToFalseConverter Instance = new();

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value == null;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        Binding.DoNothing;
}

public sealed class PlayPauseTextConverter : IValueConverter
{
    public static readonly PlayPauseTextConverter Instance = new();

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is bool isPlaying && isPlaying ? "\u23F8" : "\u25B6";

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        Binding.DoNothing;
}

/// <summary>
/// Avoids decoding full-size artwork for small surfaces; falls back to the original until a thumbnail exists.
/// </summary>
public sealed class CoverThumbnailConverter : IValueConverter
{
    public static readonly CoverThumbnailConverter Card = new() { Edge = Synesthesia_Audio.Core.CoverThumbnails.CardEdge };
    public static readonly CoverThumbnailConverter Small = new() { Edge = Synesthesia_Audio.Core.CoverThumbnails.SmallEdge };

    public int Edge { get; init; } = Synesthesia_Audio.Core.CoverThumbnails.CardEdge;

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is not string path || string.IsNullOrWhiteSpace(path)) return value;

        if (path.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
            path.StartsWith("https://", StringComparison.OrdinalIgnoreCase)) return path;

        var thumbnail = Synesthesia_Audio.Core.CoverThumbnails.For(path, Edge);
        return File.Exists(thumbnail) ? thumbnail : path;
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        Binding.DoNothing;
}

public sealed class BoolToArrowConverter : IValueConverter
{
    public static readonly BoolToArrowConverter Instance = new();

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is bool expanded && expanded ? "▼" : "▶";

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        Binding.DoNothing;
}

/// <summary>
/// Compares two folder or file paths (normalizing slashes) for active-work / playing-track indicators.
/// </summary>
public sealed class FolderPathMatchConverter : IMultiValueConverter
{
    public static readonly FolderPathMatchConverter Instance = new();

    public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
    {
        if (values.Length < 2 || values[0] is not string first || values[1] is not string second)
            return false;

        if (string.IsNullOrEmpty(first) || string.IsNullOrEmpty(second))
            return false;

        var normFirst = first.Replace('\\', '/').TrimEnd('/');
        var normSecond = second.Replace('\\', '/').TrimEnd('/');
        return string.Equals(normFirst, normSecond, StringComparison.OrdinalIgnoreCase);
    }

    public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

/// <summary>Turns the stored "SFW"/"NSFW" codes into the words the shelf uses.</summary>
public sealed class AgeRatingLabelConverter : IValueConverter
{
    public static readonly AgeRatingLabelConverter Instance = new();

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (Synesthesia_Audio.Core.AgeRatings.IsNsfw(value as string)) return "R-18";
        if (Synesthesia_Audio.Core.AgeRatings.IsSfw(value as string)) return "All Age";
        return "Unrated";
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        Binding.DoNothing;
}

/// <summary>
/// Evaluates whether a cover should be hidden behind the Discreet Mode privacy shield.
/// Bindings: [0] ShouldMaskNsfwCovers (bool), [1] ShouldMaskAllCovers (bool), [2] IsNsfw (bool), optional [3] IsRevealed (bool).
/// </summary>
public sealed class DiscreetCoverMaskConverter : IMultiValueConverter
{
    public static readonly DiscreetCoverMaskConverter Instance = new();

    public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
    {
        if (values.Length < 3) return false;
        if (values.Length >= 4 && values[3] is bool revealed && revealed) return false;

        var maskNsfw = values[0] is bool mn && mn;
        var maskAll = values[1] is bool ma && ma;
        var isNsfw = values[2] is bool nsfw && nsfw;

        return maskAll || (maskNsfw && isNsfw);
    }

    public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
