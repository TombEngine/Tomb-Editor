using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Windows.Media;
using DarkUI.WPF.Theming.VsCode;

namespace DarkUI.WPF.Theming;

/// <summary>
/// The colour tokens of the built-in themes, read once from the embedded <c>darkui-tokens.json</c>: the tokens with their value on each
/// theme, the aliases from old keys to tokens, the legacy tokens, the resources that no token reproduces, and the brightness rules of the Dark theme.
/// </summary>
public sealed class TokenTable
{
    private const string ResourceSuffix = "darkui-tokens.json";

    private static readonly Lazy<TokenTable> s_instance = new(Load, true);

    private static readonly IReadOnlyDictionary<VsCodeThemeKind, VsCodeColorExpression> s_noRules = new Dictionary<VsCodeThemeKind, VsCodeColorExpression>().ToFrozenDictionary();

    private static readonly (string JsonName, VsCodeThemeKind Kind)[] s_kindNames =
    [
        ("dark", VsCodeThemeKind.Dark),
        ("light", VsCodeThemeKind.Light),
        ("hcDark", VsCodeThemeKind.HighContrastDark),
        ("hcLight", VsCodeThemeKind.HighContrastLight)
    ];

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

    /// <summary>The resources that no token reproduces, with their values on the themes they apply to.</summary>
    public IReadOnlyList<CompatEntry> Compat { get; }

    /// <summary>The tokens that follow each colour of the brightness option on the Dark theme.</summary>
    public IReadOnlyList<BrightnessRule> BrightnessRules { get; }

    /// <summary>The tokens that are recomposed when the brightness option changes.</summary>
    public IReadOnlyList<BrightnessComposition> BrightnessCompositions { get; }

    private TokenTable(
        IReadOnlyList<ColorToken> tokens,
        IReadOnlyList<LegacyToken> legacyTokens,
        IReadOnlyList<TokenAlias> aliases,
        IReadOnlyList<CompatEntry> compat,
        IReadOnlyList<BrightnessRule> brightnessRules,
        IReadOnlyList<BrightnessComposition> brightnessCompositions)
    {
        Tokens = tokens;
        LegacyTokens = legacyTokens;
        Aliases = aliases;
        Compat = compat;
        BrightnessRules = brightnessRules;
        BrightnessCompositions = brightnessCompositions;
    }

    /// <summary>Reads a token table from a stream of the JSON format of <c>darkui-tokens.json</c>.</summary>
    public static TokenTable Parse(Stream stream)
    {
        using var document = JsonDocument.Parse(stream);
        var root = document.RootElement;

        var tokens = root.GetProperty("tokens").EnumerateArray().Select(ReadToken).ToArray();
        var legacy = root.GetProperty("legacy").EnumerateArray().Select(ReadLegacy).ToArray();
        var aliases = root.GetProperty("aliases").EnumerateObject().Select(static pair => new TokenAlias(pair.Name, pair.Value.GetString() ?? string.Empty)).ToArray();

        var compat = root.GetProperty("compat").EnumerateObject().Select(static pair => ReadCompat(pair.Name, pair.Value)).ToArray();
        var brightness = root.GetProperty("brightness");
        var rules = brightness.GetProperty("sources").EnumerateObject().Select(static pair => ReadRule(pair.Name, pair.Value)).ToArray();
        var compositions = brightness.GetProperty("composed").EnumerateArray().Select(ReadComposition).ToArray();

        return new TokenTable(tokens, legacy, aliases, compat, rules, compositions);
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

        string[] keys = element.TryGetProperty("vscode", out var keyElements) && keyElements.ValueKind == JsonValueKind.Array
            ? keyElements.EnumerateArray().Select(static key => key.GetString() ?? string.Empty).ToArray()
            : [];

        double? minContrast = element.TryGetProperty("minContrast", out var contrastElement) && contrastElement.ValueKind == JsonValueKind.Number ? contrastElement.GetDouble() : null;

        return new ColorToken(name, kind, parent, ReadValues(element.GetProperty("values")), keys, ReadRule(element), minContrast);
    }

    private static LegacyToken ReadLegacy(JsonElement element)
        => new(
            element.GetProperty("name").GetString() ?? string.Empty,
            element.TryGetProperty("base", out var baseElement) ? baseElement.GetString() : null,
            ReadValues(element.GetProperty("values")),
            ReadRule(element));

    private static TokenRule? ReadRule(JsonElement element)
    {
        if (!element.TryGetProperty("rule", out var rule))
            return null;

        switch (rule.ValueKind)
        {
            case JsonValueKind.String:
                return new TokenRule(VsCodeColorExpressionParser.Parse(rule.GetString() ?? string.Empty), s_noRules);

            case JsonValueKind.Object:
                var byKind = new Dictionary<VsCodeThemeKind, VsCodeColorExpression>();

                foreach ((string jsonName, var kind) in s_kindNames)
                {
                    if (rule.TryGetProperty(jsonName, out var text) && text.ValueKind == JsonValueKind.String)
                        byKind[kind] = VsCodeColorExpressionParser.Parse(text.GetString() ?? string.Empty);
                }

                return new TokenRule(null, byKind.ToFrozenDictionary());

            default:
                return null;
        }
    }

    private static CompatEntry ReadCompat(string key, JsonElement element)
    {
        var kind = Enum.Parse<CompatKind>(element.GetProperty("kind").GetString() ?? string.Empty, true);
        var values = new Dictionary<Theme, CompatValue>();
        var opacities = element.TryGetProperty("opacity", out var opacityElement) ? opacityElement : default;

        foreach ((string jsonName, var theme) in s_themeNames)
        {
            if (!element.GetProperty("values").TryGetProperty(jsonName, out var value))
                continue;

            double opacity = opacities.ValueKind == JsonValueKind.Object && opacities.TryGetProperty(jsonName, out var opacityValue) ? opacityValue.GetDouble() : 1.0;

            values[theme] = kind switch
            {
                CompatKind.Number => new CompatValue(default, value.GetDouble(), false, 1.0),
                CompatKind.Flag => new CompatValue(default, 0.0, value.GetBoolean(), 1.0),
                _ => new CompatValue(ParseColor(value.GetString() ?? string.Empty), 0.0, false, opacity)
            };
        }

        return new CompatEntry(key, kind, values.ToFrozenDictionary());
    }

    private static BrightnessRule ReadRule(string source, JsonElement tokens)
        => new(source, tokens.EnumerateArray().Select(static token => token.GetString() ?? string.Empty).ToArray());

    private static BrightnessComposition ReadComposition(JsonElement element)
        => new(
            element.GetProperty("token").GetString() ?? string.Empty,
            element.GetProperty("over").GetString() ?? string.Empty,
            element.GetProperty("veil").GetString() ?? string.Empty,
            element.GetProperty("alpha").GetDouble());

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
