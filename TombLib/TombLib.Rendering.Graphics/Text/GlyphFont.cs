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
/// tops of the small letters are moved to whole pixels, which keeps the horizontal strokes sharp.
/// </remarks>
internal sealed class GlyphFont : IDisposable
{
    // The typeface is not disposed: SkiaSharp hands the same object to every caller that asks for the face.
    private readonly SKFont _font;
    private readonly int _unitsPerEm;
    private readonly LineMetrics _metrics;
    private readonly float _xHeight;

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
        _xHeight = _font.Metrics.XHeight;
    }

    /// <summary>Gets the height of a line gap for each unit of the character cell, which spans the ascent and the descent.</summary>
    public float RelativeLineGap => _metrics.Cell > 0 ? Math.Max(0, _metrics.LineGap) / (float)_metrics.Cell : 0.0f;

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

    /// <summary>Gets the em size whose character cell is as high as a number of pixels.</summary>
    /// <param name="cellSize">The height of the character cell in pixels.</param>
    /// <returns>The size in pixels, at most three quarters of the cell, which leaves room for accented capitals and descenders.</returns>
    public float GetEmSize(float cellSize)
        => _metrics.Cell > 0 ? cellSize * MathF.Min(0.75f, (float)_unitsPerEm / _metrics.Cell) : cellSize;

    /// <summary>Finds the glyph of a code point.</summary>
    /// <param name="codepoint">The code point.</param>
    /// <returns>The index of the glyph, or zero, the glyph for missing characters, when the font lacks it.</returns>
    public ushort FindGlyph(int codepoint) => _font.GetGlyph(codepoint);

    /// <summary>Gets the distance to the next glyph in pixels.</summary>
    /// <param name="glyph">The index of the glyph.</param>
    /// <param name="emSize">The em size in pixels.</param>
    public float GetAdvance(ushort glyph, float emSize)
        => _font.GetGlyphWidths([glyph])[0] * emSize / _unitsPerEm;

    /// <summary>Gets the outline of a glyph, relative to the pen at the top of the line.</summary>
    /// <param name="glyph">The index of the glyph.</param>
    /// <param name="emSize">The em size in pixels.</param>
    /// <returns>The outline, which the caller disposes, or <see langword="null"/> when the glyph is blank.</returns>
    public SKPath? GetOutline(ushort glyph, float emSize)
    {
        SKPath? path = _font.GetGlyphPath(glyph);

        if (path is null || path.IsEmpty)
        {
            path?.Dispose();
            return null;
        }

        float scale = emSize / _unitsPerEm;
        path.Transform(SKMatrix.CreateScaleTranslation(scale, FitHeight(scale), 0.0f, MathF.Round(_metrics.GetBaseline(_unitsPerEm) * scale)));

        return path;
    }

    /// <inheritdoc/>
    public void Dispose() => _font.Dispose();

    // The vertical scale nearest to the wanted one that makes small letters a whole number of pixels high.
    private float FitHeight(float scale)
    {
        float height = _xHeight * scale;
        return height >= 1.0f ? scale * MathF.Round(height) / height : scale;
    }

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

        /// <summary>Gets the distance from the top of a line to the baseline: the line is one em high, and the space that the font asks for beyond that sticks out evenly.</summary>
        public float GetBaseline(int unitsPerEm)
            => MathF.Max(0.0f, Ascender - (Cell + LineGap - unitsPerEm) * 0.5f);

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
