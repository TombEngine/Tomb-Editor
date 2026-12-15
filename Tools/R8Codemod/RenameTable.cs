using System.Globalization;
using System.Text.Json;

namespace R8Codemod;

/// <summary>
/// The old resource keys of the colour token table (the <c>aliases</c> of <c>darkui-tokens.json</c>) and what the codemod does with each. An alias is renamed
/// only when the new key holds the same value on every theme: the alias and the key of its token are the same brush or colour, so the rename keeps the
/// look. Everything else is refused with a reason: a number or flag, a legacy token, a dock member read by name, a value that differs on a theme.
/// </summary>
internal sealed class RenameTable
{
    private const string ColorPrefix = "Color_";
    private const string BrushPrefix = "Brush_";

    private readonly Dictionary<string, Decision> _decisions = new(StringComparer.Ordinal);

    private RenameTable()
    {
    }

    /// <summary>Gets the number of old keys.</summary>
    public int Count => _decisions.Count;

    /// <summary>Gets the number of old keys that are renamed.</summary>
    public int RenamedCount => _decisions.Values.Count(static decision => decision.NewKey is not null);

    /// <summary>Reads the table of a <c>darkui-tokens.json</c> file.</summary>
    public static RenameTable Load(string path)
        => Parse(File.ReadAllText(path));

    /// <summary>Reads the table from the text of a <c>darkui-tokens.json</c> file.</summary>
    public static RenameTable Parse(string json)
    {
        using var document = JsonDocument.Parse(json);
        JsonElement root = document.RootElement;

        var tokens = ReadValues(root.GetProperty("tokens"));
        var legacy = ReadValues(root.GetProperty("legacy"));
        var compat = new Dictionary<string, (string Kind, Dictionary<string, string> Values)>(StringComparer.Ordinal);

        foreach (JsonProperty entry in root.GetProperty("compat").EnumerateObject())
        {
            var values = new Dictionary<string, string>(StringComparer.Ordinal);

            foreach (JsonProperty value in entry.Value.GetProperty("values").EnumerateObject())
                values[value.Name] = value.Value.ValueKind == JsonValueKind.String ? value.Value.GetString() ?? string.Empty : value.Value.GetRawText();

            compat[entry.Name] = (entry.Value.GetProperty("kind").GetString() ?? string.Empty, values);
        }

        var table = new RenameTable();
        var themes = tokens.Values.SelectMany(static values => values.Keys).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToArray();
        var aliases = root.GetProperty("aliases").EnumerateObject().ToArray();
        var aliasKeys = aliases.Select(static alias => alias.Name).ToHashSet(StringComparer.Ordinal);

        foreach (JsonProperty alias in aliases)
        {
            string key = alias.Name;
            string target = alias.Value.GetString() ?? string.Empty;

            table._decisions[key] = Decide(key, target, tokens, legacy, compat, themes, aliasKeys);
        }

        return table;
    }

    /// <summary>Gets a value that tells whether a key is one of the old keys (a read of it counts for the <c>HostAliasReadTests</c> guard).</summary>
    public bool IsAlias(string key)
        => _decisions.ContainsKey(key);

    /// <summary>Gets what the codemod does with an old key.</summary>
    public Decision Decide(string key)
        => _decisions.TryGetValue(key, out Decision decision) ? decision : Decision.Refuse("not an old alias key");

    /// <summary>Gets every old key with its decision, in key order.</summary>
    public IEnumerable<KeyValuePair<string, Decision>> All()
        => _decisions.OrderBy(static pair => pair.Key, StringComparer.Ordinal);

    private static Decision Decide(
        string key,
        string target,
        Dictionary<string, Dictionary<string, string>> tokens,
        Dictionary<string, Dictionary<string, string>> legacy,
        Dictionary<string, (string Kind, Dictionary<string, string> Values)> compat,
        string[] themes,
        HashSet<string> aliasKeys)
    {
        if (key.StartsWith('['))
            return Decision.Refuse("a dock member that the dock reads by its ResourceKeys member, not a resource key");

        if (key.StartsWith("Opacity_", StringComparison.Ordinal) || key.StartsWith("DropShadow_", StringComparison.Ordinal))
            return Decision.Refuse("a number (the alpha of the token), not a brush or colour");

        if (compat.TryGetValue(key, out var entry) && !string.Equals(entry.Kind, "color", StringComparison.Ordinal))
            return Decision.Refuse($"a {entry.Kind} resource of the compatibility table, not a brush or colour");

        if (legacy.ContainsKey(target))
            return Decision.Refuse($"reads the legacy token {target}, which the hosts do not adopt: migrate it by hand (R8 plan, overlay pairs and twin keys)");

        if (!tokens.TryGetValue(target, out var targetValues))
            return Decision.Refuse($"its target {target} is not a token");

        string newKey = key.StartsWith(ColorPrefix, StringComparison.Ordinal) ? target : BrushKey(target);

        if (aliasKeys.Contains(newKey))
            return Decision.Refuse($"the key {newKey} is an old key itself");

        foreach (string theme in themes)
        {
            if (!targetValues.TryGetValue(theme, out string? expected))
                return Decision.Refuse($"its target {target} has no value on {theme}");

            string actual = entry.Values is not null && entry.Values.TryGetValue(theme, out string? overridden) ? overridden : expected;

            if (!string.Equals(Normalize(actual), Normalize(expected), StringComparison.Ordinal))
                return Decision.Refuse($"its value differs from {target} on {theme}");
        }

        return Decision.Rename(newKey);
    }

    // The key of the brush that goes with a colour token: Color_Surface has Brush_Surface.
    private static string BrushKey(string tokenName)
        => tokenName.StartsWith(ColorPrefix, StringComparison.Ordinal) ? BrushPrefix + tokenName[ColorPrefix.Length..] : BrushPrefix + tokenName;

    // A colour of the form #RRGGBB or #AARRGGBB in capitals with its alpha, so that two spellings of one value compare equal.
    private static string Normalize(string colour)
    {
        string text = colour.Trim().ToUpper(CultureInfo.InvariantCulture);

        return text.Length == 7 && text[0] == '#' ? "#FF" + text[1..] : text;
    }

    private static Dictionary<string, Dictionary<string, string>> ReadValues(JsonElement list)
    {
        var result = new Dictionary<string, Dictionary<string, string>>(StringComparer.Ordinal);

        foreach (JsonElement item in list.EnumerateArray())
        {
            var values = new Dictionary<string, string>(StringComparer.Ordinal);

            foreach (JsonProperty value in item.GetProperty("values").EnumerateObject())
                values[value.Name] = value.Value.GetString() ?? string.Empty;

            result[item.GetProperty("name").GetString() ?? string.Empty] = values;
        }

        return result;
    }
}
