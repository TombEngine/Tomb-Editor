using System.Windows;
using System.Windows.Media;
using DarkUI.WPF.Dictionaries;

namespace DarkUI.WPF.Tests.Infrastructure;

/// <summary>
/// The palette of a theme as the palette XAML files define it, read without <see cref="ThemeManager"/>. It is the parity reference of the
/// code-built dictionary (rework step R3c) and is deleted with the palette files after R3d.
/// </summary>
internal static class ReferencePalette
{
    /// <summary>Loads the palette XAML of a theme. Dark runs the code-behind of <c>DarkColors</c>, so it follows the brightness option.</summary>
    public static ResourceDictionary Load(Theme theme)
        => theme switch
        {
            Theme.Dark => new DarkColors(),
            Theme.Black => new ResourceDictionary { Source = Pack("Dictionaries/BlackColors.xaml") },
            Theme.Light => new ResourceDictionary { Source = Pack("Dictionaries/LightColors.xaml") },
            _ => new ResourceDictionary { Source = Pack("ClassicRoomEdit/ClassicColors.xaml") }
        };

    /// <summary>
    /// Reads every entry of a dictionary, merged dictionaries included, into a canonical text by formatted key: <c>color #AARRGGBB</c>,
    /// <c>brush #AARRGGBB opacity x</c>, <c>number x</c> or <c>flag x</c>. A brush that reads its colour from a key takes the colour of that
    /// key in the same dictionary, so a palette XAML and a code-built dictionary compare by value.
    /// </summary>
    public static SortedDictionary<string, string> Describe(ResourceDictionary dictionary)
    {
        var flat = new Dictionary<string, object?>(StringComparer.Ordinal);

        Flatten(dictionary, flat);

        var result = new SortedDictionary<string, string>(StringComparer.Ordinal);

        foreach ((string key, object? value) in flat)
        {
            string? line = DescribeValue(value, flat);

            if (line is not null)
                result[key] = line;
        }

        return result;
    }

    private static void Flatten(ResourceDictionary dictionary, Dictionary<string, object?> flat)
    {
        foreach (ResourceDictionary merged in dictionary.MergedDictionaries)
            Flatten(merged, flat);

        foreach (System.Collections.DictionaryEntry entry in dictionary)
            flat[PaletteSnapshot.FormatKey(entry.Key)] = entry.Value;
    }

    private static string? DescribeValue(object? value, Dictionary<string, object?> flat)
    {
        switch (value)
        {
            case Color color:
                return "color " + Format(color);

            case SolidColorBrush brush:
                string? source = PaletteSnapshot.ReadBinding(brush, SolidColorBrush.ColorProperty);
                Color resolved = source is not null && flat.TryGetValue(source, out object? target) && target is Color sourceColor ? sourceColor : brush.Color;

                return "brush " + Format(resolved) + (brush.Opacity == 1.0 ? string.Empty : " opacity " + brush.Opacity.ToString("R", System.Globalization.CultureInfo.InvariantCulture));

            case double number:
                return "number " + number.ToString("R", System.Globalization.CultureInfo.InvariantCulture);

            case bool flag:
                return "flag " + (flag ? "true" : "false");

            default:
                return null;
        }
    }

    private static string Format(Color color)
        => $"#{color.A:X2}{color.R:X2}{color.G:X2}{color.B:X2}";

    private static Uri Pack(string relativePath)
        => new($"pack://application:,,,/DarkUI.WPF;component/{relativePath}", UriKind.Absolute);
}
