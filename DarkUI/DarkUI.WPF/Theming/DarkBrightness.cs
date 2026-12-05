using System;
using System.Collections.Generic;
using System.Windows.Media;
using DarkUiColors = DarkUI.WPF.Config.Colors;

namespace DarkUI.WPF.Theming;

/// <summary>
/// The DarkUI brightness option (<see cref="DarkUiColors.Brightness"/>) on the Dark theme: it replaces the colour of the tokens that
/// follow one of its colours, the way the code-behind of <c>DarkColors.xaml</c> replaced the old keys.
/// </summary>
internal static class DarkBrightness
{
    /// <summary>Gets a value that says whether the option moves the Dark colours away from the built-in values.</summary>
    public static bool IsActive => DarkUiColors.HasBrightnessChanged;

    /// <summary>The value of <c>Opacity_Icon</c> that goes with the option.</summary>
    public static double IconOpacity => DarkUiColors.Brightness;

    /// <summary>Replaces the colours of the tokens that follow the option. Alpha is kept; composed tokens are recomposed.</summary>
    /// <param name="values">The colour of every token and legacy token by name; changed in place.</param>
    /// <param name="table">The table with the brightness rules.</param>
    public static void Apply(Dictionary<string, Color> values, TokenTable table)
    {
        foreach (var rule in table.BrightnessRules)
        {
            var source = Read(rule.Source);

            foreach (string token in rule.Tokens)
                values[token] = Color.FromArgb(values[token].A, source.R, source.G, source.B);
        }

        foreach (var composition in table.BrightnessCompositions)
        {
            var below = Read(composition.Over);
            var veil = values[composition.Veil];

            values[composition.Token] = Color.FromRgb(
                Compose(below.R, veil.R, composition.Alpha),
                Compose(below.G, veil.G, composition.Alpha),
                Compose(below.B, veil.B, composition.Alpha));
        }
    }

    private static byte Compose(byte below, byte veil, double alpha)
        => (byte)Math.Round((below * (1.0 - alpha)) + (veil * alpha), MidpointRounding.AwayFromZero);

    private static Color Read(string name)
    {
        var color = name switch
        {
            "LightText" => DarkUiColors.LightText,
            "GreyBackground" => DarkUiColors.GreyBackground,
            "HeaderBackground" => DarkUiColors.HeaderBackground,
            "LightBackground" => DarkUiColors.LightBackground,
            "DarkBlueBackground" => DarkUiColors.DarkBlueBackground,
            "DarkGreySelection" => DarkUiColors.DarkGreySelection,
            "LighterBackground" => DarkUiColors.LighterBackground,
            "MediumBackground" => DarkUiColors.MediumBackground,
            "GreySelection" => DarkUiColors.GreySelection,
            "LightestBackground" => DarkUiColors.LightestBackground,
            "BlueHighlight" => DarkUiColors.BlueHighlight,
            "BlueSelection" => DarkUiColors.BlueSelection,
            "BlueBackground" => DarkUiColors.BlueBackground,
            _ => throw new ArgumentOutOfRangeException(nameof(name), name, "Unknown brightness colour.")
        };

        return Color.FromArgb(color.A, color.R, color.G, color.B);
    }
}
