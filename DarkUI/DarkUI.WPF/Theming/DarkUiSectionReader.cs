using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Windows.Media;
using DarkUI.WPF.Theming.VsCode;

namespace DarkUI.WPF.Theming;

/// <summary>
/// Reads the DarkUI part of a VS Code colour theme file. VS Code ignores a top-level <c>darkui</c> object, so a theme file stays a valid VS Code
/// theme. Colours are written as in the rest of the file, <c>#RRGGBB</c> or <c>#RRGGBBAA</c> (also the short forms). The members <c>textRendering</c>
/// (<c>auto</c>, <c>grayscale</c>, <c>cleartype</c> or <c>aliased</c>; <c>auto</c> when absent) and <c>base</c> (the id of a built-in theme, such as
/// <c>darkui.dark</c>, whose colours fill what the file leaves out) are not tokens and are read beside them. Problems are reported as issues, never thrown.
/// </summary>
public static class DarkUiSectionReader
{
    private const string SectionName = "darkui";
    private const string BaseName = "base";
    private const string TypeName = "type";
    private const string WorkbenchColorsName = "colors";

    private static readonly JsonDocumentOptions s_options = new()
    {
        CommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true
    };

    /// <summary>Reads the <c>type</c> and the <c>darkui</c> object of a theme file, validating names against the embedded token table.</summary>
    public static DarkUiSection Read(string themeText)
        => Read(themeText, TokenTable.Instance);

    /// <summary>Reads the <c>type</c> and the <c>darkui</c> object of a theme file, validating names against a token table.</summary>
    /// <param name="themeText">The text of the theme file. JSON comments and trailing commas are allowed.</param>
    /// <param name="table">The table whose token names are valid.</param>
    public static DarkUiSection Read(string themeText, TokenTable table)
    {
        ArgumentNullException.ThrowIfNull(themeText);
        ArgumentNullException.ThrowIfNull(table);

        var issues = new List<ThemeIssue>();
        var overrides = new Dictionary<string, Color>(StringComparer.Ordinal);

        JsonDocument document;

        try
        {
            document = JsonDocument.Parse(themeText, s_options);
        }
        catch (JsonException exception)
        {
            issues.Add(new ThemeIssue(ThemeIssueKind.InvalidJson, string.Empty, exception.Message));

            return new DarkUiSection(null, overrides, issues);
        }

        using (document)
        {
            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                issues.Add(new ThemeIssue(ThemeIssueKind.InvalidJson, string.Empty, "The theme file is not a JSON object."));

                return new DarkUiSection(null, overrides, issues);
            }

            var kind = ReadKind(document.RootElement, issues);
            var textRendering = ThemeTextRendering.Auto;
            BuiltInTheme? baseTheme = null;

            if (document.RootElement.TryGetProperty(SectionName, out var section))
                (textRendering, baseTheme) = ReadOverrides(section, table, overrides, issues);

            return new DarkUiSection(kind, overrides, issues, textRendering, baseTheme);
        }
    }

    /// <summary>
    /// Reads the plain colours of the top-level <c>colors</c> object of a theme file: the literal <c>#RGB</c>, <c>#RGBA</c>, <c>#RRGGBB</c> and <c>#RRGGBBAA</c> values, with their alpha.
    /// The expressions that VS Code allows (<c>darken</c>, <c>transparent</c> and the like), a key that is not a string and a file without a <c>colors</c> object are skipped, and
    /// nothing is read from an included file. Problems are not reported here: the reader that parses the whole file lists them.
    /// </summary>
    /// <param name="themeText">The text of the theme file. JSON comments and trailing commas are allowed.</param>
    /// <returns>The colours by VS Code key. It is empty when the text is not a JSON object.</returns>
    public static IReadOnlyDictionary<string, Color> ReadWorkbenchColors(string themeText)
    {
        ArgumentNullException.ThrowIfNull(themeText);

        var colors = new Dictionary<string, Color>(StringComparer.Ordinal);

        JsonDocument document;

        try
        {
            document = JsonDocument.Parse(themeText, s_options);
        }
        catch (JsonException)
        {
            return colors;
        }

        using (document)
        {
            if (document.RootElement.ValueKind != JsonValueKind.Object
                || !document.RootElement.TryGetProperty(WorkbenchColorsName, out var section)
                || section.ValueKind != JsonValueKind.Object)
            {
                return colors;
            }

            foreach (var member in section.EnumerateObject())
            {
                if (member.Value.ValueKind != JsonValueKind.String)
                    continue;

                try
                {
                    if (VsCodeColorExpressionParser.Parse(member.Value.GetString() ?? string.Empty) is VsCodeLiteralExpression literal)
                        colors[member.Name] = literal.Color;
                }
                catch (VsCodeColorParseException)
                {
                    // An expression that is not a colour is skipped, as the resolver treats a key that the file does not define.
                }
            }
        }

        return colors;
    }

    /// <summary>Parses a VS Code theme type: <c>dark</c>, <c>light</c>, <c>hc</c> (or <c>hcDark</c>) and <c>hcLight</c>.</summary>
    /// <returns>The kind, or <see langword="null"/> when the text is not a theme type.</returns>
    public static VsCodeThemeKind? ParseKind(string text)
        => text switch
        {
            "dark" => VsCodeThemeKind.Dark,
            "light" => VsCodeThemeKind.Light,
            "hc" or "hcDark" => VsCodeThemeKind.HighContrastDark,
            "hcLight" => VsCodeThemeKind.HighContrastLight,
            _ => null
        };

    private static VsCodeThemeKind? ReadKind(JsonElement root, List<ThemeIssue> issues)
    {
        if (!root.TryGetProperty(TypeName, out var type))
            return null;

        string? text = type.ValueKind == JsonValueKind.String ? type.GetString() : null;
        var kind = text is null ? null : ParseKind(text);

        if (kind is null)
            issues.Add(new ThemeIssue(ThemeIssueKind.InvalidType, TypeName, $"The theme type '{text ?? type.ToString()}' is not dark, light, hc or hcLight."));

        return kind;
    }

    // Reads the colour overrides and the textRendering and base members; returns the text rendering (Auto when it is absent or invalid) and the base
    // (null when it is absent or unknown).
    private static (ThemeTextRendering TextRendering, BuiltInTheme? Base) ReadOverrides(
        JsonElement section, TokenTable table, Dictionary<string, Color> overrides, List<ThemeIssue> issues)
    {
        if (section.ValueKind != JsonValueKind.Object)
        {
            issues.Add(new ThemeIssue(ThemeIssueKind.InvalidSection, SectionName, "The darkui member is not an object."));

            return (ThemeTextRendering.Auto, null);
        }

        var textRendering = ThemeTextRendering.Auto;
        BuiltInTheme? baseTheme = null;
        var names = table.Tokens.Select(static token => token.Name)
            .Concat(table.LegacyTokens.Select(static token => token.Name))
            .ToHashSet(StringComparer.Ordinal);

        foreach (var member in section.EnumerateObject())
        {
            if (member.Name == ThemeTextRenderingExtensions.MemberName)
            {
                textRendering = ReadTextRendering(member.Value, issues);

                continue;
            }

            if (member.Name == BaseName)
            {
                baseTheme = ReadBase(member.Value, issues);

                continue;
            }

            if (!names.Contains(member.Name))
            {
                issues.Add(new ThemeIssue(ThemeIssueKind.UnknownToken, member.Name, $"'{member.Name}' is not a DarkUI token."));

                continue;
            }

            string? text = member.Value.ValueKind == JsonValueKind.String ? member.Value.GetString() : null;

            if (text is not null && TryParseColor(text, out var color))
                overrides[member.Name] = color;
            else
                issues.Add(new ThemeIssue(ThemeIssueKind.InvalidColor, member.Name, $"'{text ?? member.Value.ToString()}' is not a colour of the form #RRGGBB or #RRGGBBAA."));
        }

        return (textRendering, baseTheme);
    }

    private static BuiltInTheme? ReadBase(JsonElement value, List<ThemeIssue> issues)
    {
        string? text = value.ValueKind == JsonValueKind.String ? value.GetString() : null;

        if (BuiltInThemes.Find(text) is { } baseTheme)
            return baseTheme;

        string ids = string.Join(", ", BuiltInThemes.All.Select(static theme => theme.Id));

        issues.Add(new ThemeIssue(
            ThemeIssueKind.UnknownBase,
            BaseName,
            $"'{text ?? value.ToString()}' is not a built-in theme ({ids}); the colours that the file leaves out take VS Code's defaults."));

        return null;
    }

    private static ThemeTextRendering ReadTextRendering(JsonElement value, List<ThemeIssue> issues)
    {
        string? text = value.ValueKind == JsonValueKind.String ? value.GetString() : null;

        if (ThemeTextRenderingExtensions.TryParse(text, out var rendering))
            return rendering;

        issues.Add(new ThemeIssue(
            ThemeIssueKind.InvalidTextRendering,
            ThemeTextRenderingExtensions.MemberName,
            $"'{text ?? value.ToString()}' is not auto, grayscale, cleartype or aliased; the text renders as auto."));

        return ThemeTextRendering.Auto;
    }

    private static bool TryParseColor(string text, out Color color)
    {
        color = default;

        if (!text.StartsWith('#'))
            return false;

        try
        {
            if (VsCodeColorExpressionParser.Parse(text) is not VsCodeLiteralExpression literal)
                return false;

            color = literal.Color;

            return true;
        }
        catch (VsCodeColorParseException)
        {
            return false;
        }
    }
}
