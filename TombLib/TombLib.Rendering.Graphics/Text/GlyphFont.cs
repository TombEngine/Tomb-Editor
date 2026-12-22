#nullable enable

using SkiaSharp;
using System;
using System.Buffers.Binary;
using System.Text;

namespace TombLib.Rendering.Graphics.Text;

/// <summary>One face of a system font: its outlines and line metrics at any size, read with SkiaSharp.</summary>
/// <remarks>
/// The outlines and the line metrics come unhinted from the font file, at one pixel per font unit, and are scaled here. So a font gives the same
/// glyphs and the same baseline on every operating system. In place of the hints of the font, which not every system applies, the baseline and the
/// tops of the letters are moved to whole pixels, which keeps the horizontal strokes sharp. The line height, the advances and the kerning are those
/// that GDI, and with it the classic renderer, takes from the device tables of the font (<see cref="DeviceFontMetrics"/>).
/// </remarks>
internal sealed class GlyphFont : IDisposable
{
    // The typeface is not disposed: SkiaSharp hands the same object to every caller that asks for the face.
    private readonly SKFont _font;
    private readonly int _unitsPerEm;
    private readonly LineMetrics _metrics;
    private readonly DeviceFontMetrics _deviceMetrics;
    private readonly float _xHeight;
    private readonly float _capHeight;

    private GlyphFont(SKTypeface typeface)
    {
        _unitsPerEm = typeface.UnitsPerEm;

        _font = new SKFont(typeface, _unitsPerEm)
        {
            Hinting = SKFontHinting.None,
            LinearMetrics = true,
            Subpixel = true
        };

        _metrics = LineMetrics.Read(typeface) ?? LineMetrics.Read(_font);
        _deviceMetrics = DeviceFontMetrics.Load(typeface);
        _xHeight = _font.Metrics.XHeight;
        _capHeight = _font.Metrics.CapHeight;
    }

    /// <summary>Finds a face of an installed font.</summary>
    /// <param name="name">The name of the family, or of the family and one of its faces, such as Segoe UI Light.</param>
    /// <param name="bold">Whether to take the bold face, where the family has one.</param>
    /// <returns>The font, or <see langword="null"/> when no font of the name is installed.</returns>
    public static GlyphFont? Find(string name, bool bold)
    {
        SKTypeface? typeface = FindFamily(name, bold ? SKFontStyle.Bold : SKFontStyle.Normal) ?? FindFace(name, bold);

        // A font without outlines, such as a bitmap font, has no size of its em square.
        return typeface is { UnitsPerEm: > 0 } ? new GlyphFont(typeface) : null;
    }

    /// <summary>
    /// Resolves the height of a character cell, ascent plus descent, to a whole number of pixels for each em, as GDI does with a positive font height.
    /// </summary>
    /// <param name="cellHeight">The height of the character cell in pixels.</param>
    public GlyphSize GetSize(int cellHeight)
    {
        if (!_deviceMetrics.TryGetVertical(cellHeight, out int pixelsPerEm, out int ascent, out int descent))
        {
            // Three quarters of the cell leave room for accented capitals and descenders, which can fill the whole cell of a compact font.
            pixelsPerEm = Math.Max(1, (int)MathF.Round(cellHeight * MathF.Min(0.75f, (float)_unitsPerEm / Math.Max(1, _metrics.Cell))));
            ascent = Math.Min(cellHeight, ToPixels(_metrics.Ascender, pixelsPerEm));
            descent = cellHeight - ascent;
        }

        // GDI adds the line gap as external leading.
        return new GlyphSize(pixelsPerEm, ascent, ascent + descent + ToPixels(Math.Max(0, _metrics.LineGap), pixelsPerEm));
    }

    /// <summary>Finds the glyph of a code point.</summary>
    /// <param name="codepoint">The code point.</param>
    /// <returns>The index of the glyph, or zero, the glyph for missing characters, when the font lacks it.</returns>
    public ushort FindGlyph(int codepoint) => _font.GetGlyph(codepoint);

    /// <summary>Gets the distance to the next glyph in whole pixels.</summary>
    /// <param name="glyph">The index of the glyph.</param>
    /// <param name="pixelsPerEm">The em size in pixels.</param>
    public int GetAdvance(ushort glyph, int pixelsPerEm)
        => _deviceMetrics.TryGetAdvance(pixelsPerEm, glyph, out int advance) ? advance : ToPixels(_font.GetGlyphWidths([glyph])[0], pixelsPerEm);

    /// <summary>Gets how much closer or further apart two glyphs stand than their advances say, in whole pixels.</summary>
    /// <param name="left">The index of the first glyph.</param>
    /// <param name="right">The index of the second glyph.</param>
    /// <param name="pixelsPerEm">The em size in pixels.</param>
    public int GetKerning(ushort left, ushort right, int pixelsPerEm)
        => ToPixels(_deviceMetrics.GetKerning(left, right), pixelsPerEm);

    /// <summary>Gets the outline of a glyph, relative to the pen on the baseline.</summary>
    /// <param name="glyph">The index of the glyph.</param>
    /// <param name="pixelsPerEm">The em size in pixels.</param>
    /// <returns>The outline, which the caller disposes, or <see langword="null"/> when the glyph is blank.</returns>
    public SKPath? GetOutline(ushort glyph, int pixelsPerEm)
    {
        using SKPath? path = _font.GetGlyphPath(glyph);

        if (path is null || path.IsEmpty)
            return null;

        SKRect bounds = path.TightBounds;

        return new PixelRows(-bounds.Top, -bounds.Bottom, _xHeight, _capHeight, _unitsPerEm, pixelsPerEm).Align(path);
    }

    /// <inheritdoc/>
    public void Dispose() => _font.Dispose();

    private int ToPixels(float units, int pixelsPerEm) => (int)MathF.Round(units * pixelsPerEm / _unitsPerEm);

    private static SKTypeface? FindFamily(string name, SKFontStyle style)
    {
        SKTypeface? typeface = SKFontManager.Default.MatchFamily(name, style);

        // Fontconfig answers with a similar font when the family is not installed.
        bool isSubstitute = OperatingSystem.IsLinux() && !string.Equals(typeface?.FamilyName, name, StringComparison.OrdinalIgnoreCase);
        return isSubstitute ? null : typeface;
    }

    // Settings can hold a face as a family of its own, where the system lists it as a style of a larger family.
    private static SKTypeface? FindFace(string name, bool bold)
    {
        for (int split = name.LastIndexOf(' '); split > 0; split = name.LastIndexOf(' ', split - 1))
        {
            using SKFontStyleSet styles = SKFontManager.Default.GetFontStyles(name[..split]);
            string face = name[(split + 1)..];

            for (int i = 0; i < styles.Count; i++)
            {
                if (!string.Equals(styles.GetStyleName(i), face, StringComparison.OrdinalIgnoreCase))
                    continue;

                using SKFontStyle style = styles[i];
                using var wanted = new SKFontStyle(bold ? Math.Max(style.Weight, (int)SKFontStyleWeight.Bold) : style.Weight, style.Width, style.Slant);

                return FindFamily(name[..split], wanted);
            }
        }

        return null;
    }

    /// <summary>The vertical metrics of a font in font units, all measured upwards from the baseline.</summary>
    private readonly record struct LineMetrics(int Ascender, int Descender, int LineGap)
    {
        private const ushort UseTypographicMetrics = 1 << 7;

        /// <summary>Gets the height of a character cell.</summary>
        public int Cell => Ascender - Descender;

        /// <summary>Reads the metrics from the tables of the font file; the systems would each choose other tables.</summary>
        public static LineMetrics? Read(SKTypeface typeface)
        {
            LineMetrics? typographic = null, windows = null;
            bool prefersTypographic = false;

            if (typeface.TryGetTableData(GetTag("OS/2"), out byte[] os2) && os2.Length >= 78)
            {
                prefersTypographic = (BinaryPrimitives.ReadUInt16BigEndian(os2.AsSpan(62)) & UseTypographicMetrics) != 0;
                typographic = ReadThree(os2.AsSpan(68));
                windows = new LineMetrics(BinaryPrimitives.ReadUInt16BigEndian(os2.AsSpan(74)), -BinaryPrimitives.ReadUInt16BigEndian(os2.AsSpan(76)), 0);
            }

            LineMetrics? horizontal = typeface.TryGetTableData(GetTag("hhea"), out byte[] hhea) && hhea.Length >= 10 ? ReadThree(hhea.AsSpan(4)) : null;
            LineMetrics? chosen = prefersTypographic ? typographic : horizontal;

            if (chosen is { Ascender: not 0, Descender: not 0 })
                return chosen;

            return typographic is { Ascender: not 0 } or { Descender: not 0 } ? typographic : windows;
        }

        /// <summary>Reads the metrics that the system states, for a font without the tables.</summary>
        public static LineMetrics Read(SKFont font)
        {
            SKFontMetrics metrics = font.Metrics;
            return new LineMetrics((int)MathF.Round(-metrics.Ascent), (int)MathF.Round(-metrics.Descent), (int)MathF.Round(metrics.Leading));
        }

        private static LineMetrics ReadThree(ReadOnlySpan<byte> table)
            => new(BinaryPrimitives.ReadInt16BigEndian(table), BinaryPrimitives.ReadInt16BigEndian(table[2..]), BinaryPrimitives.ReadInt16BigEndian(table[4..]));

        private static uint GetTag(string name) => BinaryPrimitives.ReadUInt32BigEndian(Encoding.ASCII.GetBytes(name));
    }
}
