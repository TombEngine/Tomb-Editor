using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Windows.Media;
using DarkUI.WPF.Theming.VsCode;

namespace DarkUI.WPF.Theming;

/// <summary>
/// Writes a resolved theme as a VS Code colour theme file. Every token writes its colour to every key of its VS Code chain, so VS Code shows the
/// theme with DarkUI's colours; the top-level <c>darkui</c> object holds only the tokens that the <c>colors</c> cannot carry (the DarkUI-only
/// tokens whose rule does not give the value, and the mapped tokens that lost a shared key), so DarkUI reproduces the theme exactly and an edit
/// of <c>colors</c> in the exported file takes effect. The <c>textRendering</c> of a theme that is not <see cref="ThemeTextRendering.Auto"/> is written there
/// too, because VS Code has no key for it. The code colours come from a script theme (see <see cref="VsCodeCodeColors"/>).
/// </summary>
/// <remarks>
/// When two tokens want the same key with different colours, the key goes to the token whose primary key (the first of its chain) it is. When
/// that does not decide, the token that comes first in the table wins. Each skipped colour is reported as a <see cref="VsCodeKeyConflict"/>.
/// The editor area is the exception: every <c>editor*</c> key of the paired code theme is written from that theme and wins over the tokens, as in
/// the script editors. When the code theme sets no current line colours, the line gets a faint veil (lighter on a dark theme, darker on a light one) and no border.
/// </remarks>
public static class VsCodeThemeWriter
{
    // The current line when the code theme sets none: a gentle lift over the editor background (white over a dark editor, black over a light one)
    // and no border (VS Code's own defaults are a border and, for dark themes, a faint fill).
    private const string DarkLineHighlightBackground = "#FFFFFF0D";
    private const string LightLineHighlightBackground = "#0000000A";
    private const string LineHighlightBorder = "#00000000";

    private static readonly JsonWriterOptions s_writerOptions = new()
    {
        Indented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    /// <summary>Writes a theme with the embedded token table.</summary>
    /// <param name="definition">The theme; its colours are exported.</param>
    /// <param name="codeColors">The code colours to copy, or <see langword="null"/> for none.</param>
    public static VsCodeThemeExport Write(ThemeDefinition definition, VsCodeCodeColors? codeColors)
        => Write(definition, codeColors, TokenTable.Instance);

    /// <summary>Writes a theme.</summary>
    /// <param name="definition">The theme; its colours are exported.</param>
    /// <param name="codeColors">The code colours to copy, or <see langword="null"/> for none.</param>
    /// <param name="table">The token table that gives the VS Code keys of the tokens.</param>
    public static VsCodeThemeExport Write(ThemeDefinition definition, VsCodeCodeColors? codeColors, TokenTable table)
    {
        ArgumentNullException.ThrowIfNull(definition);
        ArgumentNullException.ThrowIfNull(table);

        var conflicts = new List<VsCodeKeyConflict>();
        var keyed = MapKeys(definition, table, conflicts);

        ApplyEditorColors(keyed, codeColors, definition.Kind);

        var darkUi = SelectDarkUiColors(definition, keyed, table);

        using var stream = new MemoryStream();

        using (var writer = new Utf8JsonWriter(stream, s_writerOptions))
        {
            writer.WriteStartObject();
            writer.WriteString("$schema", "vscode://schemas/color-theme");
            writer.WriteString("name", "DarkUI " + definition.Name);
            writer.WriteString("type", FormatKind(definition.Kind));

            if (codeColors?.SemanticHighlighting is { } semanticHighlighting)
                writer.WriteBoolean("semanticHighlighting", semanticHighlighting);

            writer.WriteStartObject("colors");

            foreach (var pair in keyed)
                writer.WriteString(pair.Key, pair.Value);

            writer.WriteEndObject();

            writer.WriteStartObject("darkui");

            // DarkUI-only like the tokens that VS Code has no key for, so it is in the darkui object and never in colors.
            if (definition.TextRendering != ThemeTextRendering.Auto)
                writer.WriteString(ThemeTextRenderingExtensions.MemberName, definition.TextRendering.ToThemeValue());

            foreach (var pair in darkUi)
                writer.WriteString(pair.Key, FormatColor(pair.Value));

            writer.WriteEndObject();

            if (codeColors?.SemanticTokenColors is { } semanticTokenColors)
            {
                writer.WritePropertyName("semanticTokenColors");
                semanticTokenColors.WriteTo(writer);
            }

            if (codeColors?.TokenColors is { } tokenColors)
            {
                writer.WritePropertyName("tokenColors");
                tokenColors.WriteTo(writer);
            }

            writer.WriteEndObject();
        }

        string text = Encoding.UTF8.GetString(stream.ToArray()).Replace("\r\n", "\n", StringComparison.Ordinal) + "\n";

        return new VsCodeThemeExport(text, keyed, conflicts);
    }

    /// <summary>Formats a colour as VS Code writes it: <c>#RRGGBB</c>, or <c>#RRGGBBAA</c> when it is not opaque.</summary>
    public static string FormatColor(Color color)
        => color.A == 255
            ? string.Create(CultureInfo.InvariantCulture, $"#{color.R:X2}{color.G:X2}{color.B:X2}")
            : string.Create(CultureInfo.InvariantCulture, $"#{color.R:X2}{color.G:X2}{color.B:X2}{color.A:X2}");

    /// <summary>Formats a theme kind as the <c>type</c> of a VS Code theme file.</summary>
    public static string FormatKind(VsCodeThemeKind kind)
        => kind switch
        {
            VsCodeThemeKind.Light => "light",
            VsCodeThemeKind.HighContrastDark => "hcDark",
            VsCodeThemeKind.HighContrastLight => "hcLight",
            _ => "dark"
        };

    private static void ApplyEditorColors(SortedDictionary<string, string> keyed, VsCodeCodeColors? codeColors, VsCodeThemeKind kind)
    {
        foreach (var pair in codeColors?.EditorColors ?? new Dictionary<string, string>())
            keyed[pair.Key] = pair.Value;

        bool light = kind is VsCodeThemeKind.Light or VsCodeThemeKind.HighContrastLight;

        keyed.TryAdd("editor.lineHighlightBackground", light ? LightLineHighlightBackground : DarkLineHighlightBackground);
        keyed.TryAdd("editor.lineHighlightBorder", LineHighlightBorder);
    }

    // The tokens that the keys of the file do not give back, in table order. Each token is added only while the theme, resolved from the keys and
    // the tokens added so far, still differs from the definition, so a token whose rule follows an added token is not written itself.
    private static Dictionary<string, Color> SelectDarkUiColors(ThemeDefinition definition, SortedDictionary<string, string> keyed, TokenTable table)
    {
        var colors = new Dictionary<string, Color>(StringComparer.Ordinal);

        foreach (var pair in keyed)
        {
            if (VsCodeColorExpressionParser.Parse(pair.Value) is VsCodeLiteralExpression literal)
                colors[pair.Key] = literal.Color;
        }

        string[] names = [.. table.Tokens.Select(static token => token.Name), .. table.LegacyTokens.Select(static token => token.Name)];
        var selected = new Dictionary<string, Color>(StringComparer.Ordinal);
        bool added;

        do
        {
            added = false;

            var resolved = ThemeResolver.Resolve(definition.Name, definition.Kind, colors, selected, [], table);

            foreach (string name in names)
            {
                if (resolved.Colors[name] == definition.Colors[name])
                    continue;

                selected[name] = definition.Colors[name];
                added = true;

                // The new value can change the tokens that follow it, so resolve again before the next token is judged.
                resolved = ThemeResolver.Resolve(definition.Name, definition.Kind, colors, selected, [], table);
            }
        }
        while (added);

        // A token that was needed when it was added can be redundant once a later one is in: drop it when the theme still resolves exactly without it.
        foreach (string name in names.Where(selected.ContainsKey).Reverse().ToArray())
        {
            var color = selected[name];

            selected.Remove(name);

            if (!Reproduces(definition, colors, selected, names, table))
                selected[name] = color;
        }

        return names.Where(selected.ContainsKey).ToDictionary(static name => name, name => selected[name], StringComparer.Ordinal);
    }

    private static bool Reproduces(ThemeDefinition definition, Dictionary<string, Color> colors, Dictionary<string, Color> selected, string[] names, TokenTable table)
    {
        var resolved = ThemeResolver.Resolve(definition.Name, definition.Kind, colors, selected, [], table);

        return names.All(name => resolved.Colors[name] == definition.Colors[name]);
    }

    // Primary keys first, so a key goes to the token it is the primary key of; then the rest of each chain in table order.
    private static SortedDictionary<string, string> MapKeys(ThemeDefinition definition, TokenTable table, List<VsCodeKeyConflict> conflicts)
    {
        var owners = new Dictionary<string, (string Token, Color Color)>(StringComparer.Ordinal);
        var mapped = table.Tokens.Where(static token => token.VsCodeKeys.Count > 0).ToArray();

        foreach (var token in mapped)
            Claim(owners, conflicts, token.VsCodeKeys[0], token.Name, definition.Colors[token.Name]);

        foreach (var token in mapped)
        {
            foreach (string key in token.VsCodeKeys.Skip(1))
                Claim(owners, conflicts, key, token.Name, definition.Colors[token.Name]);
        }

        return new SortedDictionary<string, string>(
            owners.ToDictionary(static pair => pair.Key, static pair => FormatColor(pair.Value.Color), StringComparer.Ordinal),
            StringComparer.Ordinal);
    }

    private static void Claim(Dictionary<string, (string Token, Color Color)> owners, List<VsCodeKeyConflict> conflicts, string key, string token, Color color)
    {
        if (!owners.TryGetValue(key, out var owner))
        {
            owners[key] = (token, color);

            return;
        }

        if (owner.Color != color)
            conflicts.Add(new VsCodeKeyConflict(key, owner.Token, owner.Color, token, color));
    }
}
