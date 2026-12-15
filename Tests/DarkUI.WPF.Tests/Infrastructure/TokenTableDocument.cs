using System.Text;
using System.Text.Json;

namespace DarkUI.WPF.Tests.Infrastructure;

/// <summary>
/// The generated tables of <c>DARKUI-WPF-TOKEN-TABLE.md</c>: the summary line, the token tables, the alias tables and the legacy token table, all
/// written from <c>darkui-tokens.json</c> and the readers found by <see cref="TokenConsumers"/>. The document marks each generated block with
/// <c>&lt;!-- generated:name --&gt;</c> and <c>&lt;!-- /generated:name --&gt;</c> on lines of their own; the prose around the blocks is written by hand.
/// </summary>
internal static class TokenTableDocument
{
    private const string TableHeader = "| Token | Kind | Parent | VS Code chain | Rule | Dark | Light | Black | Classic | Reader files |";

    // The token tables, in the order of the document: the heading and the test that puts a token in the group.
    private static readonly (string Heading, Func<string, bool> Contains)[] s_groups =
    [
        ("Semantic surfaces", static name => name is "Color_Surface" or "Color_Popup_Background" or "Color_ToolTip_Background" or "Color_Selection" or "Color_Selection_Inactive"
            || name.StartsWith("Color_Surface_", StringComparison.Ordinal) || name.StartsWith("Color_Control_Background", StringComparison.Ordinal)),
        ("Semantic borders, focus and accent", static name => name.StartsWith("Color_Border", StringComparison.Ordinal) || name is "Color_Focus" or "Color_Accent"),
        ("Semantic text", static name => name.StartsWith("Color_Text", StringComparison.Ordinal) || name is "Color_Selection_Text" or "Color_Glyph"),
        ("Semantic state overlays", static name => name.StartsWith("Color_Overlay_", StringComparison.Ordinal)),
        ("Outlines and shadow", static name => name.StartsWith("Color_Outline", StringComparison.Ordinal) || name == "Color_Shadow"),
        ("Status (validation, notices, rows)", static name => name.StartsWith("Color_Status_", StringComparison.Ordinal)),
        ("Badge", static name => name.StartsWith("Color_Badge_", StringComparison.Ordinal)),
        ("Title bar", static name => name.StartsWith("Color_TitleBar_", StringComparison.Ordinal)),
        ("Button", static name => name.StartsWith("Color_Button_", StringComparison.Ordinal)),
        ("Input, drop-down and check box", static name => name.StartsWith("Color_Input_", StringComparison.Ordinal) || name.StartsWith("Color_Dropdown_", StringComparison.Ordinal)
            || name.StartsWith("Color_ComboBox_", StringComparison.Ordinal) || name.StartsWith("Color_CheckBox_", StringComparison.Ordinal)),
        ("List, tree and grid", static name => name.StartsWith("Color_List_", StringComparison.Ordinal)),
        ("Menu", static name => name.StartsWith("Color_Menu_", StringComparison.Ordinal) || name.StartsWith("Color_MenuBar_", StringComparison.Ordinal)),
        ("Tab", static name => name.StartsWith("Color_Tab_", StringComparison.Ordinal)),
        ("Toolbar (flat buttons)", static name => name.StartsWith("Color_Toolbar_", StringComparison.Ordinal)),
        ("Scroll bar, progress bar and status bar", static name => name.StartsWith("Color_ScrollBar_", StringComparison.Ordinal)
            || name.StartsWith("Color_ProgressBar_", StringComparison.Ordinal) || name.StartsWith("Color_StatusBar_", StringComparison.Ordinal)),
        ("Window and Classic bevel", static name => name.StartsWith("Color_Window_", StringComparison.Ordinal) || name.StartsWith("Color_Edge_", StringComparison.Ordinal)),
        ("Dock (AvalonDock)", static name => name.StartsWith("Color_Dock_", StringComparison.Ordinal))
    ];

    private static readonly string[] s_themes = ["Dark", "Light", "Black", "Classic"];

    /// <summary>Builds every generated block of the document, by name, from the text of the token table file and the readers of the tokens.</summary>
    public static Dictionary<string, string> Build(string tokensText, IReadOnlyDictionary<string, string[]> consumers)
    {
        using var document = JsonDocument.Parse(tokensText);
        JsonElement root = document.RootElement;
        JsonElement[] tokens = [.. root.GetProperty("tokens").EnumerateArray()];
        JsonElement[] legacy = [.. root.GetProperty("legacy").EnumerateArray()];
        var aliases = root.GetProperty("aliases").EnumerateObject().Select(static pair => (Key: pair.Name, Target: pair.Value.GetString() ?? string.Empty)).ToArray();
        var notes = root.GetProperty("aliasNotes").EnumerateObject().ToDictionary(static pair => pair.Name, static pair => pair.Value.GetString() ?? string.Empty, StringComparer.Ordinal);

        return new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["summary"] = Summary(tokens, aliases.Length, legacy.Length),
            ["tokens"] = TokenTables(tokens, consumers),
            ["alias-counts"] = AliasCounts(aliases),
            ["aliases"] = AliasTable(aliases, notes),
            ["dock-aliases"] = DockAliasTable(aliases),
            ["legacy"] = LegacyTable(legacy, consumers)
        };
    }

    /// <summary>Replaces the content of each generated block of a document with the block that was built for it.</summary>
    public static string Apply(string document, IReadOnlyDictionary<string, string> blocks)
    {
        string text = document.Replace("\r\n", "\n", StringComparison.Ordinal);

        foreach (var block in blocks)
        {
            string begin = $"<!-- generated:{block.Key} -->\n";
            string end = $"<!-- /generated:{block.Key} -->";
            int start = text.IndexOf(begin, StringComparison.Ordinal);
            int stop = text.IndexOf(end, StringComparison.Ordinal);

            Assert.IsTrue(start >= 0 && stop > start, $"The document has no generated block named {block.Key}.");

            text = text[..(start + begin.Length)] + block.Value + text[stop..];
        }

        return text;
    }

    private static string Summary(JsonElement[] tokens, int aliasCount, int legacyCount)
    {
        string[] kinds = ["surface", "overlay", "border", "text", "outline", "shadow"];
        string counts = string.Join(", ", kinds.Select(kind => $"{tokens.Count(token => token.GetProperty("kind").GetString() == kind)} {kind}"));

        return $"**Summary:** {tokens.Length} tokens ({counts}), {aliasCount} aliases, {legacyCount} Legacy tokens.\n";
    }

    private static string TokenTables(JsonElement[] tokens, IReadOnlyDictionary<string, string[]> consumers)
    {
        var text = new StringBuilder();
        var unplaced = tokens.Select(static token => token.GetProperty("name").GetString() ?? string.Empty).ToList();

        foreach (var (heading, contains) in s_groups)
        {
            JsonElement[] members = [.. tokens.Where(token => contains(token.GetProperty("name").GetString() ?? string.Empty))];

            text.Append($"### {heading}\n\n{TableHeader}\n|---|---|---|---|---|---|---|---|---|---|\n");

            foreach (JsonElement token in members)
            {
                string name = token.GetProperty("name").GetString() ?? string.Empty;

                unplaced.Remove(name);

                text.Append($"| `{name}` | {token.GetProperty("kind").GetString()} | {Parent(token)} | {Chain(token)} | {Rule(token)} | {Values(token)} | {consumers[name].Length} |\n");
            }

            text.Append('\n');
        }

        Assert.AreEqual(0, unplaced.Count, "Tokens that no group of the token tables holds: " + string.Join(", ", unplaced));

        return text.ToString().TrimEnd('\n') + "\n";
    }

    private static string Parent(JsonElement token)
        => !token.TryGetProperty("parent", out JsonElement parent) ? "-" : parent.ValueKind == JsonValueKind.Null ? "root" : $"`{parent.GetString()}`";

    private static string Chain(JsonElement token)
    {
        string[] keys = [.. token.GetProperty("vscode").EnumerateArray().Select(static key => $"`{key.GetString()}`")];

        return keys.Length == 0 ? "-" : string.Join(", ", keys);
    }

    private static string Rule(JsonElement token)
    {
        JsonElement rule = token.GetProperty("rule");

        return rule.ValueKind switch
        {
            JsonValueKind.Null => "-",
            JsonValueKind.String => $"`{rule.GetString()}`",
            _ => string.Join("; ", rule.EnumerateObject().Select(static pair => $"{pair.Name}: `{pair.Value.GetString()}`"))
        };
    }

    private static string Values(JsonElement token)
    {
        JsonElement values = token.GetProperty("values");

        return string.Join(" | ", s_themes.Select(theme => values.GetProperty(theme).GetString()));
    }

    private static string AliasCounts((string Key, string Target)[] aliases)
    {
        (string Label, Func<string, bool> Match)[] groups =
        [
            ("AvalonDock `ResourceKeys` brushes (Theme.xaml)", static key => key.StartsWith('[')),
            ("DarkUI dock keys (`DarkUIAutoHideTab*`, `Dock_*`)", static key => key.StartsWith("DarkUIAutoHideTab", StringComparison.Ordinal) || key.StartsWith("Dock_", StringComparison.Ordinal)),
            ("`Brush_`", static key => key.StartsWith("Brush_", StringComparison.Ordinal)),
            ("`Color_`", static key => key.StartsWith("Color_", StringComparison.Ordinal)),
            ("`DropShadow_`", static key => key.StartsWith("DropShadow_", StringComparison.Ordinal)),
            ("`Opacity_`", static key => key.StartsWith("Opacity_", StringComparison.Ordinal))
        ];

        var text = new StringBuilder("| Old key group | Aliases |\n|---|---|\n");

        foreach (var (label, match) in groups)
            text.Append($"| {label} | {aliases.Count(alias => match(alias.Key))} |\n");

        text.Append($"| Total | {aliases.Length} |\n");

        return text.ToString();
    }

    private static string AliasTable((string Key, string Target)[] aliases, Dictionary<string, string> notes)
    {
        var text = new StringBuilder("| Old key | Token | Not 1:1 | Why |\n|---|---|---|---|\n");

        foreach (var (key, target) in aliases.Where(static alias => IsPlainAlias(alias.Key)))
            text.Append(notes.TryGetValue(key, out string? note) ? $"| `{key}` | `{target}` | yes | {note} |\n" : $"| `{key}` | `{target}` |  |  |\n");

        return text.ToString();
    }

    private static bool IsPlainAlias(string key)
        => !key.StartsWith('[') && !key.StartsWith("DarkUIAutoHideTab", StringComparison.Ordinal) && !key.StartsWith("Dock_", StringComparison.Ordinal);

    private static string DockAliasTable((string Key, string Target)[] aliases)
    {
        var text = new StringBuilder("| Token | Keys | Count |\n|---|---|---|\n");

        foreach (var group in aliases.Where(static alias => !IsPlainAlias(alias.Key)).GroupBy(static alias => alias.Target).OrderBy(static group => group.Key, StringComparer.Ordinal))
        {
            string[] keys = [.. group.Select(static alias => DockKey(alias.Key)).Order(StringComparer.Ordinal)];

            text.Append($"| `{group.Key}` | {string.Join(", ", keys)} | {keys.Length} |\n");
        }

        return text.ToString();
    }

    private static string DockKey(string key)
        => key.StartsWith("[ResourceKeys.", StringComparison.Ordinal) ? key["[ResourceKeys.".Length..^1] : key;

    private static string LegacyTable(JsonElement[] legacy, IReadOnlyDictionary<string, string[]> consumers)
    {
        var text = new StringBuilder("| Legacy token | Rule (user themes) | Dark | Light | Black | Classic | Differs from its base on | Reader files |\n|---|---|---|---|---|---|---|---|\n");

        foreach (JsonElement token in legacy)
        {
            string name = token.GetProperty("name").GetString() ?? string.Empty;
            string differs = string.Join(", ", token.GetProperty("differsOn").EnumerateArray().Select(static theme => theme.GetString()));

            text.Append($"| `{name}` | {Rule(token)} | {Values(token)} | {differs} | {consumers[name].Length} |\n");
        }

        text.Append("\nNotes:\n\n");

        foreach (JsonElement token in legacy)
        {
            string name = token.GetProperty("name").GetString() ?? string.Empty;
            string[] files = consumers[name];
            string readers = files.Length == 0 ? "No reader." : "Readers: " + string.Join(", ", files.Select(static file => $"`{file}`")) + ".";

            text.Append($"- `{name}`: {token.GetProperty("notes").GetString()} {readers}\n");
        }

        return text.ToString();
    }
}
