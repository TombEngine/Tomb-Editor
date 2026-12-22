using System;
using System.Collections.Generic;
using System.Numerics;
using SixLabors.Fonts;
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
    /// <summary>Glyph cell size in texels (includes a 1px filter margin).</summary>
    public int Width, Height;
    /// <summary>Pixel offset from the pen origin / line top to the cell's top-left.</summary>
    public float OffsetX, OffsetY;
    /// <summary>Horizontal advance to the next glyph, in pixels.</summary>
    public float Advance;
    /// <summary>False for whitespace / non-printing code points (no quad emitted).</summary>
    public bool HasPixels;
}

/// <summary>
/// Cross-platform dynamic glyph atlas for the V2 text pass. Glyphs are
/// rasterised on demand with SixLabors (fully managed -- no GDI, no native
/// binaries) so non-Latin scripts work the same on every backend / OS.
///
/// <para>RGB stores filtered subpixel coverage. Alpha stores grayscale coverage.
/// A 4x4 fully-opaque block sits at (0,0) so the text pipeline can draw the
/// legacy "font overlay" background box by sampling <see cref="SolidUv"/>.</para>
///
/// <para>Only changed texels are uploaded. Overflow clears the atlas and restarts packing.</para>
/// </summary>
public sealed class GlyphAtlas : IDisposable
{
    /// <summary>Atlas texture dimensions (square).</summary>
    public const int Size = 1024;
    private const float DefaultSize = 16.0f;
    private OverlayFont _style;
    private float _rasterSize;
    private int _restoreThreshold;
    private HashSet<int>? _visibleGlyphs;
    internal bool Overflowed { get; private set; }
    internal float Scale { get; private set; } = 1.0f;

    private const int Pad        = 1;  // filter margin around each glyph
    private const int SolidBlock = 4;  // size of the opaque texel block at (0,0)

    private readonly IRhiDevice _device;
    private readonly byte[]     _pixels = new byte[Size * Size * 4];
    private readonly Dictionary<int, Glyph> _glyphs = new();

    private Font?         _font;
    private FontFamily[]  _fallbacks = Array.Empty<FontFamily>();
    private TextureHandle _texture;
    private SamplerHandle _sampler;
    private Rectangle _dirty;

    // Shelf packer cursor.
    private int _shelfX, _shelfY, _shelfH;

    /// <summary>False when no usable system font was found -- the renderer then skips text.</summary>
    public bool Available { get; private set; }
    /// <summary>Vertical distance between consecutive text lines, in pixels.</summary>
    public float LineHeight { get; private set; } = DefaultSize * 1.3f;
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
        // Point sampling: glyph quads are emitted 1:1 (one atlas texel per
        // screen pixel) at integer positions, so nearest filtering reproduces
        // the rasterised (already anti-aliased) glyph exactly. Linear
        // filtering blurs it whenever the quad lands even a fraction of a
        // pixel off the texel grid.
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
        ResetFont(MathF.Min(_style.PixelSize, Size / 8.0f));
    }

    internal bool Repack(bool reduceSize)
    {
        if (reduceSize && _rasterSize <= 4.0f)
            return false;

        // Leave headroom for wider glyphs and avoid repacking a crowded frame repeatedly.
        if (reduceSize && _restoreThreshold == 0)
            _restoreThreshold = _glyphs.Count / 2;

        ResetFont(reduceSize ? _rasterSize * 0.5f : _rasterSize);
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
        LineHeight = rasterSize * 1.3f;

        try
        {
            InitFont(_style with { PixelSize = rasterSize });
            Available = _font is not null;
        }
        catch (FontException)
        {
            Available = false;
        }
    }

    private void InitFont(OverlayFont style)
    {
        // Preferred UI fonts (Latin / Cyrillic / Greek). First match wins.
        string[] preferred =
        {
            "Segoe UI", "Tahoma", "Arial", "Helvetica Neue", "Helvetica",
            "DejaVu Sans", "Liberation Sans", "Noto Sans", "Verdana",
        };
        FontFamily family = default;
        bool found = !string.IsNullOrWhiteSpace(style.Family) && SystemFonts.TryGet(style.Family, out family);

        if (!found)
        {
            foreach (string name in preferred)
            {
                if (SystemFonts.TryGet(name, out family))
                {
                    found = true;
                    break;
                }
            }
        }

        if (!found)
        {
            using var families = SystemFonts.Families.GetEnumerator();

            if (!families.MoveNext())
                return;

            family = families.Current;
        }

        // The editor stores the height of a character cell, including ascent and descent.
        var face = style.Bold ? FontStyle.Bold : FontStyle.Regular;
        _font = family.CreateFont(style.PixelSize, face);
        var metrics = _font.FontMetrics;
        var horizontal = metrics.HorizontalMetrics;
        int cell = horizontal.Ascender - horizontal.Descender;
        LineHeight = style.PixelSize;

        if (cell > 0)
        {
            // Compact fallback faces can fill the entire cell with accented capitals and descenders.
            float emSize = style.PixelSize * MathF.Min(0.75f, (float)metrics.UnitsPerEm / cell);
            _font = family.CreateFont(emSize, face);
            LineHeight += MathF.Round(style.PixelSize * Math.Max(0, (int)horizontal.LineGap) / cell);
        }

        // Fallback families for code points the primary font lacks -- chiefly
        // CJK, but also anything else SixLabors needs to fill in. Drawing /
        // measuring automatically walks this list per glyph.
        string[] fallbackNames =
        {
            "Microsoft YaHei", "Yu Gothic UI", "Yu Gothic", "Meiryo", "MS Gothic",
            "Malgun Gothic", "SimSun", "Microsoft JhengHei",
            "Noto Sans CJK SC", "Noto Sans CJK JP", "Noto Sans CJK KR",
            "Noto Sans SC", "Noto Sans JP", "Noto Sans KR", "Noto Sans",
            "PingFang SC", "Hiragino Sans", "WenQuanYi Zen Hei",
            "Arial Unicode MS", "DejaVu Sans",
        };
        var list = new List<FontFamily>();
        foreach (string name in fallbackNames)
            if (SystemFonts.TryGet(name, out FontFamily fam)) list.Add(fam);
        _fallbacks = list.ToArray();
    }

    private RichTextOptions MakeOptions(Vector2 origin) => new(_font!)
    {
        FallbackFontFamilies = _fallbacks,
        HintingMode          = HintingMode.Standard,
        Origin               = origin,
    };

    // ------------------------------------------------------------- glyphs

    /// <summary>Returns the cached glyph for a code point, rasterising it on first use.</summary>
    public Glyph GetGlyph(int codepoint)
    {
        if (_glyphs.TryGetValue(codepoint, out Glyph g))
            return g;
        if (Overflowed)
            return default;

        g = Available ? Rasterize(codepoint) : default;
        _glyphs[codepoint] = g;
        return g;
    }

    private Glyph Rasterize(int codepoint)
    {
        string s;
        try { s = char.ConvertFromUtf32(codepoint); }
        catch { return default; }

        RichTextOptions measure = MakeOptions(Vector2.Zero);
        FontRectangle bounds  = TextMeasurer.MeasureBounds(s, measure);
        FontRectangle advance = TextMeasurer.MeasureAdvance(s, measure);
        float adv = advance.Width;

        // Keep the baseline on the same pixel grid for every glyph in a line.
        int left = (int)MathF.Floor(bounds.Left);
        int top = (int)MathF.Floor(bounds.Top);
        int iw = (int)MathF.Ceiling(bounds.Right) - left;
        int ih = (int)MathF.Ceiling(bounds.Bottom) - top;

        if (iw <= 0 || ih <= 0 || bounds.IsEmpty || float.IsNaN(bounds.Width))
            return new Glyph { Advance = adv, HasPixels = false };

        int cw = iw + Pad * 2;
        int ch = ih + Pad * 2;
        if (cw > Size || ch > Size)
            return new Glyph { Advance = adv, HasPixels = false };

        // Sample horizontal thirds without changing the layout or vertical hinting.
        using var img = new Image<Rgba32>(cw * 3, ch);
        var options = new DrawingOptions { Transform = Matrix3x2.CreateScale(3.0f, 1.0f) };
        RichTextOptions draw = MakeOptions(new Vector2(Pad - left, Pad - top));

        try
        {
            img.Mutate(ctx => ctx.DrawText(options, draw, s, new SolidBrush(Color.White), null));
        }
        catch
        {
            return new Glyph { Advance = adv, HasPixels = false };
        }

        if (!PlaceInShelf(cw, ch, out int ax, out int ay))
        {
            Overflowed = true;
            return new Glyph { Advance = adv, HasPixels = false };
        }

        img.ProcessPixelRows(rows =>
        {
            for (int y = 0; y < ch; y++)
            {
                Span<Rgba32> row = rows.GetRowSpan(y);
                int dst = ((ay + y) * Size + ax) * 4;
                for (int x = 0; x < row.Length; x += 3)
                {
                    // A pixel-wide box filter limits colour fringes on vertical edges.
                    int leftSample = x == 0 ? 0 : row[x - 1].A;
                    int rightSample = x + 3 == row.Length ? 0 : row[x + 3].A;
                    int center = row[x + 1].A;
                    byte gray = (byte)((row[x].A + center + row[x + 2].A + 1) / 3);
                    _pixels[dst++] = (byte)((leftSample + row[x].A + center + 1) / 3);
                    _pixels[dst++] = gray;
                    _pixels[dst++] = (byte)((center + row[x + 2].A + rightSample + 1) / 3);
                    _pixels[dst++] = gray;
                }
            }
        });
        var region = new Rectangle(ax, ay, cw, ch);
        _dirty = _dirty.IsEmpty ? region : Rectangle.Union(_dirty, region);

        return new Glyph
        {
            AtlasX  = ax, AtlasY = ay, Width = cw, Height = ch,
            OffsetX = left - Pad, OffsetY = top - Pad,
            Advance = adv, HasPixels = true,
        };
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

    private void ResetShelf() { _shelfX = SolidBlock; _shelfY = 0; _shelfH = SolidBlock; }

    private bool PlaceInShelf(int w, int h, out int x, out int y)
    {
        if (_shelfX + w > Size) { _shelfX = 0; _shelfY += _shelfH; _shelfH = 0; }
        if (_shelfY + h > Size) { x = y = 0; return false; }
        x = _shelfX; y = _shelfY;
        _shelfX += w;
        if (h > _shelfH) _shelfH = h;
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
            for (int x = 0; x < SolidBlock; x++)
            {
                int o = (y * Size + x) * 4;
                _pixels[o] = _pixels[o + 1] = _pixels[o + 2] = _pixels[o + 3] = 255;
            }
    }

    public void Dispose()
    {
        if (_texture.IsValid) _device.Destroy(_texture);
        if (_sampler.IsValid) _device.Destroy(_sampler);
    }
}
