using System.Collections;
using System.Globalization;
using System.Reflection;
using System.Windows;
using System.Windows.Media;

namespace DarkUI.WPF.Tests.Infrastructure;

/// <summary>
/// Reads the palette of the active theme into text: every colour, opacity, flag and brush that the theme dictionaries define, and the
/// resource key that each brush reads its colour from.
/// </summary>
internal static class PaletteSnapshot
{
    private static readonly PropertyInfo? s_resourceKey = Type.GetType("System.Windows.ResourceReferenceExpression, PresentationFramework")
        ?.GetProperty("ResourceKey", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);

    /// <summary>
    /// Reads the theme dictionaries that <see cref="ThemeManager.Apply(Theme)"/> merged after the DarkUI styles. Run it on the dispatcher
    /// thread of <see cref="DarkUiTestHost"/>.
    /// </summary>
    /// <returns>The lines of the palette by key, such as <c>Color_Text</c> to <c>#FFDCDCDC</c>.</returns>
    public static SortedDictionary<string, string> Capture()
    {
        var lines = new SortedDictionary<string, string>(StringComparer.Ordinal);

        // The first merged dictionary is Generic.xaml, which holds the styles. Everything after it is a palette of the active theme.
        foreach (ResourceDictionary palette in Application.Current.Resources.MergedDictionaries.Skip(1))
            Collect(palette, lines);

        return lines;
    }

    /// <summary>Gets the name of the resource key that a <c>DynamicResource</c> or <c>StaticResource</c> reference names, or <see langword="null"/>.</summary>
    public static string? ReadBinding(DependencyObject target, DependencyProperty property)
    {
        object local = target.ReadLocalValue(property);

        if (local is not Expression expression || s_resourceKey is null)
            return null;

        return FormatKey(s_resourceKey.GetValue(expression));
    }

    private static void Collect(ResourceDictionary dictionary, SortedDictionary<string, string> lines)
    {
        foreach (ResourceDictionary merged in dictionary.MergedDictionaries)
            Collect(merged, lines);

        foreach (DictionaryEntry entry in dictionary)
        {
            // The value is looked up the way WPF resolves it, so a key that two merged dictionaries define reads as the one that wins.
            string? line = Describe(Application.Current.TryFindResource(entry.Key));

            // The Metric_ keys are sizes, not palette: a style file that merges Metrics.xaml into the palettes must not change the snapshot.
            if (line is not null && !(entry.Key is string name && name.StartsWith("Metric_", StringComparison.Ordinal)))
                lines[FormatKey(entry.Key)] = line;
        }
    }

    private static string? Describe(object? value)
    {
        switch (value)
        {
            case Color color:
                return "color " + FormatColor(color);

            case SolidColorBrush brush:
                return DescribeBrush(brush);

            case double number:
                return "number " + number.ToString("R", CultureInfo.InvariantCulture);

            case bool flag:
                return "flag " + (flag ? "true" : "false");

            default:
                return null;
        }
    }

    private static string DescribeBrush(SolidColorBrush brush)
    {
        string? source = ReadBinding(brush, SolidColorBrush.ColorProperty);
        string opacity = brush.Opacity == 1.0 ? string.Empty : " opacity " + brush.Opacity.ToString("R", CultureInfo.InvariantCulture);
        string opacityBinding = ReadBinding(brush, Brush.OpacityProperty) is { } key ? " opacity-from " + key : string.Empty;

        return source is null
            ? $"brush {FormatColor(brush.Color)}{opacity}{opacityBinding}"
            : $"brush <- {source} {FormatColor(brush.Color)}{opacity}{opacityBinding}";
    }

    private static string FormatColor(Color color)
        => $"#{color.A:X2}{color.R:X2}{color.G:X2}{color.B:X2}";

    internal static string FormatKey(object? key)
        => key switch
        {
            null => "<null>",
            string text => text,
            ComponentResourceKey component => $"[{component.TypeInTargetAssembly?.Name}.{component.ResourceId}]",
            Type type => $"[type {type.Name}]",
            _ => $"[{key.GetType().Name} {key}]"
        };
}
