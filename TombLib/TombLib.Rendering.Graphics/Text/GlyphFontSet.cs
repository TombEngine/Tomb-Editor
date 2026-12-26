#nullable enable

using SkiaSharp;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace TombLib.Rendering.Graphics.Text;

/// <summary>The font of an overlay style at one size, with the fonts that fill in the characters it lacks.</summary>
internal sealed class GlyphFontSet : IDisposable
{
    // Preferred UI fonts (Latin / Cyrillic / Greek). First match wins.
    private static readonly string[] s_preferred =
    [
        "Segoe UI", "Tahoma", "Arial", "Helvetica Neue", "Helvetica",
        "DejaVu Sans", "Liberation Sans", "Noto Sans", "Verdana",
    ];

    // Fallback families for code points the primary font lacks, chiefly CJK.
    private static readonly string[] s_fallbacks =
    [
        "Microsoft YaHei", "Yu Gothic UI", "Yu Gothic", "Meiryo", "MS Gothic",
        "Malgun Gothic", "SimSun", "Microsoft JhengHei",
        "Noto Sans CJK SC", "Noto Sans CJK JP", "Noto Sans CJK KR",
        "Noto Sans SC", "Noto Sans JP", "Noto Sans KR", "Noto Sans",
        "PingFang SC", "Hiragino Sans", "WenQuanYi Zen Hei",
        "Arial Unicode MS", "DejaVu Sans",
    ];

    // The same character of these languages has its own shape in each of them, so the fonts of the language of the system go first.
    private static readonly Dictionary<string, string[]> s_languageFallbacks = new(StringComparer.OrdinalIgnoreCase)
    {
        ["ja"] = ["Yu Gothic UI", "Meiryo", "Yu Gothic", "MS Gothic", "Noto Sans CJK JP", "Noto Sans JP", "Hiragino Sans"],
        ["ko"] = ["Malgun Gothic", "Noto Sans CJK KR", "Noto Sans KR"],
        ["zh-Hant"] = ["Microsoft JhengHei", "Noto Sans CJK TC", "Noto Sans TC", "PingFang TC"],
    };

    // How much larger than the letters an East Asian character is drawn. It packs up to twenty strokes into the space of one letter.
    private const float EastAsianScale = 1.25f;

    // The part of its em square that an East Asian character has above the baseline.
    private const float EastAsianAscent = 0.88f;

    // Below this size, the strokes of a regular East Asian font are thinner than a pixel and fade into the scene.
    private const int SmallestRegularEastAsianSize = 20;

    private readonly GlyphFont _primary;
    private readonly bool _bold;
    private readonly GlyphSize _size;
    private readonly int _eastAsianPixelsPerEm;
    private readonly int _eastAsianDrop;

    private List<GlyphFont>? _loadedFallbacks;
    private List<GlyphFont>? _loadedEastAsianFallbacks;

    private GlyphFontSet(GlyphFont primary, OverlayFont style)
    {
        _primary = primary;
        _bold = style.Bold;

        // The editor stores the height of a character cell, including ascent and descent.
        int cellHeight = Math.Max(1, (int)MathF.Round(style.PixelSize));
        _size = primary.GetSize(cellHeight);

        // An East Asian character fills its whole em square, which must not reach into the lines above and below.
        _eastAsianPixelsPerEm = Math.Max(_size.PixelsPerEm, Math.Min(cellHeight, (int)MathF.Round(_size.PixelsPerEm * EastAsianScale)));
        _eastAsianDrop = Math.Max(0, (int)MathF.Round(_eastAsianPixelsPerEm * EastAsianAscent) - _size.Ascent);
    }

    /// <summary>Gets the distance from the top of a line to its baseline, in pixels.</summary>
    public int Ascent => _size.Ascent;

    /// <summary>Gets the distance between consecutive baselines, in pixels.</summary>
    public int LineSpacing => _size.LineSpacing;

    /// <summary>Loads the font of a style, or a common UI font when it is not installed.</summary>
    /// <param name="style">The style, whose size is the one that glyphs are drawn at.</param>
    /// <returns>The fonts, or <see langword="null"/> when no font is installed at all.</returns>
    public static GlyphFontSet? Create(OverlayFont style)
    {
        GlyphFont? primary = string.IsNullOrWhiteSpace(style.Family) ? null : GlyphFont.Find(style.Family, style.Bold);

        for (int i = 0; primary is null && i < s_preferred.Length; i++)
            primary = GlyphFont.Find(s_preferred[i], style.Bold);

        for (int i = 0; primary is null && i < SKFontManager.Default.FontFamilyCount; i++)
            primary = GlyphFont.Find(SKFontManager.Default.GetFamilyName(i), style.Bold);

        return primary is null ? null : new GlyphFontSet(primary, style);
    }

    /// <summary>Gets the distance to the next glyph and the outline of a code point.</summary>
    /// <param name="codepoint">The code point.</param>
    /// <param name="advance">The distance in pixels.</param>
    /// <param name="primaryGlyph">The index of the glyph in the font of the style, or zero when another font draws it or none has it.</param>
    /// <returns>The outline relative to the pen on the baseline, which the caller disposes, or <see langword="null"/> when nothing is drawn.</returns>
    public SKPath? GetOutline(int codepoint, out int advance, out ushort primaryGlyph)
    {
        (GlyphFont font, ushort glyph) = FindGlyph(codepoint);
        bool isEnlarged = font != _primary && IsEastAsian(codepoint);
        int pixelsPerEm = isEnlarged ? _eastAsianPixelsPerEm : _size.PixelsPerEm;
        advance = font.GetAdvance(glyph, pixelsPerEm);
        primaryGlyph = font == _primary ? glyph : (ushort)0;

        SKPath? outline = IsInvisible(codepoint) ? null : font.GetOutline(glyph, pixelsPerEm);

        if (isEnlarged)
            outline?.Transform(SKMatrix.CreateTranslation(0.0f, _eastAsianDrop));

        return outline;
    }

    /// <summary>Gets the kerning of two glyphs of the font of the style, in pixels.</summary>
    public int GetKerning(ushort left, ushort right) => _primary.GetKerning(left, right, _size.PixelsPerEm);

    /// <inheritdoc/>
    public void Dispose()
    {
        _primary.Dispose();

        foreach (GlyphFont font in _loadedFallbacks ?? [])
            font.Dispose();

        foreach (GlyphFont font in _loadedEastAsianFallbacks ?? [])
            font.Dispose();
    }

    private (GlyphFont Font, ushort Glyph) FindGlyph(int codepoint)
    {
        ushort glyph = _primary.FindGlyph(codepoint);

        if (glyph != 0)
            return (_primary, glyph);

        List<GlyphFont> fallbacks = IsEastAsian(codepoint)
            ? _loadedEastAsianFallbacks ??= LoadFallbacks([.. GetLanguageFallbacks(CultureInfo.InstalledUICulture), .. s_fallbacks], _bold || _eastAsianPixelsPerEm < SmallestRegularEastAsianSize)
            : _loadedFallbacks ??= LoadFallbacks(s_fallbacks, _bold);

        foreach (GlyphFont font in fallbacks)
        {
            glyph = font.FindGlyph(codepoint);

            if (glyph != 0)
                return (font, glyph);
        }

        return (_primary, 0);
    }

    /// <summary>Gets the fonts that draw East Asian characters in the shapes of a language, best first.</summary>
    /// <param name="culture">The culture of the language.</param>
    /// <returns>The names of the fonts, or none when the common order already fits the language.</returns>
    internal static string[] GetLanguageFallbacks(CultureInfo culture)
    {
        for (; !culture.Equals(CultureInfo.InvariantCulture); culture = culture.Parent)
        {
            if (s_languageFallbacks.TryGetValue(culture.Name, out string[]? names))
                return names;
        }

        return [];
    }

    private static List<GlyphFont> LoadFallbacks(IEnumerable<string> names, bool bold)
    {
        var fonts = new List<GlyphFont>();

        foreach (string name in names)
        {
            if (GlyphFont.Find(name, bold) is { } font)
                fonts.Add(font);
        }

        return fonts;
    }

    // Chinese, Japanese and Korean characters with their punctuation, and the wide forms of other characters.
    private static bool IsEastAsian(int codepoint) => codepoint is
        (>= 0x1100 and <= 0x11FF) or (>= 0x2E80 and <= 0xA4CF) or (>= 0xA960 and <= 0xA97F) or (>= 0xAC00 and <= 0xD7FF)
        or (>= 0xF900 and <= 0xFAFF) or (>= 0xFE30 and <= 0xFE4F) or (>= 0xFF00 and <= 0xFFEF) or (>= 0x20000 and <= 0x3FFFF);

    // These have no shape of their own, so a font that lacks them must not draw its box for missing characters.
    private static bool IsInvisible(int codepoint)
        => Rune.GetUnicodeCategory(new Rune(codepoint)) is UnicodeCategory.Control or UnicodeCategory.Format;
}
