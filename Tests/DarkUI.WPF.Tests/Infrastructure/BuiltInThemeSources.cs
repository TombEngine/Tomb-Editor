using System.IO;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Windows.Media;
using DarkUI.WPF.Theming;
using DarkUI.WPF.Theming.VsCode;

namespace DarkUI.WPF.Tests.Infrastructure;

/// <summary>
/// The built-in themes whose values come from a VS Code colour theme file (rework step R7): Light and Black. Their values in
/// <c>darkui-tokens.json</c> are the resolved colours of the files in <c>Themes</c>, and this class resolves them and rewrites those values.
/// Dark and Classic are not sourced from a file; their values are edited in the token table itself.
/// </summary>
internal static partial class BuiltInThemeSources
{
    /// <summary>The themes that have a source file, with the file name and the VS Code kind of the file.</summary>
    public static readonly (Theme Theme, string FileName, VsCodeThemeKind Kind)[] Sources =
    [
        (Theme.Light, "darkui-light-color-theme.json", VsCodeThemeKind.Light),
        (Theme.Black, "darkui-black-color-theme.json", VsCodeThemeKind.Dark)
    ];

    private static readonly JsonDocumentOptions s_options = new() { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };

    /// <summary>Gets the folder of the theme files.</summary>
    public static string ThemesFolder
        => Path.Combine(RepoPaths.Root, "DarkUI", "DarkUI.WPF", "Themes");

    /// <summary>Gets the path of the token table source file.</summary>
    public static string TokensPath
        => Path.Combine(RepoPaths.Root, "DarkUI", "DarkUI.WPF", "Theming", "darkui-tokens.json");

    /// <summary>Reads the token table from its source file, not from the embedded resource, so that a regeneration does not need a rebuild.</summary>
    public static TokenTable ReadSourceTable()
    {
        using var stream = File.OpenRead(TokensPath);

        return TokenTable.Parse(stream);
    }

    /// <summary>Reads the text of the source file of a theme.</summary>
    public static string ReadText(string fileName)
        => File.ReadAllText(Path.Combine(ThemesFolder, fileName));

    /// <summary>Reads the <c>colors</c> of a theme file that are plain colours.</summary>
    public static Dictionary<string, Color> ReadColors(string text)
    {
        using var document = JsonDocument.Parse(text, s_options);
        var colors = new Dictionary<string, Color>(StringComparer.Ordinal);

        foreach (var member in document.RootElement.GetProperty("colors").EnumerateObject())
        {
            if (VsCodeColorExpressionParser.Parse(member.Value.GetString() ?? string.Empty) is VsCodeLiteralExpression literal)
                colors[member.Name] = literal.Color;
        }

        return colors;
    }

    /// <summary>Resolves the source file of a theme with a token table.</summary>
    public static ThemeDefinition Resolve(string fileName, VsCodeThemeKind kind, TokenTable table)
    {
        string text = ReadText(fileName);

        return ThemeResolver.Resolve(fileName, kind, ReadColors(text), DarkUiSectionReader.Read(text, table).Overrides, [], table);
    }

    /// <summary>Resolves the source files of every sourced theme with the token table source file.</summary>
    public static Dictionary<Theme, ThemeDefinition> ResolveAll()
    {
        var table = ReadSourceTable();

        return Sources.ToDictionary(static source => source.Theme, source => Resolve(source.FileName, source.Kind, table));
    }

    /// <summary>
    /// Writes the colours of resolved definitions into the <c>values</c> of the tokens and legacy tokens of the token table text. Only the
    /// lines of the definitions' themes change; the rest of the text, and its line endings, stay as they are.
    /// </summary>
    public static string Rewrite(string tokensText, IReadOnlyDictionary<Theme, ThemeDefinition> definitions)
    {
        string newline = tokensText.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
        string[] lines = tokensText.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
        string? current = null;
        bool inValues = false;
        int rewritten = 0;

        for (int i = 0; i < lines.Length; i++)
        {
            var nameMatch = NameLine().Match(lines[i]);

            if (nameMatch.Success)
            {
                current = nameMatch.Groups[1].Value;
                inValues = false;

                continue;
            }

            if (ValuesStart().IsMatch(lines[i]))
            {
                inValues = true;

                continue;
            }

            if (ValuesEnd().IsMatch(lines[i]))
            {
                inValues = false;

                continue;
            }

            var valueMatch = ValueLine().Match(lines[i]);

            if (!inValues || current is null || !valueMatch.Success)
                continue;

            var theme = valueMatch.Groups[2].Value == "Light" ? Theme.Light : Theme.Black;

            if (!definitions.TryGetValue(theme, out var definition))
                continue;

            lines[i] = valueMatch.Groups[1].Value + Format(definition.Colors[current]) + valueMatch.Groups[3].Value;
            rewritten++;
        }

        Assert.AreEqual(definitions.Count * CountEntries(lines), rewritten, "Not every token has a Light and a Black value line.");

        return string.Join(newline, lines);
    }

    /// <summary>Formats a colour as the token table does: <c>#RRGGBB</c>, or <c>#AARRGGBB</c> when it is not opaque.</summary>
    public static string Format(Color color)
        => color.A == 255
            ? $"#{color.R:X2}{color.G:X2}{color.B:X2}"
            : $"#{color.A:X2}{color.R:X2}{color.G:X2}{color.B:X2}";

    private static int CountEntries(string[] lines)
        => lines.Count(static line => NameLine().IsMatch(line));

    [GeneratedRegex("""^\s{6}"name": "([^"]+)",?$""")]
    private static partial Regex NameLine();

    [GeneratedRegex("""^\s{6}"values": \{$""")]
    private static partial Regex ValuesStart();

    [GeneratedRegex("""^\s{6}\},?$""")]
    private static partial Regex ValuesEnd();

    [GeneratedRegex("""^(\s{8}"(Light|Black)": ")#[0-9A-Fa-f]{6,8}(".*)$""")]
    private static partial Regex ValueLine();
}
