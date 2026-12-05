using System.Collections;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text.Json;
using System.Windows;
using System.Windows.Media;

namespace DarkUI.WPF.Tests.Infrastructure;

/// <summary>
/// Reads the palette of the active theme into text: every colour, opacity, flag and brush that <see cref="ThemeManager"/> applied, for the
/// keys of the committed snapshot, and the resource key that each brush reads its colour from.
/// </summary>
/// <remarks>
/// The code-built dictionary has more keys than the snapshot (the tokens) and its frozen brushes hold no binding, so the snapshot decides
/// which keys are read and which colour key a brush is said to read; the values are always those of the applied dictionary. A new key is
/// therefore not picked up by regenerating the golden: it needs its own test.
/// </remarks>
internal static class PaletteSnapshot
{
    private static readonly PropertyInfo? s_resourceKey = Type.GetType("System.Windows.ResourceReferenceExpression, PresentationFramework")
        ?.GetProperty("ResourceKey", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);

    /// <summary>
    /// Reads the theme dictionaries that <see cref="ThemeManager.Apply(Theme)"/> merged after the DarkUI styles, for the keys that the
    /// committed snapshot holds for the active theme. Run it on the dispatcher thread of <see cref="DarkUiTestHost"/>.
    /// </summary>
    /// <returns>The lines of the palette by key, such as <c>Color_Text</c> to <c>#FFDCDCDC</c>.</returns>
    public static SortedDictionary<string, string> Capture()
    {
        var applied = CaptureApplied();
        var lines = new SortedDictionary<string, string>(StringComparer.Ordinal);

        foreach ((string key, string expected) in ReadSnapshot(Defaults.CurrentTheme))
        {
            if (!applied.TryGetValue(key, out string? line))
                continue;

            // A frozen brush holds no binding: the snapshot names the colour key that the brush stood for.
            const string Arrow = "brush <- ";

            if (line.StartsWith("brush #", StringComparison.Ordinal) && expected.StartsWith(Arrow, StringComparison.Ordinal))
                line = Arrow + expected[Arrow.Length..].Split(' ')[0] + " " + line["brush ".Length..];

            lines[key] = line;
        }

        return lines;
    }

    /// <summary>Reads every entry that <see cref="ThemeManager.Apply(Theme)"/> merged after the DarkUI styles, whatever the snapshot holds.</summary>
    public static SortedDictionary<string, string> CaptureApplied()
    {
        var lines = new SortedDictionary<string, string>(StringComparer.Ordinal);

        // The first merged dictionary is Generic.xaml, which holds the styles. Everything after it is a palette of the active theme.
        foreach (ResourceDictionary palette in Application.Current.Resources.MergedDictionaries.Skip(1))
            Collect(palette, lines);

        return lines;
    }

    /// <summary>Reads the committed snapshot of a theme: its keys and lines.</summary>
    public static SortedDictionary<string, string> ReadSnapshot(Theme theme)
    {
        using var document = JsonDocument.Parse(File.ReadAllText(Path.Combine(RepoPaths.Goldens, "palette-values.json")));
        var lines = new SortedDictionary<string, string>(StringComparer.Ordinal);

        foreach (var property in document.RootElement.GetProperty(theme.ToString()).EnumerateObject())
            lines[property.Name] = property.Value.GetString() ?? string.Empty;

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
