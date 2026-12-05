using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Windows.Media;
using DarkUI.WPF.Theming.VsCode;

namespace DarkUI.WPF.Theming;

/// <summary>
/// Reads the DarkUI part of a VS Code colour theme file. VS Code ignores a top-level <c>darkui</c> object, so a theme file stays a valid VS Code
/// theme. Colours are written as in the rest of the file, <c>#RRGGBB</c> or <c>#RRGGBBAA</c> (also the short forms). Problems are reported as
/// issues, never thrown.
/// </summary>
public static class DarkUiSectionReader
{
    private const string SectionName = "darkui";
    private const string TypeName = "type";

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

            if (document.RootElement.TryGetProperty(SectionName, out var section))
                ReadOverrides(section, table, overrides, issues);

            return new DarkUiSection(kind, overrides, issues);
        }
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

    private static void ReadOverrides(JsonElement section, TokenTable table, Dictionary<string, Color> overrides, List<ThemeIssue> issues)
    {
        if (section.ValueKind != JsonValueKind.Object)
        {
            issues.Add(new ThemeIssue(ThemeIssueKind.InvalidSection, SectionName, "The darkui member is not an object."));

            return;
        }

        var names = table.Tokens.Select(static token => token.Name)
            .Concat(table.LegacyTokens.Select(static token => token.Name))
            .ToHashSet(StringComparer.Ordinal);

        foreach (var member in section.EnumerateObject())
        {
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
