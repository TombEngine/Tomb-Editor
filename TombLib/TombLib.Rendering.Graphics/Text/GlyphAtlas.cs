#nullable enable

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Numerics;
using System.Text;
using SkiaSharp;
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
    /// <summary>Glyph index in the primary font, or zero for a glyph that a fallback font draws.</summary>
    internal ushort PrimaryGlyph;
}

/// <summary>
/// Cross-platform dynamic glyph atlas for the text pass. Glyphs are rasterised on
/// demand with SkiaSharp from the outlines of the installed fonts, so every backend and
/// operating system draws the same text.
///
/// <para>The layout follows GDI, which the classic renderer used: a whole pixel size per
/// em, the ascent and descent from the font's VDMX table, whole-pixel advances from its
/// hdmx table and pair kerning from its kern table. The baseline and the top of each
/// glyph are moved to pixel rows, so horizontal edges stay sharp.</para>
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
    private const int Stripes = 3;  // subpixels of a texel, from left to right
    private const int SamplesPerStripe = 2;  // samples across a subpixel that glyphs are drawn with
    private const int SamplesPerRow = 4;  // samples down a texel that glyphs are drawn with

    private readonly IRhiDevice _device;
    private readonly byte[]     _pixels = new byte[Size * Size * 4];
    private readonly Dictionary<int, Glyph> _glyphs = [];

    private OverlayFont _style;
    private float _rasterSize;
    private int _restoreThreshold;
    private HashSet<int>? _visibleGlyphs;

    private GlyphFontSet? _fonts;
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
        _glyphs.Clear();

        _fonts?.Dispose();
        _fonts = GlyphFontSet.Create(_style with { PixelSize = rasterSize });

        Available = _fonts is not null;
        Ascent = _fonts?.Ascent ?? (int)rasterSize;
        LineSpacing = _fonts?.LineSpacing ?? (int)rasterSize;
    }

    // ------------------------------------------------------------- glyphs

    /// <summary>Returns the cached glyph for a code point, rasterising it on first use.</summary>
    public Glyph GetGlyph(int codepoint)
    {
        if (_glyphs.TryGetValue(codepoint, out Glyph glyph))
            return glyph;

        if (Overflowed)
            return default;

        glyph = _fonts is not null && Rune.IsValid(codepoint) ? Rasterize(_fonts, codepoint) : default;
        _glyphs[codepoint] = glyph;
        return glyph;
    }

    /// <summary>Returns the kerning between two glyphs in whole pixels.</summary>
    public int GetKerning(in Glyph left, in Glyph right)
        => _fonts is null || left.PrimaryGlyph == 0 || right.PrimaryGlyph == 0 ? 0 : _fonts.GetKerning(left.PrimaryGlyph, right.PrimaryGlyph);

    private Glyph Rasterize(GlyphFontSet fonts, int codepoint)
    {
        using SKPath? outline = fonts.GetOutline(codepoint, out int advance, out ushort primaryGlyph);
        var result = new Glyph { Advance = advance, PrimaryGlyph = primaryGlyph };

        if (outline is null)
            return result;

        SKRect bounds = outline.TightBounds;
        int left = (int)MathF.Floor(bounds.Left);
        int top = (int)MathF.Floor(bounds.Top);
        int width = (int)MathF.Ceiling(bounds.Right) - left + Pad * 2;
        int height = (int)MathF.Ceiling(bounds.Bottom) - top + Pad * 2;

        if (bounds.IsEmpty || width > Size || height > Size)
            return result;

        if (!PlaceInShelf(width, height, out int atlasX, out int atlasY))
        {
            Overflowed = true;
            return result;
        }

        byte[] stripes = RasterizeStripes(outline, Pad - left, Pad - top, width, height);

        for (int y = 0; y < height; y++)
        {
            ReadOnlySpan<byte> row = stripes.AsSpan(y * width * Stripes, width * Stripes);
            int destination = ((atlasY + y) * Size + atlasX) * 4;

            for (int x = 0; x < row.Length; x += Stripes)
            {
                // Each channel averages the three subpixels centred on its stripe, which
                // keeps colour fringes to one subpixel on either side of an edge.
                int previous = x == 0 ? 0 : row[x - 1];
                int next = x + Stripes == row.Length ? 0 : row[x + Stripes];
                int red = row[x], green = row[x + 1], blue = row[x + 2];
                byte gray = (byte)((red + green + blue + 1) / 3);
                _pixels[destination++] = (byte)((previous + red + green + 1) / 3);
                _pixels[destination++] = gray;
                _pixels[destination++] = (byte)((green + blue + next + 1) / 3);
                _pixels[destination++] = gray;
            }
        }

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

    // Draws an outline at an offset and returns how much of each third of a pixel it covers. Skia divides a pixel into few samples, which
    // is coarse for glyphs of this size, so the outline is drawn larger and each block of pixels averaged.
    private static unsafe byte[] RasterizeStripes(SKPath outline, float offsetX, float offsetY, int width, int height)
    {
        int stripesPerRow = width * Stripes;
        int stride = stripesPerRow * SamplesPerStripe;
        byte[] samples = new byte[stride * height * SamplesPerRow];

        fixed (byte* pixels = samples)
        {
            using var surface = SKSurface.Create(new SKImageInfo(stride, height * SamplesPerRow, SKColorType.Alpha8, SKAlphaType.Premul), (IntPtr)pixels, stride);
            using var paint = new SKPaint { IsAntialias = true };

            surface.Canvas.Scale(Stripes * SamplesPerStripe, SamplesPerRow);
            surface.Canvas.Translate(offsetX, offsetY);
            surface.Canvas.DrawPath(outline, paint);
            surface.Flush();
        }

        const int blockSize = SamplesPerStripe * SamplesPerRow;
        byte[] stripes = new byte[stripesPerRow * height];

        for (int i = 0; i < stripes.Length; i++)
        {
            int start = i / stripesPerRow * SamplesPerRow * stride + i % stripesPerRow * SamplesPerStripe;
            int sum = 0;

            for (int row = 0; row < SamplesPerRow; row++)
            {
                foreach (byte sample in samples.AsSpan(start + row * stride, SamplesPerStripe))
                    sum += sample;
            }

            stripes[i] = (byte)((sum + blockSize / 2) / blockSize);
        }

        return stripes;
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

        _fonts?.Dispose();
        _fonts = null;
    }
}
