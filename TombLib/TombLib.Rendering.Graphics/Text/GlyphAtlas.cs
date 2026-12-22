using System;
using System.Collections.Generic;
using System.Numerics;
using System.Text;
using SixLabors.Fonts;
using SixLabors.Fonts.Unicode;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Drawing.Processing;
using SixLabors.ImageSharp.PixelFormats;
using SixLabors.ImageSharp.Processing;
using TombLib.Rendering.Graphics.Rhi;

namespace TombLib.Rendering.Graphics.Text;

/// <summary>One rasterised glyph: its rectangle in the atlas plus layout metrics.</summary>
public struct Glyph
{
    /// <summary>Top-left of the glyph cell inside the atlas texture, in texels.</summary>
    public int AtlasX, AtlasY;
    /// <summary>Glyph cell size in texels (includes a 1px margin on every side).</summary>
    public int Width, Height;
    /// <summary>Offset from the pen position on the baseline to the cell's top-left, in pixels.</summary>
    public int OffsetX, OffsetY;
    /// <summary>Horizontal advance to the next glyph, in whole pixels.</summary>
    public int Advance;
    /// <summary>False for whitespace / non-printing code points (no quad emitted).</summary>
    public bool HasPixels;
    /// <summary>Glyph index in the primary font, or <c>-1</c> for a glyph that a fallback font draws.</summary>
    internal int PrimaryGlyphId;
}

/// <summary>
/// Cross-platform dynamic glyph atlas for the text pass. Glyphs are rasterised on
/// demand with SixLabors (fully managed, no native text stack) so every backend and
/// operating system draws the same text.
///
/// <para>The layout follows GDI, which the classic renderer used: a whole pixel size per
/// em, the ascent and descent from the font's VDMX table, whole-pixel advances from its
/// hdmx table and pair kerning from its kern table. Each glyph is hinted with its
/// baseline on a pixel row, so stems and bars land on the pixel grid.</para>
///
/// <para>RGB stores ClearType-style subpixel coverage: each glyph is rasterised at three
/// times the horizontal resolution and every colour channel averages the three subpixels
/// centred on its own stripe. Alpha stores grayscale coverage. A 4x4 fully-opaque block
/// sits at (0,0) so the text pipeline can draw the background box by sampling
/// <see cref="SolidUv"/>.</para>
///
/// <para>Only changed texels are uploaded. Overflow clears the atlas and restarts packing.</para>
/// </summary>
public sealed class GlyphAtlas : IDisposable
{
    /// <summary>Atlas texture dimensions (square).</summary>
    public const int Size = 1024;
    private const float DefaultSize = 16.0f;
    private const int Pad        = 1;  // margin around each glyph
    private const int SolidBlock = 4;  // size of the opaque texel block at (0,0)

    // Preferred UI fonts (Latin / Cyrillic / Greek). First match wins.
    private static readonly string[] s_preferredFamilies =
    [
        "Segoe UI", "Tahoma", "Arial", "Helvetica Neue", "Helvetica",
        "DejaVu Sans", "Liberation Sans", "Noto Sans", "Verdana",
    ];

    // Fallback families for code points the primary font lacks, chiefly CJK.
    private static readonly string[] s_fallbackFamilies =
    [
        "Microsoft YaHei", "Yu Gothic UI", "Yu Gothic", "Meiryo", "MS Gothic",
        "Malgun Gothic", "SimSun", "Microsoft JhengHei",
        "Noto Sans CJK SC", "Noto Sans CJK JP", "Noto Sans CJK KR",
        "Noto Sans SC", "Noto Sans JP", "Noto Sans KR", "Noto Sans",
        "PingFang SC", "Hiragino Sans", "WenQuanYi Zen Hei",
        "Arial Unicode MS", "DejaVu Sans",
    ];

    private readonly IRhiDevice _device;
    private readonly byte[]     _pixels = new byte[Size * Size * 4];
    private readonly Dictionary<int, Glyph> _glyphs = [];
    private readonly Dictionary<long, int> _kerning = [];
    private readonly Dictionary<int, SixLabors.Fonts.Glyph> _primaryGlyphs = [];

    private OverlayFont _style;
    private float _rasterSize;
    private int _restoreThreshold;
    private HashSet<int>? _visibleGlyphs;

    private Font? _font;
    private Font[] _fallbacks = [];
    private DeviceFontMetrics _deviceMetrics = DeviceFontMetrics.Empty;
    private int _pixelsPerEm;
    private TextureHandle _texture;
    private SamplerHandle _sampler;
    private Rectangle _dirty;

    // Shelf packer cursor.
    private int _shelfX, _shelfY, _shelfH;

    internal bool Overflowed { get; private set; }
    /// <summary>Screen pixels per atlas texel: 1 unless a crowded frame forced smaller glyph cells.</summary>
    internal float Scale { get; private set; } = 1.0f;

    /// <summary>False when no usable system font was found -- the renderer then skips text.</summary>
    public bool Available { get; private set; }
    /// <summary>Distance from the top of a line to its baseline, in atlas pixels.</summary>
    public int Ascent { get; private set; }
    /// <summary>Vertical distance between consecutive baselines, in atlas pixels.</summary>
    public int LineSpacing { get; private set; } = (int)DefaultSize;
    /// <summary>Current atlas texture (valid after <see cref="Flush"/>).</summary>
    public TextureHandle Texture => _texture;
    public SamplerHandle Sampler => _sampler;
    /// <summary>UV of the opaque texel used for background boxes.</summary>
    public Vector2 SolidUv => new(SolidBlock * 0.5f / Size, SolidBlock * 0.5f / Size);

    public GlyphAtlas(IRhiDevice device)
    {
        _device = device;

        FillSolidBlock();
        ResetShelf();

        Configure(default);

        _texture = CreateTexture();
        // Glyph quads are emitted 1:1 (one atlas texel per screen pixel) at integer
        // positions, so nearest filtering reproduces the rasterised glyph exactly.
        _sampler = _device.CreateSampler(new SamplerDesc(FilterMode.Nearest, AddressMode.Clamp));
    }

    // ----------------------------------------------------------- font setup

    internal void Configure(OverlayFont style)
    {
        if (style.PixelSize <= 0.0f || !float.IsFinite(style.PixelSize))
            style = style with { PixelSize = DefaultSize };

        if (_style == style)
            return;

        _style = style;
        RestoreResolution();
    }

    internal void RestoreResolutionIfSmall(IReadOnlyList<TextLabel> labels)
    {
        if (_restoreThreshold == 0)
            return;

        // Atlas pressure depends on distinct glyphs, even when many labels repeat the same text.
        _visibleGlyphs ??= [];
        _visibleGlyphs.Clear();
        _visibleGlyphs.Add(' ');

        for (int i = 0; i < labels.Count; i++)
        {
            var lines = labels[i].Text.AsSpan().EnumerateLines();

            while (lines.MoveNext())
            {
                var runes = lines.Current.EnumerateRunes();

                while (runes.MoveNext())
                {
                    int codepoint = runes.Current.Value;

                    if (codepoint != '\t' && _visibleGlyphs.Add(codepoint) && _visibleGlyphs.Count > _restoreThreshold)
                        return;
                }
            }
        }

        RestoreResolution();
    }

    private void RestoreResolution()
    {
        _restoreThreshold = 0;
        ResetFont(MathF.Min(MathF.Round(_style.PixelSize), Size / 8.0f));
    }

    internal bool Repack(bool reduceSize)
    {
        if (reduceSize && _rasterSize <= 4.0f)
            return false;

        // Leave headroom for wider glyphs and avoid repacking a crowded frame repeatedly.
        if (reduceSize && _restoreThreshold == 0)
            _restoreThreshold = _glyphs.Count / 2;

        ResetFont(reduceSize ? MathF.Round(_rasterSize * 0.5f) : _rasterSize);
        return Available;
    }

    private void ResetFont(float rasterSize)
    {
        if (_texture.IsValid)
            ClearAtlas();

        Overflowed = false;
        _rasterSize = rasterSize;
        Scale = _style.PixelSize / rasterSize;
        _font = null;
        _glyphs.Clear();
        _kerning.Clear();
        _primaryGlyphs.Clear();

        try
        {
            InitFont(_style.Family, (int)rasterSize, _style.Bold);
            Available = _font is not null;
        }
        catch (FontException)
        {
            Available = false;
        }
    }

    private void InitFont(string? familyName, int cellHeight, bool bold)
    {
        FontFamily family = default;
        bool found = !string.IsNullOrWhiteSpace(familyName) && SystemFonts.TryGet(familyName, out family);

        for (int i = 0; !found && i < s_preferredFamilies.Length; i++)
            found = SystemFonts.TryGet(s_preferredFamilies[i], out family);

        if (!found)
        {
            using var families = SystemFonts.Families.GetEnumerator();

            if (!families.MoveNext())
                return;

            family = families.Current;
        }

        // The editor stores the height of a character cell, ascent plus descent, like a
        // positive GDI font height. GDI resolves it to a whole pixel size per em.
        var face = bold ? FontStyle.Bold : FontStyle.Regular;
        var font = family.CreateFont(cellHeight, face);
        var metrics = font.FontMetrics;
        var horizontal = metrics.HorizontalMetrics;
        int unitsPerEm = metrics.UnitsPerEm;
        int cell = Math.Max(1, horizontal.Ascender - horizontal.Descender);

        _deviceMetrics = font.TryGetPath(out string? path) ? DeviceFontMetrics.Load(path) : DeviceFontMetrics.Empty;

        if (_deviceMetrics.TryGetVertical(cellHeight, out int pixelsPerEm, out int ascent, out int descent))
        {
            _pixelsPerEm = pixelsPerEm;
            Ascent = ascent;
            LineSpacing = ascent + descent;
        }
        else
        {
            // Compact fallback faces can fill the entire cell with accented capitals and descenders.
            _pixelsPerEm = Math.Max(1, (int)MathF.Round(cellHeight * MathF.Min(0.75f, (float)unitsPerEm / cell)));
            Ascent = Math.Min(cellHeight, (int)MathF.Round((float)horizontal.Ascender * _pixelsPerEm / unitsPerEm));
            LineSpacing = cellHeight;
        }

        // GDI adds the line gap as external leading.
        LineSpacing += (int)MathF.Round(Math.Max(0.0f, horizontal.LineGap) * _pixelsPerEm / unitsPerEm);
        _font = family.CreateFont(_pixelsPerEm, face);

        var fallbacks = new List<Font>();

        foreach (string name in s_fallbackFamilies)
        {
            if (SystemFonts.TryGet(name, out FontFamily fallback) && fallback != family)
                fallbacks.Add(fallback.CreateFont(_pixelsPerEm, face));
        }

        _fallbacks = [.. fallbacks];
    }

    // ------------------------------------------------------------- glyphs

    /// <summary>Returns the cached glyph for a code point, rasterising it on first use.</summary>
    public Glyph GetGlyph(int codepoint)
    {
        if (_glyphs.TryGetValue(codepoint, out Glyph glyph))
            return glyph;

        if (Overflowed)
            return default;

        glyph = _font is not null ? Rasterize(_font, codepoint) : default;
        _glyphs[codepoint] = glyph;
        return glyph;
    }

    /// <summary>Returns the kerning between two glyphs in whole pixels.</summary>
    public int GetKerning(in Glyph left, in Glyph right)
    {
        if (left.PrimaryGlyphId <= 0 || right.PrimaryGlyphId <= 0 || _font is null)
            return 0;

        long key = (long)left.PrimaryGlyphId << 32 | (uint)right.PrimaryGlyphId;

        if (_kerning.TryGetValue(key, out int kerning))
            return kerning;

        if (_deviceMetrics.HasKerningTable)
        {
            kerning = _deviceMetrics.TryGetKerning(left.PrimaryGlyphId, right.PrimaryGlyphId, out int units)
                ? (int)MathF.Round((float)units * _pixelsPerEm / _font.FontMetrics.UnitsPerEm)
                : 0;
        }
        else if (_primaryGlyphs.TryGetValue(left.PrimaryGlyphId, out var first) && _primaryGlyphs.TryGetValue(right.PrimaryGlyphId, out var second)
            && _font.TryGetKerningOffset(first, second, 72.0f, out Vector2 offset))
        {
            kerning = (int)MathF.Round(offset.X);
        }

        _kerning[key] = kerning;
        return kerning;
    }

    private Font ResolveFont(Font primary, int codepoint, out int primaryGlyphId)
    {
        primaryGlyphId = -1;
        var codePoint = new CodePoint(codepoint);

        if (primary.TryGetGlyphs(codePoint, out var glyphs) && glyphs.Count > 0 && glyphs[0].GlyphMetrics.GlyphType != GlyphType.Fallback)
        {
            primaryGlyphId = glyphs[0].GlyphMetrics.GlyphId;
            _primaryGlyphs.TryAdd(primaryGlyphId, glyphs[0]);
            return primary;
        }

        foreach (var fallback in _fallbacks)
        {
            if (fallback.TryGetGlyphs(codePoint, out glyphs) && glyphs.Count > 0 && glyphs[0].GlyphMetrics.GlyphType != GlyphType.Fallback)
                return fallback;
        }

        // Nothing draws it: show the primary font's missing-glyph box, as GDI does.
        return primary;
    }

    private Glyph Rasterize(Font primary, int codepoint)
    {
        if (!Rune.IsValid(codepoint))
            return default;

        string text = char.ConvertFromUtf32(codepoint);
        Font font = ResolveFont(primary, codepoint, out int primaryGlyphId);
        var measure = new RichTextOptions(font) { HintingMode = HintingMode.Standard };
        int advance;

        if (primaryGlyphId < 0 || !_deviceMetrics.TryGetAdvance(_pixelsPerEm, primaryGlyphId, out advance))
            advance = (int)MathF.Round(TextMeasurer.MeasureAdvance(text, measure).Width);

        var result = new Glyph { Advance = advance, PrimaryGlyphId = primaryGlyphId };
        FontRectangle bounds = TextMeasurer.MeasureBounds(text, measure);

        if (bounds.IsEmpty || !float.IsFinite(bounds.Width) || bounds.Width <= 0.0f || bounds.Height <= 0.0f)
            return result;

        // SixLabors puts the baseline below the top of the line box by the ascender, less
        // half of the line height beyond the em. Hinting snaps the outline relative to that
        // baseline, so the baseline itself has to land on a pixel row.
        var horizontal = font.FontMetrics.HorizontalMetrics;
        float unitsToPixels = font.Size / font.FontMetrics.UnitsPerEm;
        float baseline = (horizontal.Ascender - (horizontal.LineHeight - font.FontMetrics.UnitsPerEm) * 0.5f) * unitsToPixels;

        int left = (int)MathF.Floor(bounds.Left);
        int top = (int)MathF.Floor(bounds.Top - baseline);
        int width = (int)MathF.Ceiling(bounds.Right) - left + Pad * 2;
        int height = (int)MathF.Ceiling(bounds.Bottom - baseline) - top + Pad * 2;

        if (width > Size || height > Size)
            return result;

        // Sample horizontal thirds without changing the layout or the vertical hinting.
        using var image = new Image<Rgba32>(width * 3, height);
        var drawing = new DrawingOptions { Transform = Matrix3x2.CreateScale(3.0f, 1.0f) };
        var draw = new RichTextOptions(measure) { Origin = new Vector2(Pad - left, Pad - top - baseline) };

        try
        {
            image.Mutate(context => context.DrawText(drawing, draw, text, new SolidBrush(Color.White), null));
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            return result;
        }

        if (!PlaceInShelf(width, height, out int atlasX, out int atlasY))
        {
            Overflowed = true;
            return result;
        }

        image.ProcessPixelRows(rows =>
        {
            for (int y = 0; y < height; y++)
            {
                Span<Rgba32> row = rows.GetRowSpan(y);
                int destination = ((atlasY + y) * Size + atlasX) * 4;

                for (int x = 0; x < row.Length; x += 3)
                {
                    // Each channel averages the three subpixels centred on its stripe, which
                    // keeps colour fringes to one subpixel on either side of an edge.
                    int previous = x == 0 ? 0 : row[x - 1].A;
                    int next = x + 3 == row.Length ? 0 : row[x + 3].A;
                    int red = row[x].A, green = row[x + 1].A, blue = row[x + 2].A;
                    byte gray = (byte)((red + green + blue + 1) / 3);
                    _pixels[destination++] = (byte)((previous + red + green + 1) / 3);
                    _pixels[destination++] = gray;
                    _pixels[destination++] = (byte)((green + blue + next + 1) / 3);
                    _pixels[destination++] = gray;
                }
            }
        });

        var region = new Rectangle(atlasX, atlasY, width, height);
        _dirty = _dirty.IsEmpty ? region : Rectangle.Union(_dirty, region);

        result.AtlasX = atlasX;
        result.AtlasY = atlasY;
        result.Width = width;
        result.Height = height;
        result.OffsetX = left - Pad;
        result.OffsetY = top - Pad;
        result.HasPixels = true;
        return result;
    }

    /// <summary>Uploads the region containing the glyphs added since the previous draw.</summary>
    public void Flush()
    {
        if (_dirty.IsEmpty)
            return;

        int offset = (_dirty.Y * Size + _dirty.X) * 4;
        _device.UpdateTexture(_texture, 0, _dirty.X, _dirty.Y, _dirty.Width, _dirty.Height, Size * 4, _pixels.AsSpan(offset));
        _dirty = default;
    }

    // ------------------------------------------------------------ packing

    private TextureHandle CreateTexture() => _device.CreateTexture(
        new TextureDesc(TextureKind.Texture2D, Size, Size, Format.R8G8B8A8_UNorm,
                        TextureBindFlags.ShaderResource, debugName: "GlyphAtlas"),
        _pixels);

    private void ResetShelf()
    {
        _shelfX = SolidBlock;
        _shelfY = 0;
        _shelfH = SolidBlock;
    }

    private bool PlaceInShelf(int width, int height, out int x, out int y)
    {
        if (_shelfX + width > Size)
        {
            _shelfX = 0;
            _shelfY += _shelfH;
            _shelfH = 0;
        }

        if (_shelfY + height > Size)
        {
            x = y = 0;
            return false;
        }

        x = _shelfX;
        y = _shelfY;
        _shelfX += width;
        _shelfH = Math.Max(_shelfH, height);
        return true;
    }

    private void ClearAtlas()
    {
        _dirty = new Rectangle(0, 0, Size, Size);
        _glyphs.Clear();
        Array.Clear(_pixels, 0, _pixels.Length);
        FillSolidBlock();
        ResetShelf();
    }

    private void FillSolidBlock()
    {
        for (int y = 0; y < SolidBlock; y++)
        {
            for (int x = 0; x < SolidBlock; x++)
            {
                int offset = (y * Size + x) * 4;
                _pixels[offset] = _pixels[offset + 1] = _pixels[offset + 2] = _pixels[offset + 3] = 255;
            }
        }
    }

    public void Dispose()
    {
        if (_texture.IsValid)
            _device.Destroy(_texture);

        if (_sampler.IsValid)
            _device.Destroy(_sampler);
    }
}
