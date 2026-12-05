using System;
using System.Collections.Generic;
using System.Windows.Media;

namespace DarkUI.WPF.Theming.VsCode;

/// <summary>
/// The outcome of <see cref="VsCodeColorResolver.ResolveWithDiagnostics"/>.
/// </summary>
/// <param name="Colors">Every colour that resolved, by key.</param>
/// <param name="CycleKeys">The keys at which a reference cycle was found. Such a key has no colour. Empty for the VS Code defaults.</param>
public sealed record VsCodeColorResolution(IReadOnlyDictionary<string, Color> Colors, IReadOnlyList<string> CycleKeys);

/// <summary>
/// Resolves VS Code's colour keys for a theme kind: a value the theme sets wins, every other key takes its default, and references,
/// colour functions and the "unset" state follow resolveColorValue and executeTransform of VS Code (colorUtils.ts).
/// </summary>
public static class VsCodeColorResolver
{
    /// <summary>
    /// Returns every known key mapped to its colour; a key whose default is <see langword="null"/> and that the theme does not set has no
    /// entry. Keys of <paramref name="themeColors"/> that VS Code does not know are passed through unchanged.
    /// </summary>
    public static IReadOnlyDictionary<string, Color> Resolve(VsCodeThemeKind kind, IReadOnlyDictionary<string, Color> themeColors)
        => ResolveWithDiagnostics(kind, themeColors).Colors;

    /// <summary>
    /// Like <see cref="Resolve"/>, and also reports the keys at which a reference cycle was found.
    /// </summary>
    public static VsCodeColorResolution ResolveWithDiagnostics(VsCodeThemeKind kind, IReadOnlyDictionary<string, Color> themeColors)
    {
        ArgumentNullException.ThrowIfNull(themeColors);

        var session = new Session(kind, themeColors);
        var colors = new Dictionary<string, Color>(StringComparer.Ordinal);

        foreach (string key in VsCodeColorDefaults.Instance.Keys)
        {
            if (session.ResolveKey(key) is { } color)
                colors[key] = color.ToColor();
        }

        foreach (var pair in themeColors)
        {
            if (!VsCodeColorDefaults.Instance.Contains(pair.Key))
                colors[pair.Key] = pair.Value;
        }

        return new VsCodeColorResolution(colors, session.CycleKeys);
    }

    /// <summary>
    /// Evaluates a single expression in the context of a theme, or returns <see langword="null"/> when it has no colour.
    /// </summary>
    public static Color? Evaluate(VsCodeThemeKind kind, VsCodeColorExpression expression, IReadOnlyDictionary<string, Color> themeColors)
    {
        ArgumentNullException.ThrowIfNull(expression);
        ArgumentNullException.ThrowIfNull(themeColors);

        return new Session(kind, themeColors).Evaluate(expression)?.ToColor();
    }

    /// <summary>
    /// Like <see cref="Evaluate(VsCodeThemeKind, VsCodeColorExpression, IReadOnlyDictionary{string, Color})"/>, and a reference that names a DarkUI
    /// token (<c>@Color_X</c> or <c>@Legacy_X</c>; VS Code keys never start with an upper-case letter) is read from <paramref name="tokenResolver"/>.
    /// </summary>
    /// <param name="kind">The theme kind.</param>
    /// <param name="expression">The expression to evaluate.</param>
    /// <param name="themeColors">The colours that VS Code keys read first, before their defaults.</param>
    /// <param name="tokenResolver">Returns the colour of a token, or <see langword="null"/> when it has none.</param>
    public static Color? Evaluate(
        VsCodeThemeKind kind, VsCodeColorExpression expression, IReadOnlyDictionary<string, Color> themeColors, Func<string, Color?> tokenResolver)
    {
        ArgumentNullException.ThrowIfNull(expression);
        ArgumentNullException.ThrowIfNull(themeColors);
        ArgumentNullException.ThrowIfNull(tokenResolver);

        return new Session(kind, themeColors, tokenResolver).Evaluate(expression)?.ToColor();
    }

    private static bool IsTokenReference(string id)
        => id.StartsWith("Color_", StringComparison.Ordinal) || id.StartsWith("Legacy_", StringComparison.Ordinal);

    private sealed class Session(VsCodeThemeKind kind, IReadOnlyDictionary<string, Color> themeColors, Func<string, Color?>? tokenResolver = null)
    {
        private readonly Dictionary<string, VsCodeColor?> _memo = new(StringComparer.Ordinal);
        private readonly HashSet<string> _inProgress = new(StringComparer.Ordinal);
        private readonly List<string> _cycleKeys = [];

        public IReadOnlyList<string> CycleKeys => _cycleKeys;

        // ColorThemeData.getColor(id): the theme's own value, else the default of the registry.
        public VsCodeColor? ResolveKey(string key)
        {
            if (themeColors.TryGetValue(key, out var themeColor))
                return VsCodeColor.FromColor(themeColor);

            if (_memo.TryGetValue(key, out var known))
                return known;

            var expression = VsCodeColorDefaults.Instance.GetExpression(key, kind);

            if (expression is null)
                return null;

            if (!_inProgress.Add(key))
            {
                if (!_cycleKeys.Contains(key))
                    _cycleKeys.Add(key);

                return null;
            }

            int cyclesBefore = _cycleKeys.Count;
            var result = Evaluate(expression);

            _inProgress.Remove(key);

            // A result that depends on a cut cycle is not trusted for other callers.
            if (_cycleKeys.Count == cyclesBefore)
                _memo[key] = result;

            return result;
        }

        // executeTransform / resolveColorValue.
        public VsCodeColor? Evaluate(VsCodeColorExpression expression)
        {
            switch (expression)
            {
                case VsCodeLiteralExpression literal:
                    return VsCodeColor.FromColor(literal.Color);

                case VsCodeReferenceExpression reference:
                    if (tokenResolver is not null && IsTokenReference(reference.Id))
                        return tokenResolver(reference.Id) is { } tokenColor ? VsCodeColor.FromColor(tokenColor) : null;

                    return ResolveKey(reference.Id);

                case VsCodeTransparentExpression transparent:
                    return Evaluate(transparent.Value)?.MultiplyAlpha(transparent.Factor);

                case VsCodeWithOpacityExpression withOpacity:
                    return Evaluate(withOpacity.Value)?.WithOpacity(withOpacity.Opacity);

                case VsCodeLightenExpression lighten:
                    return Evaluate(lighten.Value)?.Lighten(lighten.Factor);

                case VsCodeDarkenExpression darken:
                    return Evaluate(darken.Value)?.Darken(darken.Factor);

                case VsCodeMixExpression mix:
                    return (Evaluate(mix.Color) ?? VsCodeColor.Transparent).Mix(Evaluate(mix.With) ?? VsCodeColor.Transparent, mix.Ratio);

                case VsCodeOpaqueExpression opaque:
                    var background = Evaluate(opaque.Background);
                    var value = Evaluate(opaque.Value);
                    return background is null ? value : value?.MakeOpaque(background);

                case VsCodeOneOfExpression oneOf:
                    foreach (var candidate in oneOf.Values)
                    {
                        if (Evaluate(candidate) is { } color)
                            return color;
                    }

                    return null;

                case VsCodeIfDefinedThenElseExpression ifDefined:
                    return Evaluate(themeColors.ContainsKey(ifDefined.Id) ? ifDefined.Then : ifDefined.Else);

                case VsCodeLessProminentExpression lessProminent:
                    return EvaluateLessProminent(lessProminent);

                default:
                    throw new NotSupportedException($"Unknown expression type {expression.GetType().Name}.");
            }
        }

        private VsCodeColor? EvaluateLessProminent(VsCodeLessProminentExpression expression)
        {
            var from = Evaluate(expression.Value);

            if (from is null)
                return null;

            var background = Evaluate(expression.Background);

            // Without a background VS Code just fades the colour.
            if (background is null)
                return from.MultiplyAlpha(expression.Factor * expression.Transparency);

            var adjusted = from.IsDarkerThan(background)
                ? VsCodeColor.GetLighterColor(from, background, expression.Factor)
                : VsCodeColor.GetDarkerColor(from, background, expression.Factor);

            return adjusted.MultiplyAlpha(expression.Transparency);
        }
    }
}
