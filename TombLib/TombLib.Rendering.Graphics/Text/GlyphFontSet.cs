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

    private readonly GlyphFont _primary;
    private readonly bool _bold;
    private readonly GlyphSize _size;

    private List<GlyphFont>? _loadedFallbacks;

    private GlyphFontSet(GlyphFont primary, OverlayFont style)
    {
        _primary = primary;
        _bold = style.Bold;

        // The editor stores the height of a character cell, including ascent and descent.
        _size = primary.GetSize(Math.Max(1, (int)MathF.Round(style.PixelSize)));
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
        advance = font.GetAdvance(glyph, _size.PixelsPerEm);
        primaryGlyph = font == _primary ? glyph : (ushort)0;

        return IsInvisible(codepoint) ? null : font.GetOutline(glyph, _size.PixelsPerEm);
    }

    /// <summary>Gets the kerning of two glyphs of the font of the style, in pixels.</summary>
    public int GetKerning(ushort left, ushort right) => _primary.GetKerning(left, right, _size.PixelsPerEm);

    /// <inheritdoc/>
    public void Dispose()
    {
        _primary.Dispose();

        if (_loadedFallbacks is not null)
        {
            foreach (GlyphFont font in _loadedFallbacks)
                font.Dispose();
        }
    }

    private (GlyphFont Font, ushort Glyph) FindGlyph(int codepoint)
    {
        ushort glyph = _primary.FindGlyph(codepoint);

        if (glyph != 0)
            return (_primary, glyph);

        foreach (GlyphFont font in _loadedFallbacks ??= LoadFallbacks())
        {
            glyph = font.FindGlyph(codepoint);

            if (glyph != 0)
                return (font, glyph);
        }

        return (_primary, 0);
    }

    private List<GlyphFont> LoadFallbacks()
    {
        var fonts = new List<GlyphFont>();

        foreach (string name in s_fallbacks)
        {
            if (GlyphFont.Find(name, _bold) is { } font)
                fonts.Add(font);
        }

        return fonts;
    }

    // These have no shape of their own, so a font that lacks them must not draw its box for missing characters.
    private static bool IsInvisible(int codepoint)
        => Rune.GetUnicodeCategory(new Rune(codepoint)) is UnicodeCategory.Control or UnicodeCategory.Format;
}
