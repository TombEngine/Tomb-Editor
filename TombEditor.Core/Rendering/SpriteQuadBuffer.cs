using System;
using System.Drawing;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using TombLib.Rendering.Graphics.Rhi;

namespace TombEditor.Rendering;

/// <summary>Holds the pictures of the level atlas that a pass draws on the screen, and draws them. The depth of the scene hides them, and they do not change it.</summary>
internal sealed class SpriteQuadBuffer : IDisposable
{
    private const int VerticesPerQuad = 6;

    private readonly IRhiDevice _device;
    private readonly string _name;
    private readonly BufferHandle _view;
    private readonly BufferHandle[] _boundView = new BufferHandle[1];
    private readonly TextureHandle[] _boundTexture = new TextureHandle[1];
    private readonly SamplerHandle[] _boundSampler = new SamplerHandle[1];
    private readonly VertexBufferBinding[] _boundVertices = new VertexBufferBinding[1];

    private BufferHandle _vertices;
    private SpriteVertex[] _corners = [];

    [StructLayout(LayoutKind.Sequential, Pack = 1, Size = 256)]
    private struct ViewParams
    {
        // Two units of the screen divided by the size of the viewport in pixels.
        public Vector4 InvViewport;
    }

    /// <summary>Makes a buffer without pictures.</summary>
    /// <param name="device">The graphics device.</param>
    /// <param name="name">The name of the pass in the tools that look into a frame.</param>
    public SpriteQuadBuffer(IRhiDevice device, string name)
    {
        _device = device;
        _name = name;

        _view = device.CreateBuffer(new BufferDesc(Unsafe.SizeOf<ViewParams>(), BufferUsage.DynamicUniform, BufferBindFlags.Constant, debugName: $"{name}ViewParams"), []);
        Allocate(1024);
    }

    /// <summary>Makes the pipeline of a pass that draws these pictures.</summary>
    /// <param name="device">The graphics device.</param>
    /// <param name="blend">How the pictures change what is behind them.</param>
    /// <param name="name">The name of the pipeline in the tools that look into a frame.</param>
    public static PipelineHandle CreatePipeline(IRhiDevice device, BlendState blend, string name)
    {
        var (vertexShader, pixelShader) = ShaderLibrary.Load("Sprite");

        return device.CreatePipeline(new PipelineDesc
        {
            VertexShader = vertexShader,
            FragmentShader = pixelShader,
            VertexAttributes =
            [
                new VertexAttribute("POSITION", 0, Format.R32G32B32_Float, bufferSlot: 0, offset: 0),
                new VertexAttribute("TEXCOORD", 0, Format.R32G32_Float, bufferSlot: 0, offset: 12),
                new VertexAttribute("COLOR", 0, Format.R8G8B8A8_UNorm, bufferSlot: 0, offset: 20),
                new VertexAttribute("TEXCOORD", 1, Format.R32_UInt, bufferSlot: 0, offset: 24),
                new VertexAttribute("TEXCOORD", 2, Format.R8G8B8A8_UNorm, bufferSlot: 0, offset: 28)
            ],
            VertexBufferLayouts = [new VertexBufferLayout(strideBytes: SpriteVertex.Size)],
            Topology = PrimitiveTopology.TriangleList,
            Rasterizer = new RasterizerState(CullMode.None),
            DepthStencil = DepthStencilState.DepthReadOnly,
            BlendStates = [blend],
            ColorAttachmentFormats = [Format.B8G8R8A8_UNorm],
            DepthAttachmentFormat = Format.D24_UNorm_S8_UInt,
            DebugName = name
        });
    }

    /// <summary>Makes room for a number of pictures. Those of the last frame are gone.</summary>
    /// <param name="count">The number of pictures.</param>
    public void Reserve(int count)
    {
        int needed = count * VerticesPerQuad;

        if (needed > _corners.Length)
            Allocate(Math.Max(needed, _corners.Length * 2));
    }

    /// <summary>Sets one picture.</summary>
    /// <param name="index">Its place in the order in which they are drawn.</param>
    /// <param name="topLeft">The corner at the start of both texture axes.</param>
    /// <param name="topRight">The next corner clockwise.</param>
    /// <param name="bottomRight">The corner at the end of both texture axes.</param>
    /// <param name="bottomLeft">The last corner.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Set(int index, in SpriteVertex topLeft, in SpriteVertex topRight, in SpriteVertex bottomRight, in SpriteVertex bottomLeft)
    {
        Span<SpriteVertex> corners = _corners.AsSpan(index * VerticesPerQuad, VerticesPerQuad);
        corners[0] = topLeft;
        corners[1] = topRight;
        corners[2] = bottomRight;
        corners[3] = topLeft;
        corners[4] = bottomRight;
        corners[5] = bottomLeft;
    }

    /// <summary>Sends the pictures to the graphics device.</summary>
    /// <param name="commands">The commands of the frame.</param>
    /// <param name="count">The number of pictures.</param>
    /// <param name="viewport">The size of the viewport in pixels.</param>
    /// <param name="atlas">The atlas with the pictures.</param>
    /// <param name="bilinear">Whether the pixels of the pictures get smoothed.</param>
    public void Upload(ICommandList commands, int count, Size viewport, TextureAtlas atlas, bool bilinear)
    {
        commands.UpdateBuffer(_vertices, 0, MemoryMarshal.AsBytes(_corners.AsSpan(0, count * VerticesPerQuad)));

        var view = new ViewParams { InvViewport = new Vector4(2.0f / viewport.Width, 2.0f / viewport.Height, 0.0f, 0.0f) };
        commands.UpdateBuffer(_view, 0, MemoryMarshal.AsBytes(MemoryMarshal.CreateReadOnlySpan(ref view, 1)));

        _boundView[0] = _view;
        _boundTexture[0] = atlas.Texture;
        _boundSampler[0] = bilinear ? atlas.Sampler : atlas.PointSampler;
        _boundVertices[0] = new VertexBufferBinding(_vertices, 0);
    }

    /// <summary>Gets ready to draw the pictures with a pipeline (<see cref="CreatePipeline"/>).</summary>
    /// <param name="commands">The commands of the frame.</param>
    /// <param name="pipeline">The pipeline.</param>
    public void Bind(ICommandList commands, PipelineHandle pipeline)
    {
        commands.SetPipeline(pipeline);
        commands.SetBindings(new Bindings { ConstantBuffers = _boundView, Textures = _boundTexture, Samplers = _boundSampler });
        commands.SetVertexBuffers(_boundVertices);
    }

    /// <summary>Draws some of the pictures.</summary>
    /// <param name="commands">The commands of the frame.</param>
    /// <param name="first">The first picture.</param>
    /// <param name="count">The number of pictures.</param>
    public static void Draw(ICommandList commands, int first, int count)
        => commands.Draw(count * VerticesPerQuad, firstVertex: first * VerticesPerQuad);

    /// <inheritdoc/>
    public void Dispose()
    {
        if (_vertices.IsValid)
            _device.Destroy(_vertices);

        if (_view.IsValid)
            _device.Destroy(_view);
    }

    private void Allocate(int vertexCount)
    {
        if (_vertices.IsValid)
            _device.Destroy(_vertices);

        _corners = new SpriteVertex[vertexCount];
        _vertices = _device.CreateBuffer(new BufferDesc(vertexCount * SpriteVertex.Size, BufferUsage.DynamicVertex, BufferBindFlags.Vertex, debugName: $"{_name}Vertices"), []);
    }
}
