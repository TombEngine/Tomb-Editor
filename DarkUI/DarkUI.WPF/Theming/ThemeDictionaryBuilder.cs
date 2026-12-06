using System;
using System.Collections.Generic;
using System.Reflection;
using System.Windows;
using System.Windows.Media;
using AvalonDock.Themes.VS2013.Themes;

namespace DarkUI.WPF.Theming;

/// <summary>
/// Builds the palette of a theme as one detached <see cref="ResourceDictionary"/>: a <c>Color_*</c> colour and a frozen <c>Brush_*</c> brush
/// for every token, every old key as a second key on the same instance as its token, and the resources that no token reproduces. The
/// dictionary is swapped in with one replace of a merged dictionary, so a brush never has to follow a colour at run time (review 1, B1).
/// </summary>
public static class ThemeDictionaryBuilder
{
    private const string ComponentKeyPrefix = "[ResourceKeys.";
    private const string ColorPrefix = "Color_";
    private const string BrushPrefix = "Brush_";
    private const string LegacyPrefix = "Legacy_";
    private const string ClassicFontFamilyName = "Tahoma";

    /// <summary>The key of the number that holds the strength of a popup drop shadow: the alpha of <c>Color_Shadow</c> as a fraction, to two decimals.</summary>
    public const string ShadowOpacityKey = "Opacity_Shadow";

    /// <summary>The key of the <see cref="TextRenderingMode"/> that the root styles (windows, popups, context menus, tool tips) set as <c>TextOptions.TextRenderingMode</c>.</summary>
    public const string TextRenderingModeKey = "Text_RenderingMode";

    /// <summary>The key of the <see cref="TextFormattingMode"/> that the root styles set as <c>TextOptions.TextFormattingMode</c>.</summary>
    public const string TextFormattingModeKey = "Text_FormattingMode";

    /// <summary>The key of the <see cref="FontFamily"/> that the root styles set as <c>FontFamily</c>: Tahoma on Classic, the system message font on the other themes.</summary>
    public const string TextFontFamilyKey = "Text_FontFamily";

    /// <summary>
    /// Builds the palette of a theme from the embedded token table. On Dark the DarkUI brightness option is applied, as the code-behind of
    /// <c>DarkColors.xaml</c> applied it.
    /// </summary>
    public static ResourceDictionary Build(Theme theme)
        => Build(theme, TokenTable.Instance, theme == Theme.Dark && DarkBrightness.IsActive);

    /// <summary>Builds the palette of a theme from a token table.</summary>
    /// <param name="theme">The theme.</param>
    /// <param name="table">The tokens, aliases and compat entries.</param>
    /// <param name="applyBrightness">Whether the DarkUI brightness option moves the Dark colours; ignored on the other themes.</param>
    public static ResourceDictionary Build(Theme theme, TokenTable table, bool applyBrightness)
    {
        var values = new Dictionary<string, Color>(ThemeDefinition.FromBuiltIn(theme, table).Colors, StringComparer.Ordinal);
        bool brightness = applyBrightness && theme == Theme.Dark;

        if (brightness)
            DarkBrightness.Apply(values, table);

        return BuildDictionary(theme, values, table, brightness, ThemeDefinition.GetBuiltInTextRendering(theme));
    }

    /// <summary>Builds the palette of a theme definition from the embedded token table.</summary>
    public static ResourceDictionary Build(ThemeDefinition definition)
        => Build(definition, TokenTable.Instance);

    /// <summary>
    /// Builds the palette of a theme definition: the colours of the definition, and the old keys, numbers and flags of its base built-in theme.
    /// A token that the definition lacks takes the value of the base theme.
    /// </summary>
    /// <param name="definition">The definition.</param>
    /// <param name="table">The tokens, aliases and compat entries.</param>
    public static ResourceDictionary Build(ThemeDefinition definition, TokenTable table)
    {
        ArgumentNullException.ThrowIfNull(definition);
        ArgumentNullException.ThrowIfNull(table);

        var values = new Dictionary<string, Color>(StringComparer.Ordinal);

        foreach (var token in table.Tokens)
            values[token.Name] = definition.Colors.TryGetValue(token.Name, out var color) ? color : token.Values[definition.BaseTheme];

        foreach (var token in table.LegacyTokens)
            values[token.Name] = definition.Colors.TryGetValue(token.Name, out var color) ? color : token.Values[definition.BaseTheme];

        return BuildDictionary(definition.BaseTheme, values, table, false, definition.TextRendering);
    }

    private static ResourceDictionary BuildDictionary(Theme theme, Dictionary<string, Color> values, TokenTable table, bool brightness, ThemeTextRendering textRendering)
    {
        var dictionary = new ResourceDictionary();
        var brushes = new Dictionary<string, SolidColorBrush>(StringComparer.Ordinal);

        foreach ((string name, var color) in values)
        {
            var brush = new SolidColorBrush(color);

            brush.Freeze();
            brushes[name] = brush;

            Define(dictionary, name, color);
            Define(dictionary, BrushKey(name), brush);
        }

        var overridden = new Dictionary<string, CompatEntry>(StringComparer.Ordinal);

        foreach (var entry in table.Compat)
        {
            if (entry.Values.ContainsKey(theme))
                overridden[entry.Key] = entry;
        }

        foreach (var alias in table.Aliases)
        {
            if (overridden.ContainsKey(alias.Key))
                continue;

            var color = values[alias.Target];

            if (alias.Key.StartsWith(ColorPrefix, StringComparison.Ordinal))
                Define(dictionary, alias.Key, color);
            else if (alias.Key.StartsWith("Opacity_", StringComparison.Ordinal) || alias.Key.StartsWith("DropShadow_", StringComparison.Ordinal))
                Define(dictionary, alias.Key, color.A / 255.0);
            else
                Define(dictionary, alias.Key, brushes[alias.Target]);
        }

        foreach (var entry in overridden.Values)
            Define(dictionary, entry.Key, CreateCompat(entry, entry.Values[theme]));

        // DropShadowEffect ignores the alpha of its Color, so the popups read the strength of the shadow from this number.
        Define(dictionary, ShadowOpacityKey, Math.Round(values["Color_Shadow"].A / 255.0, 2));

        // The root styles read these with DynamicResource, so a runtime theme switch restores the defaults of the next theme.
        Define(dictionary, TextRenderingModeKey, textRendering.ToRenderingMode());
        Define(dictionary, TextFormattingModeKey, textRendering.ToFormattingMode());
        Define(dictionary, TextFontFamilyKey, theme == Theme.WinRoomEdit ? new FontFamily(ClassicFontFamilyName) : SystemFonts.MessageFontFamily);

        if (brightness)
            Define(dictionary, "Opacity_Icon", DarkBrightness.IconOpacity, true);

        return dictionary;
    }

    /// <summary>Gets the key of the brush that goes with a token, such as <c>Brush_Surface</c> for <c>Color_Surface</c>.</summary>
    public static string BrushKey(string tokenName)
    {
        if (tokenName.StartsWith(LegacyPrefix, StringComparison.Ordinal))
            return LegacyPrefix + BrushKey(tokenName[LegacyPrefix.Length..]);

        return tokenName.StartsWith(ColorPrefix, StringComparison.Ordinal)
            ? BrushPrefix + tokenName[ColorPrefix.Length..]
            : BrushPrefix + tokenName;
    }

    private static object CreateCompat(CompatEntry entry, CompatValue value)
    {
        switch (entry.Kind)
        {
            case CompatKind.Color:
                return value.Color;

            case CompatKind.Brush:
                var brush = new SolidColorBrush(value.Color) { Opacity = value.Opacity };

                brush.Freeze();

                return brush;

            case CompatKind.Number:
                return value.Number;

            default:
                return value.Flag;
        }
    }

    private static void Define(ResourceDictionary dictionary, string key, object value, bool replace = false)
    {
        object resourceKey = ParseKey(key);

        if (!replace && dictionary.Contains(resourceKey))
            throw new InvalidOperationException($"The key {key} is defined twice in the palette.");

        dictionary[resourceKey] = value;
    }

    private static object ParseKey(string key)
    {
        if (!key.StartsWith(ComponentKeyPrefix, StringComparison.Ordinal))
            return key;

        string id = key[ComponentKeyPrefix.Length..^1];

        return typeof(ResourceKeys).GetProperty(id, BindingFlags.Public | BindingFlags.Static)?.GetValue(null)
            ?? new ComponentResourceKey(typeof(ResourceKeys), id);
    }
}
