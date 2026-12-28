using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using TombLib.Rendering.Graphics.Rhi;

namespace TombLib.Rendering.Graphics.Text;

/// <summary>
/// Screen-space text pass for the V2 renderer. Takes the per-frame
/// <see cref="TextLabel"/> list, projects world-anchored labels, lays the
/// glyphs out and batches every quad into one dynamic vertex buffer / draw
/// call. Backend-agnostic: it only talks to <see cref="IRhiDevice"/>.
///
/// <para>Owns the <see cref="GlyphAtlas"/>; glyph rasterisation happens lazily
/// the first time a code point is seen.</para>
/// </summary>
public sealed class TextRenderer : IDisposable
{
    private readonly IRhiDevice     _device;
    private readonly PipelineHandle _pipeline;
    private readonly BufferHandle   _viewCb;
    private readonly GlyphAtlas     _atlas;

    private readonly List<TextLabel> _projected = [];
    private BufferHandle _vb;
    private int          _vbCapacity;   // in vertices
    private byte[]       _vbCpu = [];

    private readonly BufferHandle[]        _scratchCbuf = new BufferHandle[1];
    private readonly TextureHandle[]       _scratchTex  = new TextureHandle[1];
    private readonly SamplerHandle[]       _scratchSamp = new SamplerHandle[1];
    private readonly VertexBufferBinding[] _scratchVbs  = new VertexBufferBinding[1];

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    private struct TextVertex
    {
        public Vector2 Pos;     // pixel coordinates, top-left origin
        public Vector2 Uv;
        public uint    Color;   // RGBA8
    }
    private const int Stride = 20;

    private readonly record struct InkBounds(int Left, int Top, int Right, int Bottom);

    [StructLayout(LayoutKind.Sequential, Pack = 1, Size = 256)]
    private struct ViewParams
    {
        public Vector4 InvViewport;   // xy = 2 / viewport size, z = glyph scale
    }

    // Background box colour for labels with Background set (legacy "font
    // overlay"): black, 60% opaque.
    private const uint BackgroundColor = 0x99_00_00_00u;

    public TextRenderer(IRhiDevice device)
    {
        _device = device;
        _atlas  = new GlyphAtlas(device);

        var (vs, ps) = ShaderLibrary.Load("Text");
        _pipeline = device.CreatePipeline(new PipelineDesc
        {
            VertexShader   = vs,
            FragmentShader = ps,
            VertexAttributes = new[]
            {
                new VertexAttribute("POSITION", 0, Format.R32G32_Float,   bufferSlot: 0, offset: 0),
                new VertexAttribute("TEXCOORD", 0, Format.R32G32_Float,   bufferSlot: 0, offset: 8),
                new VertexAttribute("COLOR",    0, Format.R8G8B8A8_UNorm, bufferSlot: 0, offset: 16),
            },
            VertexBufferLayouts    = new[] { new VertexBufferLayout(strideBytes: Stride) },
            Topology               = PrimitiveTopology.TriangleList,
            Rasterizer             = new RasterizerState(CullMode.None),
            // Text is an editor overlay -- always on top, no depth interaction.
            DepthStencil           = DepthStencilState.Disabled,
            BlendStates            = new[] { BlendState.AlphaBlend },
            ColorAttachmentFormats = new[] { Format.B8G8R8A8_UNorm },
            DepthAttachmentFormat  = Format.D24_UNorm_S8_UInt,
            DebugName              = "TextPipeline",
        });

        _viewCb = device.CreateBuffer(
            new BufferDesc(
                sizeBytes: Unsafe.SizeOf<ViewParams>(),
                usage:     BufferUsage.DynamicUniform,
                bindFlags: BufferBindFlags.Constant,
                debugName: "TextViewParams"),
            ReadOnlySpan<byte>.Empty);

        AllocVb(4096);
    }

    private void AllocVb(int vertexCapacity)
    {
        if (_vb.IsValid) _device.Destroy(_vb);
        _vbCapacity = vertexCapacity;
        _vbCpu = new byte[vertexCapacity * Stride];
        _vb = _device.CreateBuffer(
            new BufferDesc(
                sizeBytes: vertexCapacity * Stride,
                usage:     BufferUsage.DynamicVertex,
                bindFlags: BufferBindFlags.Vertex,
                debugName: "TextVertices"),
            ReadOnlySpan<byte>.Empty);
    }

    /// <summary>
    /// Projects labels before collecting glyphs so hidden text cannot exhaust the atlas.
    /// The returned screen labels remain valid until the next call to this method.
    /// </summary>
    public IReadOnlyList<TextLabel> PrepareVisible(IReadOnlyList<TextLabel> labels, Matrix4x4 viewProjection,
        int width, int height, OverlayFont font = default)
    {
        _projected.Clear();

        if (width <= 0 || height <= 0)
            return _projected;

        for (int i = 0; i < labels.Count; i++)
        {
            var label = labels[i];

            if (string.IsNullOrEmpty(label.Text))
                continue;

            if (label.ScreenSpace)
            {
                _projected.Add(label);
            }
            else if (Project(label.WorldPosition, viewProjection, width, height, out var anchor))
            {
                _projected.Add(TextLabel.Screen(label.Text, anchor + label.PixelOffset, label.Color, label.Background, label.Alignment, label.StaysInView));
            }
        }

        Prepare(_projected, font);
        return _projected;
    }

    /// <summary>
    /// Rasterises missing glyphs and queues their upload before drawing the labels.
    /// </summary>
    public void Prepare(IReadOnlyList<TextLabel> labels, OverlayFont font = default)
    {
        if (labels.Count == 0)
            return;

        _atlas.Configure(font);
        _atlas.RestoreResolutionIfSmall(labels);
        bool repacked = false;

        while (_atlas.Available)
        {
            _atlas.GetGlyph(' ');

            for (int i = 0; i < labels.Count; i++)
            {
                EnsureGlyphs(labels[i].Text);

                if (_atlas.Overflowed)
                    break;
            }

            // Evict old labels first. If the current set alone exceeds the atlas,
            // use smaller glyph cells and preserve the requested size in screen pixels.
            if (!_atlas.Overflowed || !_atlas.Repack(repacked))
                break;

            repacked = true;
        }

        _atlas.Flush();
    }

    /// <summary>
    /// Records the text pass. Call last in the frame (after the gizmo) so
    /// labels paint over everything. World labels are projected with
    /// <paramref name="viewProjection"/>; off-screen ones are dropped.
    /// <see cref="Prepare"/> must run before this call.
    /// </summary>
    public void Render(ICommandList cl, IReadOnlyList<TextLabel> labels,
                       Matrix4x4 viewProjection, int width, int height)
    {
        if (!_atlas.Available || labels == null || labels.Count == 0 || width <= 0 || height <= 0)
            return;

        // Build the quad stream, growing the VB if a frame needs more room.
        int n;
        for (;;)
        {
            var span = MemoryMarshal.Cast<byte, TextVertex>(_vbCpu.AsSpan());
            n = BuildVertices(span, labels, viewProjection, width, height);
            if (n <= _vbCapacity)
                break;
            AllocVb(Math.Max(n, _vbCapacity * 2));
        }
        if (n == 0)
            return;

        // Upload + draw.
        cl.UpdateBuffer(_vb, 0, new ReadOnlySpan<byte>(_vbCpu, 0, n * Stride));

        var vp = new ViewParams { InvViewport = new Vector4(2.0f / width, 2.0f / height, _atlas.Scale, 0.0f) };
        unsafe
        {
            var s = new ReadOnlySpan<byte>(&vp, sizeof(ViewParams));
            cl.UpdateBuffer(_viewCb, 0, s);
        }

        cl.SetPipeline(_pipeline);
        _scratchCbuf[0] = _viewCb;
        _scratchTex[0]  = _atlas.Texture;
        _scratchSamp[0] = _atlas.Sampler;
        cl.SetBindings(new Bindings
        {
            ConstantBuffers = _scratchCbuf,
            Textures        = _scratchTex,
            Samplers        = _scratchSamp,
        });
        _scratchVbs[0] = new VertexBufferBinding(_vb, 0);
        cl.SetVertexBuffers(_scratchVbs);
        cl.Draw(n);
    }

    public void Dispose()
    {
        if (_vb.IsValid)       _device.Destroy(_vb);
        if (_viewCb.IsValid)   _device.Destroy(_viewCb);
        if (_pipeline.IsValid) _device.Destroy(_pipeline);
        _atlas.Dispose();
    }

    // ============================================================ helpers

    [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
    private void EnsureGlyphs(string? text)
    {
        if (string.IsNullOrEmpty(text))
            return;

        var lines = text.AsSpan().EnumerateLines();

        while (lines.MoveNext())
        {
            var runes = lines.Current.EnumerateRunes();

            while (runes.MoveNext())
            {
                if (runes.Current.Value != '\t')
                    _atlas.GetGlyph(runes.Current.Value);
            }
        }
    }

    private int BuildVertices(Span<TextVertex> v, IReadOnlyList<TextLabel> labels,
                              Matrix4x4 vp, int width, int height)
    {
        int n = 0;

        // Like the classic renderer, every background box is drawn before any glyph,
        // so the box of one label never covers the text of another.
        for (int pass = 0; pass < 2; pass++)
        {
            bool boxes = pass == 0;

            for (int index = 0; index < labels.Count; index++)
            {
                var label = labels[index];

                if (string.IsNullOrEmpty(label.Text) || boxes && !label.Background)
                    continue;

                Vector2 anchor;

                if (label.ScreenSpace)
                    anchor = label.ScreenPosition;
                else if (!Project(label.WorldPosition, vp, width, height, out anchor))
                    continue;

                anchor = Vector2.Round(anchor + label.PixelOffset);

                if (label.StaysInView && Layout(v, ref n, label.Text, anchor, label.Alignment, null, out InkBounds bounds))
                    anchor += GetWayIntoView(GetBox(anchor, bounds), width, height);

                if (!boxes)
                {
                    Layout(v, ref n, label.Text, anchor, label.Alignment, PackRgba(label.Color), out _);
                }
                else if (Layout(v, ref n, label.Text, anchor, label.Alignment, null, out var ink))
                {
                    (Vector2 start, Vector2 end) = GetBox(anchor, ink);

                    EmitSolidQuad(v, ref n, start.X, start.Y, end.X - start.X, end.Y - start.Y, BackgroundColor);
                }
            }
        }

        return n;
    }

    // The classic box grows the glyph cells by two pixels and covers one more pixel on the right and on the top.
    private (Vector2 Start, Vector2 End) GetBox(Vector2 anchor, InkBounds ink)
    {
        float scale = _atlas.Scale;

        return (
            anchor + new Vector2(MathF.Round((ink.Left - 2) * scale), MathF.Round((ink.Top - 3) * scale)),
            anchor + new Vector2(MathF.Round((ink.Right + 3) * scale), MathF.Round((ink.Bottom + 2) * scale)));
    }

    // A box that is larger than the view shows its start.
    private static Vector2 GetWayIntoView((Vector2 Start, Vector2 End) box, int width, int height)
        => Vector2.Max(Vector2.Min(new Vector2(width, height) - box.End, Vector2.Zero), -box.Start);

    /// <summary>
    /// Lays a label out the way the classic GDI renderer did, in atlas pixels relative to
    /// the anchor: each line is aligned on its own, the block height is the ascent plus
    /// the spacing of the lines below the first, and a trailing line break adds no line.
    /// Emits the glyph quads when a colour is given; always returns the union of the
    /// glyph cells, which sizes the background box.
    /// </summary>
    private bool Layout(Span<TextVertex> v, ref int n, string text, Vector2 anchor, Vector2 alignment, uint? color,
                        out InkBounds ink)
    {
        float scale = _atlas.Scale;
        int tabWidth = _atlas.GetGlyph(' ').Advance * 4;
        int lineCount = CountLines(text);
        int blockHeight = (lineCount - 1) * _atlas.LineSpacing + _atlas.Ascent;
        int blockOffset = (int)(blockHeight * alignment.Y + 0.5f);
        int inkLeft = int.MaxValue, inkTop = int.MaxValue, inkRight = int.MinValue, inkBottom = int.MinValue;

        var lines = text.AsSpan().EnumerateLines();

        for (int lineIndex = 0; lineIndex < lineCount && lines.MoveNext(); lineIndex++)
        {
            var line = lines.Current;
            int penX = -(int)(MeasureLine(line, tabWidth) * alignment.X + 0.5f);
            int baseline = _atlas.Ascent - blockOffset + lineIndex * _atlas.LineSpacing;
            Glyph previous = default;

            var runes = line.EnumerateRunes();

            while (runes.MoveNext())
            {
                if (runes.Current.Value == '\t')
                {
                    penX += tabWidth;
                    previous = default;
                    continue;
                }

                Glyph glyph = _atlas.GetGlyph(runes.Current.Value);
                penX += _atlas.GetKerning(previous, glyph);
                previous = glyph;

                if (glyph.HasPixels)
                {
                    int x = penX + glyph.OffsetX;
                    int y = baseline + glyph.OffsetY;
                    inkLeft = Math.Min(inkLeft, x);
                    inkTop = Math.Min(inkTop, y);
                    inkRight = Math.Max(inkRight, x + glyph.Width);
                    inkBottom = Math.Max(inkBottom, y + glyph.Height);

                    if (color is uint packed)
                        EmitGlyphQuad(v, ref n, anchor.X + MathF.Round(x * scale), anchor.Y + MathF.Round(y * scale), glyph, packed);
                }

                penX += glyph.Advance;
            }
        }

        ink = new InkBounds(inkLeft, inkTop, inkRight, inkBottom);
        return inkLeft <= inkRight;
    }

    private static int CountLines(string text)
    {
        int count = 0;
        bool lastEmpty = false;
        var lines = text.AsSpan().EnumerateLines();

        while (lines.MoveNext())
        {
            count++;
            lastEmpty = lines.Current.IsEmpty;
        }

        // A trailing line break ends the last line instead of starting an empty one.
        return lastEmpty && count > 1 ? count - 1 : count;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
    private int MeasureLine(ReadOnlySpan<char> line, int tabWidth)
    {
        int width = 0;
        Glyph previous = default;
        var runes = line.EnumerateRunes();

        while (runes.MoveNext())
        {
            if (runes.Current.Value == '\t')
            {
                width += tabWidth;
                previous = default;
                continue;
            }

            Glyph glyph = _atlas.GetGlyph(runes.Current.Value);
            width += _atlas.GetKerning(previous, glyph) + glyph.Advance;
            previous = glyph;
        }

        return width;
    }


    [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
    private static bool Project(Vector3 world, Matrix4x4 vp, int width, int height, out Vector2 px)
    {
        // Row-vector multiply -- matches the shader's mul(VP, pos) once the
        // raw .NET row-major matrix is read column-major on the GPU.
        Vector4 clip = Vector4.Transform(new Vector4(world, 1.0f), vp);
        if (clip.W <= 1e-4f)
        {
            px = default;
            return false;
        }
        float inv = 1.0f / clip.W;
        float ndcX = clip.X * inv, ndcY = clip.Y * inv, ndcZ = clip.Z * inv;
        if (ndcZ < 0.0f || ndcZ > 1.0f) { px = default; return false; }
        px = new Vector2((ndcX * 0.5f + 0.5f) * width, (0.5f - ndcY * 0.5f) * height);
        return true;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
    private void EmitGlyphQuad(Span<TextVertex> v, ref int n, float x, float y, in Glyph g, uint color)
    {
        if (n + 6 > v.Length) { n += 6; return; }
        float inv = 1.0f / GlyphAtlas.Size;
        float u0 = g.AtlasX * inv;
        float v0 = g.AtlasY * inv;
        float u1 = (g.AtlasX + g.Width)  * inv;
        float v1 = (g.AtlasY + g.Height) * inv;
        Quad(v, ref n, x, y, g.Width * _atlas.Scale, g.Height * _atlas.Scale, u0, v0, u1, v1, color);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
    private void EmitSolidQuad(Span<TextVertex> v, ref int n, float x, float y,
                               float w, float h, uint color)
    {
        if (n + 6 > v.Length) { n += 6; return; }
        Vector2 uv = _atlas.SolidUv;
        Quad(v, ref n, x, y, w, h, uv.X, uv.Y, uv.X, uv.Y, color);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
    private static void Quad(Span<TextVertex> v, ref int n, float x, float y, float w, float h,
                             float u0, float v0, float u1, float v1, uint color)
    {
        var p00 = new TextVertex { Pos = new Vector2(x,     y),     Uv = new Vector2(u0, v0), Color = color };
        var p10 = new TextVertex { Pos = new Vector2(x + w, y),     Uv = new Vector2(u1, v0), Color = color };
        var p11 = new TextVertex { Pos = new Vector2(x + w, y + h), Uv = new Vector2(u1, v1), Color = color };
        var p01 = new TextVertex { Pos = new Vector2(x,     y + h), Uv = new Vector2(u0, v1), Color = color };
        v[n++] = p00; v[n++] = p10; v[n++] = p11;
        v[n++] = p00; v[n++] = p11; v[n++] = p01;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
    private static uint PackRgba(Vector4 c)
    {
        uint r = (uint)Math.Clamp((int)(c.X * 255.0f + 0.5f), 0, 255);
        uint g = (uint)Math.Clamp((int)(c.Y * 255.0f + 0.5f), 0, 255);
        uint b = (uint)Math.Clamp((int)(c.Z * 255.0f + 0.5f), 0, 255);
        uint a = (uint)Math.Clamp((int)(c.W * 255.0f + 0.5f), 0, 255);
        return r | (g << 8) | (b << 16) | (a << 24);
    }
}
