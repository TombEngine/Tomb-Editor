#nullable enable
using System;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

using TombLib.Rendering.Graphics.Rhi;

namespace TombLib.Rendering.Preview;

/// <summary>Batches depth-tested colored geometry into one dynamic upload per viewport.</summary>
public abstract class ColoredPrimitiveBatch : IDisposable
{
    private readonly IRhiDevice     _device;
    private readonly PipelineHandle _pipeline;
    private readonly BufferHandle   _viewCb;

    private BufferHandle _vb;
    private int          _vbCapacityBytes;
    private byte[] _vbCpu = [];
    private int          _vertexCount;

    private readonly BufferHandle[]        _scratchCbuf = new BufferHandle[1];
    private readonly VertexBufferBinding[] _scratchVbs  = new VertexBufferBinding[1];

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    private struct Vertex
    {
        public Vector3 Position;
        public uint    Color;
    }
    private const int VertexStride = 16;

    [StructLayout(LayoutKind.Sequential, Pack = 1, Size = 256)]
    private struct ViewParams
    {
        public Matrix4x4 ViewProjection;
    }

    // Without a depth state, lines are hidden by what is before them, and triangles hide what comes later too.
    private protected ColoredPrimitiveBatch(IRhiDevice device, PrimitiveTopology topology, DepthStencilState? depth = null)
    {
        _device = device;

        var (vs, ps) = ShaderLibrary.Load("Gizmo");
        _pipeline = device.CreatePipeline(new PipelineDesc
        {
            VertexShader   = vs,
            FragmentShader = ps,
            VertexAttributes = new[]
            {
                new VertexAttribute("POSITION", 0, Format.R32G32B32_Float, bufferSlot: 0, offset: 0),
                new VertexAttribute("COLOR",    0, Format.R8G8B8A8_UNorm,  bufferSlot: 0, offset: 12),
            },
            VertexBufferLayouts    = new[] { new VertexBufferLayout(strideBytes: VertexStride) },
            Topology               = topology,
            Rasterizer             = new RasterizerState(CullMode.None),
            DepthStencil           = depth ?? (topology == PrimitiveTopology.LineList ? DepthStencilState.DepthReadOnly : DepthStencilState.Default),
            BlendStates            = new[] { BlendState.AlphaBlend },
            ColorAttachmentFormats = new[] { Format.B8G8R8A8_UNorm },
            DepthAttachmentFormat  = Format.D24_UNorm_S8_UInt,
            DebugName              = "ColoredPrimitivePipeline",
        });

        _viewCb = device.CreateBuffer(
            new BufferDesc(
                sizeBytes: Unsafe.SizeOf<ViewParams>(),
                usage:     BufferUsage.DynamicUniform,
                bindFlags: BufferBindFlags.Constant,
                debugName: "ColoredPrimitiveViewParams"),
            ReadOnlySpan<byte>.Empty);

        AllocateVb(8192);
    }

    private void AllocateVb(int vertexCapacity)
    {
        if (_vb.IsValid) _device.Destroy(_vb);
        _vbCapacityBytes = vertexCapacity * VertexStride;
        _vbCpu = new byte[_vbCapacityBytes];
        _vb = _device.CreateBuffer(
            new BufferDesc(
                sizeBytes: _vbCapacityBytes,
                usage:     BufferUsage.DynamicVertex,
                bindFlags: BufferBindFlags.Vertex,
                debugName: "ColoredPrimitiveVertices"),
            ReadOnlySpan<byte>.Empty);
    }

    /// <summary>Drop all buffered vertices -- start a new frame's batch.</summary>
    public void Begin() => _vertexCount = 0;

    protected void Append(Vector3 position, uint color)
    {
        EnsureCapacity(_vertexCount + 1);
        var vertices = MemoryMarshal.Cast<byte, Vertex>(_vbCpu.AsSpan());
        vertices[_vertexCount++] = new Vertex { Position = position, Color = color };
    }
    /// <summary>Upload + draw everything queued since <see cref="Begin"/>.</summary>
    public void Flush(ICommandList cl, Matrix4x4 viewProjection)
    {
        if (_vertexCount == 0)
            return;

        cl.UpdateBuffer(_vb, 0, new ReadOnlySpan<byte>(_vbCpu, 0, _vertexCount * VertexStride));

        var vp = new ViewParams { ViewProjection = viewProjection };
        unsafe
        {
            var vpSpan = new ReadOnlySpan<byte>(&vp, sizeof(ViewParams));
            cl.UpdateBuffer(_viewCb, 0, vpSpan);
        }

        cl.SetPipeline(_pipeline);
        _scratchCbuf[0] = _viewCb;
        cl.SetBindings(new Bindings { ConstantBuffers = _scratchCbuf });
        _scratchVbs[0] = new VertexBufferBinding(_vb, 0);
        cl.SetVertexBuffers(_scratchVbs);
        cl.Draw(_vertexCount);
    }

    private void EnsureCapacity(int needVertices)
    {
        int needBytes = needVertices * VertexStride;
        if (needBytes <= _vbCapacityBytes)
            return;
        int newCap = _vbCapacityBytes / VertexStride;
        while (newCap < needVertices) newCap *= 2;
        // Preserve existing buffered vertices on resize.
        var old = _vbCpu;
        AllocateVb(newCap);
        Buffer.BlockCopy(old, 0, _vbCpu, 0, _vertexCount * VertexStride);
    }

    public void Dispose()
    {
        if (_vb.IsValid)        _device.Destroy(_vb);
        if (_viewCb.IsValid)    _device.Destroy(_viewCb);
        if (_pipeline.IsValid)  _device.Destroy(_pipeline);
    }
}
