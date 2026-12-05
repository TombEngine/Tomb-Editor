using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Windows.Media;

namespace DarkUI.WPF.Theming;

/// <summary>
/// The colour tokens of the built-in themes, read once from the embedded <c>darkui-tokens.json</c>: the tokens with their value on each
/// theme, the aliases from old keys to tokens, and the legacy tokens.
/// </summary>
public sealed class TokenTable
{
    private const string ResourceSuffix = "darkui-tokens.json";

    private static readonly Lazy<TokenTable> s_instance = new(Load, true);

    private static readonly (string JsonName, Theme Theme)[] s_themeNames =
    [
        ("Dark", Theme.Dark),
        ("Light", Theme.Light),
        ("Black", Theme.Black),
        ("Classic", Theme.WinRoomEdit)
    ];

    /// <summary>The embedded table. It is parsed on first use; a malformed file throws <see cref="InvalidDataException"/>.</summary>
    public static TokenTable Instance => s_instance.Value;

    /// <summary>The colour tokens, in the order of the file.</summary>
    public IReadOnlyList<ColorToken> Tokens { get; }

    /// <summary>The legacy tokens, in the order of the file.</summary>
    public IReadOnlyList<LegacyToken> LegacyTokens { get; }

    /// <summary>The aliases from old keys to tokens, in the order of the file.</summary>
    public IReadOnlyList<TokenAlias> Aliases { get; }

    private TokenTable(IReadOnlyList<ColorToken> tokens, IReadOnlyList<LegacyToken> legacyTokens, IReadOnlyList<TokenAlias> aliases)
    {
        Tokens = tokens;
        LegacyTokens = legacyTokens;
        Aliases = aliases;
    }

    /// <summary>Reads a token table from a stream of the JSON format of <c>darkui-tokens.json</c>.</summary>
    public static TokenTable Parse(Stream stream)
    {
        using var document = JsonDocument.Parse(stream);
        var root = document.RootElement;

        var tokens = root.GetProperty("tokens").EnumerateArray().Select(ReadToken).ToArray();
        var legacy = root.GetProperty("legacy").EnumerateArray().Select(ReadLegacy).ToArray();
        var aliases = root.GetProperty("aliases").EnumerateObject().Select(static pair => new TokenAlias(pair.Name, pair.Value.GetString() ?? string.Empty)).ToArray();

        return new TokenTable(tokens, legacy, aliases);
    }

    /// <summary>Parses a colour of the form <c>#RRGGBB</c> or <c>#AARRGGBB</c>.</summary>
    public static Color ParseColor(string text)
    {
        if (text.Length is not (7 or 9) || text[0] != '#' || !uint.TryParse(text.AsSpan(1), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out uint value))
            throw new InvalidDataException($"'{text}' is not a colour of the form #RRGGBB or #AARRGGBB.");

        byte alpha = text.Length == 9 ? (byte)(value >> 24) : (byte)0xFF;

        return Color.FromArgb(alpha, (byte)(value >> 16), (byte)(value >> 8), (byte)value);
    }

    private static TokenTable Load()
    {
        var assembly = typeof(TokenTable).Assembly;
        string resourceName = assembly.GetManifestResourceNames().Single(static name => name.EndsWith(ResourceSuffix, StringComparison.Ordinal));

        using var stream = assembly.GetManifestResourceStream(resourceName)
            ?? throw new FileNotFoundException("The embedded colour token table is missing.", resourceName);

        return Parse(stream);
    }

    private static ColorToken ReadToken(JsonElement element)
    {
        string name = element.GetProperty("name").GetString() ?? string.Empty;
        var kind = Enum.Parse<TokenKind>(element.GetProperty("kind").GetString() ?? string.Empty, true);
        string? parent = element.TryGetProperty("parent", out var parentElement) ? parentElement.GetString() : null;

        return new ColorToken(name, kind, parent, ReadValues(element.GetProperty("values")));
    }

    private static LegacyToken ReadLegacy(JsonElement element)
        => new(
            element.GetProperty("name").GetString() ?? string.Empty,
            element.TryGetProperty("base", out var baseElement) ? baseElement.GetString() : null,
            ReadValues(element.GetProperty("values")));

    private static IReadOnlyDictionary<Theme, Color> ReadValues(JsonElement values)
    {
        var result = new Dictionary<Theme, Color>();

        foreach ((string jsonName, var theme) in s_themeNames)
        {
            if (values.TryGetProperty(jsonName, out var value))
                result[theme] = ParseColor(value.GetString() ?? string.Empty);
        }

        return result.ToFrozenDictionary();
    }
}
