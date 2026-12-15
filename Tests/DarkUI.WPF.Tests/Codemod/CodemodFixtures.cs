using R8Codemod;

namespace DarkUI.WPF.Tests.Codemod;

/// <summary>A small token table, <c>Defaults</c> class and <c>Metrics.xaml</c> for the tests of the codemod, so that they do not depend on the real palette.</summary>
internal static class CodemodFixtures
{
    public const string TokensJson = """
        {
          "tokens": [
            { "name": "Color_Surface", "values": { "Dark": "#3C3F41", "Light": "#F8F8F8", "Black": "#0D0D0D", "Classic": "#989898" } },
            { "name": "Color_Surface_Sunken", "values": { "Dark": "#313335", "Light": "#DEDEDE", "Black": "#0D0D0D", "Classic": "#888888" } },
            { "name": "Color_Overlay_Hover", "values": { "Dark": "#1AFFFFFF", "Light": "#26000000", "Black": "#26FFFFFF", "Classic": "#4DFFFFFF" } }
          ],
          "legacy": [
            { "name": "Legacy_Overlay_Hover_Opaque", "values": { "Dark": "#FFFFFF", "Light": "#3B3B3B", "Black": "#D6D6D6", "Classic": "#FFFFFF" } }
          ],
          "aliases": {
            "Brush_Background": "Color_Surface",
            "Brush_Background_Low": "Color_Surface_Sunken",
            "Brush_Same_OnDark": "Color_Surface",
            "Brush_Differs_OnClassic": "Color_Surface",
            "Brush_HoverHighlight": "Legacy_Overlay_Hover_Opaque",
            "Brush_CheckedHighlight": "Color_Surface",
            "Color_Background": "Color_Surface",
            "Dock_Gap": "Color_Surface_Sunken",
            "Opacity_HoveredHighlight": "Color_Overlay_Hover",
            "[ResourceKeys.Background]": "Color_Surface"
          },
          "compat": {
            "Brush_Same_OnDark": { "kind": "color", "values": { "Dark": "#FF3C3F41" } },
            "Brush_Differs_OnClassic": { "kind": "color", "values": { "Classic": "#FF000000" } },
            "Opacity_HoveredHighlight": { "kind": "number", "values": { "Dark": 0.1, "Light": 0.15, "Black": 0.15, "Classic": 0.3 } }
          }
        }
        """;

    public const string DefaultsSource = """
        namespace DarkUI.WPF;

        public static class Defaults
        {
            // A comment with Defaults.NotAMember in it.
            public static Theme CurrentTheme = Theme.Dark;

            public const double SmallFontSize = 10;
            public const double MediumThicknessWidth = 8;
            public const double Drifted = 5;
            public const double WithoutMetric = 3;
            public static readonly Thickness WrongType = new(2);

            public static readonly Thickness MediumThickness = new(MediumThicknessWidth);
        }
        """;

    public const string MetricsXaml = """
        <ResourceDictionary
            xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
            xmlns:sys="clr-namespace:System;assembly=mscorlib"
            xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">
            <sys:Double x:Key="Metric_SmallFontSize">10</sys:Double>
            <sys:Double x:Key="Metric_MediumThicknessWidth">8</sys:Double>
            <sys:Double x:Key="Metric_Drifted">6</sys:Double>
            <sys:Double x:Key="Metric_WrongType">2</sys:Double>
            <Thickness x:Key="Metric_MediumThickness">8,8,8,8</Thickness>
        </ResourceDictionary>
        """;

    /// <summary>The declaration of the DarkUI namespace, as the hosts write it.</summary>
    public const string DarkUiNamespace = "xmlns:darkUI=\"clr-namespace:DarkUI.WPF;assembly=DarkUI.WPF\"";

    public static RenameTable Renames { get; } = RenameTable.Parse(TokensJson);

    public static MetricMap Metrics { get; } = MetricMap.Parse(DefaultsSource, MetricsXaml);

    /// <summary>Rewrites the text of a file with the tables of the fixture.</summary>
    public static RewriteResult Rewrite(string path, string text, RewriteOptions? options = null)
        => new FileRewriter(Renames, Metrics, options ?? RewriteOptions.All).Rewrite(path, text);

    /// <summary>Gives a text the line breaks of the files of the repository, whatever the line breaks of the source file are.</summary>
    public static string Crlf(string text)
        => text.Replace("\r\n", "\n", StringComparison.Ordinal).Replace("\n", "\r\n", StringComparison.Ordinal);

    /// <summary>A window with the DarkUI namespace and a body.</summary>
    public static string Window(string body, string extraNamespaces = "")
        => Crlf($"""
            <Window
            	xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
            	xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
            	{DarkUiNamespace}{extraNamespaces}>
            {body}
            </Window>

            """);
}
