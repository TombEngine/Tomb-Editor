#nullable enable
using NLog;
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;
using System.Runtime.Intrinsics.X86;
using TombLib.Graphics;
using TombLib.LevelData;
using TombLib.Rendering.Graphics;
using TombLib.Rendering.Graphics.Rhi;
using TombLib.Utils;
using TombLib.Wad;

namespace TombLib.Rendering.Preview;

/// <summary>
/// Builds the per-bone world transforms for a moveable's first-keyframe pose.
/// The bone hierarchy in TR-format WADs is encoded in <see cref="WadBone.OpCode"/>
/// + the bone order in <see cref="WadMoveable.Bones"/>, NOT in
/// <see cref="WadBone.Parent"/> (which is null on TR-converted moveables --
/// only Wad2-format moveables populate Parent directly). The legacy
/// AnimatedModel.BuildSkeleton replays the same stack walk; we do the
/// equivalent here so renderers don't need a legacy AnimatedModel.
/// </summary>
public static class WadMoveablePose
{
    public static Matrix4x4[] ComputeBoneTransforms(WadMoveable mv, WadKeyFrame? frame)
    {
        int n = mv.Bones.Count;
        var transforms = new Matrix4x4[n];
        for (int i = 0; i < n; i++) transforms[i] = Matrix4x4.Identity;
        if (n == 0)
            return transforms;

        Matrix4x4 rootRot = (frame is not null && 0 < frame.Angles.Count)
                            ? frame.Angles[0].RotationMatrix
                            : Matrix4x4.Identity;
        Vector3   rootOff = frame is not null ? frame.Offset : Vector3.Zero;
        transforms[0] = rootRot * Matrix4x4.CreateTranslation(rootOff);

        var stack    = new Stack<int>();
        int curIdx   = 0;

        for (int j = 1; j < n; j++)
        {
            var bone   = mv.Bones[j];
            Matrix4x4 rot = (frame is not null && j < frame.Angles.Count)
                          ? frame.Angles[j].RotationMatrix
                          : Matrix4x4.Identity;
            Matrix4x4 trans = Matrix4x4.CreateTranslation(bone.Translation);

            int parentIdx;
            switch (bone.OpCode)
            {
                case WadLinkOpcode.NotUseStack:
                    parentIdx = curIdx;
                    break;
                case WadLinkOpcode.Pop:
                    if (stack.Count > 0) curIdx = stack.Pop();
                    parentIdx = curIdx;
                    break;
                case WadLinkOpcode.Push:
                    stack.Push(curIdx);
                    parentIdx = curIdx;
                    break;
                case WadLinkOpcode.Read:
                    parentIdx = stack.Count > 0 ? stack.Peek() : curIdx;
                    break;
                default:
                    parentIdx = curIdx;
                    break;
            }

            transforms[j] = rot * trans * transforms[parentIdx];
            curIdx = j;
        }
        return transforms;
    }

    /// <summary>Deforms a fixed pose once for instanced drawing, bounds and triangle picking.</summary>
    public static WadMesh BakeSkin(WadMoveable skeleton, WadMesh skin, ReadOnlySpan<Matrix4x4> transforms)
    {
        var bind = ComputeBoneTransforms(skeleton, null);
        Span<Matrix4x4> palette = stackalloc Matrix4x4[SkinWeight.MaxBones];
        palette.Fill(Matrix4x4.Identity);
        int count = Math.Min(palette.Length, Math.Min(bind.Length, transforms.Length));

        for (int i = 0; i < count; i++)
        {
            // Bind transforms contain only translations.
            palette[i] = Matrix4x4.CreateTranslation(-bind[i].Translation) * transforms[i];
        }

        var result = skin.Clone();
        result.VertexWeights = [];

        for (int i = 0; i < skin.VertexPositions.Count; i++)
        {
            var blend = skin.HasWeights ? SkinWeight.FromVertex(skin.VertexWeights[i]) : SkinWeight.Root;
            var position = Vector3.Zero;
            var normal = Vector3.Zero;

            for (int j = 0; j < 4; j++)
            {
                float weight = blend.Weights[j];

                if (weight == 0.0f)
                    continue;

                ref readonly var matrix = ref palette[(int)(blend.Indices >> (8 * j)) & 255];
                position += Vector3.Transform(skin.VertexPositions[i], matrix) * weight;

                if (skin.HasNormals)
                    normal += Vector3.TransformNormal(skin.VertexNormals[i], matrix) * weight;
            }

            result.VertexPositions[i] = position;

            if (skin.HasNormals && normal.LengthSquared() > 0.0f)
                result.VertexNormals[i] = Vector3.Normalize(normal);
        }

        result.BoundingBox = result.CalculateBoundingBox();
        result.BoundingSphere = BoundingSphere.FromBoundingBox(result.BoundingBox);
        return result;
    }
}

/// <summary>
/// Renderer for previewing a single <see cref="IWadObject"/>. Used by both
/// the item-browser preview panel and the content-browser thumbnail capturer.
///
/// <para>Holds ONE shared B8G8R8A8 Texture2DArray with up to
/// <see cref="MaxLayers"/> 2048-square layers; new textures are guillotine-
/// packed lazily into the first layer that has room (allocating the next
/// layer on overflow), and uploaded with <see cref="IRhiDevice.UpdateTexture"/>
/// region-by-region instead of re-creating a per-object texture per draw.</para>
///
/// <para>Storing all layers in one array texture means the shader binds the
/// atlas exactly once per frame and reads the layer index from a per-vertex
/// attribute -- no per-segment draws, no rebind churn.</para>
/// </summary>
public sealed class WadObjectPreviewRenderer : IDisposable
{
    private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

    private const int AtlasSize           = 2048;
    private const int Gutter              = 4;
    private const int WhitePixelBlockSize = 3;
    public  const int MaxLayers           = 4;   // 4 x 2048^2 x 4 bytes = 64 MB cap

    private sealed class LayerState
    {
        public byte[]         Bytes  = Array.Empty<byte>();
        public RectPackerSimpleStack? Packer;
    }
    private readonly LayerState?[] _layers = new LayerState?[MaxLayers];
    private TextureHandle          _atlasArray;
    private bool                   _atlasArrayCreated;
    private int                    _layerCount;
    private bool                   _atlasPoolExhaustedReported;

    private readonly struct AtlasEntry
    {
        public readonly int        Layer;
        public readonly VectorInt2 Origin;
        public AtlasEntry(int layer, VectorInt2 origin)
        {
            Layer  = layer;
            Origin = origin;
        }
    }
    private readonly Dictionary<Texture, AtlasEntry> _texturePositions = new();
    private AtlasEntry _whitePixel;

    private sealed class PerObject
    {
        public BufferHandle Vb;
        public int          VertexCount;
        public BoundingBox  Bounds;
        public DrawRange[] Ranges = [];
        public ImportedGeometry.Model? ImportedModel;
        public BufferHandle Weights;
        public ObjectVertex[]? DynamicVertices;
        public int[] SourceIndices = [];
    }
    private readonly Dictionary<IWadObject, PerObject> _cache = new(ReferenceEqualityComparer.Instance);
    private readonly Dictionary<WadMesh, PerObject>    _meshCache = new(ReferenceEqualityComparer.Instance);

    private readonly IRhiDevice    _device;
    private readonly record struct DrawRange(int Material, int First, int Count);

    private readonly PipelineDesc _objectPipeline;
    private readonly PipelineHandle[] _pipelines = new PipelineHandle[16];
    private PipelineDesc? _skinPipeline;
    private BufferHandle _skinConstants;

    private readonly Dictionary<WadMesh, PerObject> _skinCache = new(ReferenceEqualityComparer.Instance);
    private readonly BufferHandle   _viewCb;
    private readonly List<BufferHandle> _additionalViews = [];
    private BufferHandle            _dynamicInstanceVb;
    private int                     _dynamicInstanceCapacity;
    private byte[]                  _batchCpu = new byte[InstanceStride * 16];
    private readonly List<(PerObject Mesh, int InstanceOffset)> _pendingDraws = new();
    private int                     _pendingInstanceCount;
    private readonly SamplerHandle _sampler;
    private SamplerHandle _pointSampler;
    private bool _bilinear = true;

    public bool AlphaTest { get; set; } = true;

    public bool Bilinear
    {
        get => _bilinear;
        set
        {
            if (_bilinear == value)
                return;

            if (!value && !_pointSampler.IsValid)
                _pointSampler = _device.CreateSampler(new SamplerDesc(FilterMode.Nearest, AddressMode.Clamp));

            // Filtering changes the inset baked into the atlas coordinates.
            InvalidateAll();
            _bilinear = value;
        }
    }

    private readonly BufferHandle[]        _scratchCbuf = new BufferHandle[1];
    private readonly TextureHandle[]       _scratchTex  = new TextureHandle[1];
    private readonly SamplerHandle[]       _scratchSamp = new SamplerHandle[1];
    private readonly VertexBufferBinding[] _scratchVbs  = new VertexBufferBinding[2];

    public IRhiDevice Device => _device;

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    private struct ObjectVertex
    {
        public Vector3 Position;
        public uint    Color;
        public ushort  UvU;
        public ushort  UvV;
        public uint    Layer;
    }
    private const int ObjectVertexStride = 24;

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    private struct InstanceData
    {
        public Matrix4x4 Model;
        public Vector4   Tint;
    }
    private const int InstanceStride = 80;

    public WadObjectPreviewRenderer(IRhiDevice device)
    {
        _device = device;

        var (vs, ps) = ShaderLibrary.Load("Object");
        _objectPipeline = new PipelineDesc
        {
            VertexShader   = vs,
            FragmentShader = ps,
            VertexAttributes = new[]
            {
                // Array order MUST match the VK_LOCATION(N) numbering in
                // Object.hlsl -- the Vulkan backend assigns SPIR-V locations
                // from the array index. Layer goes LAST because it is
                // VK_LOCATION(8) in the shader, even though it lives on the
                // per-vertex slot 0.
                new VertexAttribute("POSITION", 0, Format.R32G32B32_Float, bufferSlot: 0, offset: 0),
                new VertexAttribute("COLOR",    0, Format.R8G8B8A8_UNorm,  bufferSlot: 0, offset: 12),
                new VertexAttribute("TEXCOORD", 0, Format.R16G16_UNorm,    bufferSlot: 0, offset: 16),
                new VertexAttribute("TEXCOORD", 1, Format.R32G32B32A32_Float, bufferSlot: 1, offset: 0,  perInstance: true),
                new VertexAttribute("TEXCOORD", 2, Format.R32G32B32A32_Float, bufferSlot: 1, offset: 16, perInstance: true),
                new VertexAttribute("TEXCOORD", 3, Format.R32G32B32A32_Float, bufferSlot: 1, offset: 32, perInstance: true),
                new VertexAttribute("TEXCOORD", 4, Format.R32G32B32A32_Float, bufferSlot: 1, offset: 48, perInstance: true),
                new VertexAttribute("TEXCOORD", 5, Format.R32G32B32A32_Float, bufferSlot: 1, offset: 64, perInstance: true),
                new VertexAttribute("TEXCOORD", 6, Format.R32_UInt,        bufferSlot: 0, offset: 20),
            },
            VertexBufferLayouts = new[]
            {
                new VertexBufferLayout(strideBytes: ObjectVertexStride),
                new VertexBufferLayout(strideBytes: InstanceStride, perInstance: true),
            },
            Topology               = PrimitiveTopology.TriangleList,
            Rasterizer             = new RasterizerState(CullMode.Back),
            DepthStencil           = DepthStencilState.Default,
            BlendStates            = new[] { BlendState.Opaque },
            ColorAttachmentFormats = [Format.B8G8R8A8_UNorm],
            DepthAttachmentFormat  = Format.D24_UNorm_S8_UInt,
            DebugName = "WadObjectPreviewPipeline"
        };

        _viewCb = device.CreateBuffer(
            new BufferDesc(
                sizeBytes: Unsafe.SizeOf<SceneView>(),
                usage:     BufferUsage.DynamicUniform,
                bindFlags: BufferBindFlags.Constant,
                debugName: "PreviewViewParams"),
            ReadOnlySpan<byte>.Empty);

        _sampler = device.CreateSampler(new SamplerDesc(
            FilterMode.Linear, AddressMode.Clamp, maxAnisotropy: 1));

        _dynamicInstanceCapacity = 16;
        _dynamicInstanceVb = device.CreateBuffer(
            new BufferDesc(
                sizeBytes: _dynamicInstanceCapacity * InstanceStride,
                usage:     BufferUsage.DynamicVertex,
                bindFlags: BufferBindFlags.Vertex,
                debugName: "PreviewDynamicInstance"),
            ReadOnlySpan<byte>.Empty);
    }

    private void EnsureBatchCapacity(int instanceCount)
    {
        int needed = instanceCount * InstanceStride;
        if (_batchCpu.Length < needed)
            Array.Resize(ref _batchCpu, Math.Max(needed, _batchCpu.Length * 2));

        if (_dynamicInstanceCapacity >= instanceCount)
            return;
        int newCap = _dynamicInstanceCapacity;
        while (newCap < instanceCount) newCap *= 2;
        if (_dynamicInstanceVb.IsValid) _device.Destroy(_dynamicInstanceVb);
        _dynamicInstanceCapacity = newCap;
        _dynamicInstanceVb = _device.CreateBuffer(
            new BufferDesc(
                sizeBytes: newCap * InstanceStride,
                usage:     BufferUsage.DynamicVertex,
                bindFlags: BufferBindFlags.Vertex,
                debugName: "PreviewDynamicInstance"),
            ReadOnlySpan<byte>.Empty);
    }

    public void InvalidateAll()
    {
        foreach (var per in _cache.Values)
            if (per.Vb.IsValid) _device.Destroy(per.Vb);
        _cache.Clear();

        foreach (var per in _meshCache.Values)
            if (per.Vb.IsValid) _device.Destroy(per.Vb);
        _meshCache.Clear();

        foreach (var skin in _skinCache.Values)
        {
            _device.Destroy(skin.Vb);
            _device.Destroy(skin.Weights);
        }

        _skinCache.Clear();

        _texturePositions.Clear();
        for (int i = 0; i < _layers.Length; i++)
            _layers[i] = null;
        _layerCount = 0;
        _whitePixel = default;
        _atlasPoolExhaustedReported = false;

        if (_atlasArrayCreated && _atlasArray.IsValid)
        {
            _device.Destroy(_atlasArray);
            _atlasArray = default;
            _atlasArrayCreated = false;
        }
    }

    public void InvalidateMesh(WadMesh mesh)
    {
        if (mesh is null)
            return;
        if (_skinCache.Remove(mesh, out var skin))
        {
            _device.Destroy(skin.Vb);
            _device.Destroy(skin.Weights);
        }

        if (_meshCache.TryGetValue(mesh, out var per))
        {
            if (per.Vb.IsValid) _device.Destroy(per.Vb);
            _meshCache.Remove(mesh);
        }
    }

    private void DrawRanges(ICommandList commands, PerObject mesh, bool skinned, ref int active)
    {
        if (mesh.Ranges.Length == 0)
        {
            BindMaterial(commands, 0, ref active);
            commands.SetVertexBuffers(_scratchVbs);
            commands.Draw(mesh.VertexCount);
            return;
        }

        bool bound = false;

        foreach (var range in mesh.Ranges)
        {
            BindMaterial(commands, (AlphaTest ? range.Material : range.Material & 1) + (skinned ? 4 : 0), ref active);

            if (!bound)
            {
                commands.SetVertexBuffers(_scratchVbs);
                bound = true;
            }

            commands.Draw(range.Count, 1, range.First);
        }
    }

    private void BindMaterial(ICommandList commands, int index, ref int active)
    {
        if (AlphaTest)
            index |= 8;

        if (index == active)
            return;

        if (!_pipelines[index].IsValid)
        {
            var description = (index & 4) == 0 ? _objectPipeline : _skinPipeline ??= CreateSkinPipeline();
            description.Rasterizer = new RasterizerState((index & 1) == 0 ? CullMode.Back : CullMode.None);
            description.BlendStates[0] = (index & 10) switch
            {
                10 => BlendState.Additive,
                8 => BlendState.AlphaBlend,
                _ => BlendState.Opaque
            };
            _pipelines[index] = _device.CreatePipeline(description);
        }

        commands.SetPipeline(_pipelines[index]);
        active = index;
    }

    private static PipelineDesc CreateSkinPipeline()
    {
        var (vertex, fragment) = ShaderLibrary.Load("Skinned");
        return new PipelineDesc
        {
            VertexShader = vertex,
            FragmentShader = fragment,
            VertexAttributes =
            [
                new("POSITION", 0, Format.R32G32B32_Float, 0, 0),
                new("COLOR", 0, Format.R8G8B8A8_UNorm, 0, 12),
                new("TEXCOORD", 0, Format.R16G16_UNorm, 0, 16),
                new("BLENDINDICES", 0, Format.R8G8B8A8_UInt, 1, 0),
                new("BLENDWEIGHT", 0, Format.R32G32B32A32_Float, 1, 4),
                new("TEXCOORD", 6, Format.R32_UInt, 0, 20)
            ],
            VertexBufferLayouts = [new(ObjectVertexStride), new(Unsafe.SizeOf<SkinWeight>())],
            ColorAttachmentFormats = [Format.B8G8R8A8_UNorm],
            DebugName = "WadSkin"
        };
    }

    /// <summary>Uploads the pose once and deforms the weighted mesh on the GPU.</summary>
    public void RenderSkin(ICommandList commands, WadMesh skin, Matrix4x4 viewProjection, ReadOnlySpan<Matrix4x4> palette)
    {
        var mesh = GetOrBuildMesh(skin, true);

        if (mesh is null)
            return;

        int bufferSize = Unsafe.SizeOf<SceneView>() + SkinWeight.MaxBones * 64;

        if (!_skinConstants.IsValid)
            _skinConstants = _device.CreateBuffer(new BufferDesc(bufferSize, BufferUsage.DynamicUniform, BufferBindFlags.Constant), []);

        Span<byte> data = stackalloc byte[bufferSize];
        var view = new SceneView { ViewProjection = viewProjection, AlphaCutoff = AlphaTest ? 0.01f : -1.0f };
        MemoryMarshal.Write(data, in view);
        var matrices = MemoryMarshal.Cast<byte, Matrix4x4>(data[Unsafe.SizeOf<SceneView>()..]);
        int count = Math.Min(palette.Length, SkinWeight.MaxBones);
        palette[..count].CopyTo(matrices);
        matrices[count..].Fill(Matrix4x4.Identity);

        commands.UpdateBuffer(_skinConstants, 0, data);
        commands.SetBindings(new Bindings
        {
            ConstantBuffers = [_skinConstants],
            Textures = [_atlasArray],
            Samplers = [_sampler]
        });
        _scratchVbs[0] = new VertexBufferBinding(mesh.Vb, 0);
        _scratchVbs[1] = new VertexBufferBinding(mesh.Weights, 0);
        int active = -1;
        DrawRanges(commands, mesh, true, ref active);
    }

    public void RenderMesh(ICommandList cl, WadMesh mesh, Matrix4x4 model, Matrix4x4 viewProjection)
    {
        BeginMeshBatch();
        QueueMesh(mesh, model);
        FlushMeshBatch(cl, viewProjection);
    }

    public void RenderMesh(ICommandList cl, WadMesh mesh, Matrix4x4 model, Matrix4x4 viewProjection, Vector4 tint)
    {
        BeginMeshBatch();
        QueueMesh(mesh, model, tint);
        FlushMeshBatch(cl, viewProjection);
    }

    public void BeginMeshBatch()
    {
        _pendingDraws.Clear();
        _pendingInstanceCount = 0;
    }

    public void QueueMesh(WadMesh mesh, Matrix4x4 model)
        => QueueMesh(mesh, model, new Vector4(1.0f, 1.0f, 1.0f, 0.0f));

    public void QueueMesh(WadMesh mesh, Matrix4x4 model, Vector4 tint)
    {
        if (mesh is null)
            return;
        var per = GetOrBuildMesh(mesh);
        if (per is null || per.VertexCount == 0)
            return;

        QueueInstance(per, model, tint);
    }

    private void QueueInstance(PerObject per, Matrix4x4 model, Vector4 tint)
    {
        int instanceIndex = _pendingInstanceCount;
        EnsureBatchCapacity(instanceIndex + 1);

        var data = new InstanceData
        {
            Model = Matrix4x4.Transpose(model),
            Tint  = tint,
        };
        MemoryMarshal.Write(_batchCpu.AsSpan(instanceIndex * InstanceStride), in data);

        _pendingDraws.Add((per, instanceIndex * InstanceStride));
        _pendingInstanceCount++;
    }

    public void FlushMeshBatch(ICommandList cl, Matrix4x4 viewProjection, int viewIndex = 0)
    {
        if (_pendingInstanceCount == 0 || !_atlasArrayCreated)
            return;

        // Distinct camera constants must survive until all frames in the batch are submitted.
        while (_additionalViews.Count < viewIndex)
        {
            var desc = new BufferDesc(Unsafe.SizeOf<SceneView>(), BufferUsage.DynamicUniform, BufferBindFlags.Constant);
            _additionalViews.Add(_device.CreateBuffer(desc, []));
        }

        var view = viewIndex == 0 ? _viewCb : _additionalViews[viewIndex - 1];
        var vp = new SceneView
        {
            ViewProjection = viewProjection,
            GridLineWidth  = 0.0f,
            AlphaCutoff = AlphaTest ? 0.01f : -1.0f,
        };
        unsafe
        {
            var span = new ReadOnlySpan<byte>(&vp, sizeof(SceneView));
            cl.UpdateBuffer(view, 0, span);
        }

        cl.UpdateBuffer(_dynamicInstanceVb, 0,
            new ReadOnlySpan<byte>(_batchCpu, 0, _pendingInstanceCount * InstanceStride));

        int activePipeline = -1;
        _scratchCbuf[0] = view;
        _scratchTex [0] = _atlasArray;
        _scratchSamp[0] = Bilinear ? _sampler : _pointSampler;
        cl.SetBindings(new Bindings
        {
            ConstantBuffers = _scratchCbuf,
            Textures        = _scratchTex,
            Samplers        = _scratchSamp,
        });

        foreach (var (mesh, instanceOffset) in _pendingDraws)
        {
            _scratchVbs[0] = new VertexBufferBinding(mesh.Vb, 0);
            _scratchVbs[1] = new VertexBufferBinding(_dynamicInstanceVb, instanceOffset);

            DrawRanges(cl, mesh, false, ref activePipeline);
        }

        _pendingDraws.Clear();
        _pendingInstanceCount = 0;
    }

    public bool TryGetMeshBounds(WadMesh mesh, out BoundingBox box)
    {
        if (mesh is not null && _meshCache.TryGetValue(mesh, out var per))
        {
            box = per.Bounds;
            return true;
        }
        box = default;
        return false;
    }

    /// <summary>
    /// Updates animated positions and colors without rebuilding material ranges or texture coordinates.
    /// Invalidate the mesh when its topology or texture mapping changes.
    /// </summary>
    public void UpdateDeformation(ICommandList commands, WadMesh mesh)
    {
        if (!_meshCache.TryGetValue(mesh, out var cached) || cached.DynamicVertices is not { } vertices)
        {
            InvalidateMesh(mesh);
            GetOrBuildMesh(mesh, dynamicVertices: true);
            return;
        }

        bool hasColors = mesh.HasColors;
        var minimum = new Vector3(float.MaxValue);
        var maximum = new Vector3(float.MinValue);

        for (int i = 0; i < vertices.Length; i++)
        {
            int index = cached.SourceIndices[i];
            var position = mesh.VertexPositions[index];
            vertices[i].Position = position;
            vertices[i].Color = PackColorRgba8(hasColors ? mesh.VertexColors[index] : Vector3.One);
            minimum = Vector3.Min(minimum, position);
            maximum = Vector3.Max(maximum, position);
        }

        cached.Bounds = new BoundingBox(minimum, maximum);
        commands.UpdateBuffer(cached.Vb, 0, MemoryMarshal.AsBytes(vertices.AsSpan()));
    }

    private PerObject? GetOrBuildMesh(WadMesh mesh, bool skinned = false, bool dynamicVertices = false)
    {
        var cache = skinned ? _skinCache : _meshCache;

        if (cache.TryGetValue(mesh, out var existing))
            return existing;
        EnsureAtlasArray();

        var verts  = new List<ObjectVertex>();
        var bounds = new BoundingBox();
        bool boundsInit = false;
        void AccBounds(Vector3 p)
        {
            if (!boundsInit) { bounds = new BoundingBox(p, p); boundsInit = true; }
            else bounds = new BoundingBox(Vector3.Min(bounds.Minimum, p), Vector3.Max(bounds.Maximum, p));
        }
        List<int>? indices = dynamicVertices ? [] : null;
        List<SkinWeight>? weights = skinned ? [] : null;
        var ranges = new List<DrawRange>(4);

        for (int material = 0; material < 4; material++)
        {
            int first = verts.Count;
            AppendWadMesh(verts, mesh, Matrix4x4.Identity, AccBounds, material, weights, indices);

            if (verts.Count > first)
                ranges.Add(new DrawRange(material, first, verts.Count - first));
        }

        if (verts.Count == 0)
            return null;

        var span = MemoryMarshal.AsBytes(CollectionsMarshal.AsSpan(verts));
        var vb   = _device.CreateBuffer(
            new BufferDesc(
                sizeBytes: span.Length,
                usage:     dynamicVertices ? BufferUsage.DynamicVertex : BufferUsage.Immutable,
                bindFlags: BufferBindFlags.Vertex,
                debugName: "PreviewMeshStandalone"),
            span);

        var per = new PerObject
        {
            Vb          = vb,
            VertexCount = verts.Count,
            Bounds      = boundsInit ? bounds : new BoundingBox(Vector3.Zero, Vector3.Zero),
        };
        per.Ranges = [.. ranges];

        if (indices is not null)
        {
            per.DynamicVertices = verts.ToArray();
            per.SourceIndices = indices.ToArray();
        }

        if (weights is not null)
        {
            var bytes = MemoryMarshal.AsBytes(CollectionsMarshal.AsSpan(weights));
            per.Weights = _device.CreateBuffer(new BufferDesc(bytes.Length, BufferUsage.Immutable, BufferBindFlags.Vertex), bytes);
        }

        cache[mesh] = per;
        return per;
    }

    public ArcBallCamera? CreateCamera(IWadObject obj, float fieldOfView)
    {
        if (!TryGetBounds(obj, out var bounds))
            return null;

        float radius = Vector3.Distance(bounds.Center, bounds.Maximum) * 1.15f;
        return new ArcBallCamera(bounds.Center, MathC.DegToRad(35), MathC.DegToRad(35),
            -MathF.PI / 2.0f, MathF.PI / 2.0f, radius * 3.0f, 50.0f, 1000000.0f, MathC.DegToRad(fieldOfView));
    }

    public bool TryGetBounds(IWadObject obj, out BoundingBox box)
    {
        if (GetOrBuild(obj) is { } po)
        {
            box = po.Bounds;
            return true;
        }
        box = default;
        return false;
    }

    [StructLayout(LayoutKind.Sequential)]
    private readonly record struct SpriteVertex(Vector2 Position, Vector2 Uv, uint Color, uint Layer);

    private PipelineHandle _spritePipeline;
    private BufferHandle _spriteVertices;
    private SamplerHandle _spriteSampler;

    private void CreateSpritePipeline()
    {
        var (vertex, fragment) = ShaderLibrary.Load("Sprite");
        int stride = Unsafe.SizeOf<SpriteVertex>();
        _spritePipeline = _device.CreatePipeline(new PipelineDesc
        {
            VertexShader = vertex,
            FragmentShader = fragment,
            VertexAttributes =
            [
                new("POSITION", 0, Format.R32G32_Float, 0, 0),
                new("TEXCOORD", 0, Format.R32G32_Float, 0, 8),
                new("COLOR", 0, Format.R8G8B8A8_UNorm, 0, 16),
                new("TEXCOORD", 1, Format.R32_UInt, 0, 20)
            ],
            VertexBufferLayouts = [new(stride)],
            Topology = PrimitiveTopology.TriangleList,
            Rasterizer = new RasterizerState(CullMode.None),
            DepthStencil = DepthStencilState.Disabled,
            BlendStates = [BlendState.AlphaBlend],
            ColorAttachmentFormats = [Format.B8G8R8A8_UNorm],
            DepthAttachmentFormat = Format.D24_UNorm_S8_UInt,
            DebugName = "WadSpritePreview"
        });
        _spriteVertices = _device.CreateBuffer(new BufferDesc(6 * stride, BufferUsage.DynamicVertex, BufferBindFlags.Vertex), []);
        _spriteSampler = _device.CreateSampler(new SamplerDesc(FilterMode.Nearest, AddressMode.Clamp));
    }

    /// <summary>Fits a sprite inside the viewport with a five percent margin on each side.</summary>
    public void RenderSprite(ICommandList commands, WadTexture texture, int width, int height)
    {
        if (!_spritePipeline.IsValid)
            CreateSpritePipeline();

        var size = new Vector2(texture.Image.Width, texture.Image.Height);
        var viewport = new Vector2(width, height);
        var scale = viewport / size;
        var extent = size * (0.45f * Math.Min(scale.X, scale.Y));
        var min = viewport * 0.5f - extent;
        var max = viewport * 0.5f + extent;
        var (layer, start) = GetAtlasUv(texture, Vector2.Zero);
        var (_, end) = GetAtlasUv(texture, size);

        var topLeft = new SpriteVertex(min, start, uint.MaxValue, (uint)layer);
        var bottomRight = new SpriteVertex(max, end, uint.MaxValue, (uint)layer);
        ReadOnlySpan<SpriteVertex> vertices =
        [
            topLeft, new(new(max.X, min.Y), new(end.X, start.Y), uint.MaxValue, (uint)layer), bottomRight,
            topLeft, bottomRight, new(new(min.X, max.Y), new(start.X, end.Y), uint.MaxValue, (uint)layer)
        ];
        ReadOnlySpan<Vector4> parameters = [new(2.0f / width, 2.0f / height, 0.0f, 0.0f)];
        commands.UpdateBuffer(_viewCb, 0, MemoryMarshal.AsBytes(parameters));
        commands.UpdateBuffer(_spriteVertices, 0, MemoryMarshal.AsBytes(vertices));
        commands.SetPipeline(_spritePipeline);
        commands.SetBindings(new Bindings
        {
            ConstantBuffers = [_viewCb],
            Textures = [_atlasArray],
            Samplers = [_spriteSampler]
        });
        commands.SetVertexBuffers([new(_spriteVertices, 0)]);
        commands.Draw(6, 1, 0);
    }

    public void Render(ICommandList cl, IWadObject obj, Matrix4x4 viewProjection, int viewIndex = 0)
    {
        if (obj is null)
            return;
        var per = GetOrBuild(obj);
        if (per is null || per.VertexCount == 0)
            return;

        BeginMeshBatch();

        QueueInstance(per, Matrix4x4.Identity, new Vector4(Vector3.One, 0.0f));
        FlushMeshBatch(cl, viewProjection, viewIndex);
    }

    // ==================================================== Shared atlas state

    // Create the array texture lazily on first use. We always allocate the
    // full MaxLayers up front -- a sparse Texture2DArray costs the same VRAM
    // as a populated one, and lazy-resize would require a GPU copy when the
    // pool grows.
    private void EnsureAtlasArray()
    {
        if (_atlasArrayCreated)
            return;
        _atlasArray = _device.CreateTexture(
            new TextureDesc(TextureKind.Texture2D, AtlasSize, AtlasSize,
                            Format.B8G8R8A8_UNorm, TextureBindFlags.ShaderResource,
                            arrayLayers: MaxLayers, mipLevels: 1,
                            debugName: "PreviewAtlasArray"),
            ReadOnlySpan<byte>.Empty);
        _atlasArrayCreated = true;
        EnsureLayer(0);
        ReserveWhitePixel();
    }

    private LayerState EnsureLayer(int index)
    {
        var ls = _layers[index];
        if (ls is not null)
            return ls;
        ls = new LayerState
        {
            Bytes  = new byte[AtlasSize * AtlasSize * 4],
            Packer = new RectPackerSimpleStack(new VectorInt2(AtlasSize, AtlasSize)),
        };
        _layers[index] = ls;
        if (index + 1 > _layerCount) _layerCount = index + 1;
        if (index > 0)
            s_logger.Info("Preview atlas layer {0} allocated (pool now {1}/{2}).",
                         index, _layerCount, MaxLayers);
        return ls;
    }

    private void ReserveWhitePixel()
    {
        var ls = _layers[0]!;
        var pos = ls.Packer!.TryAdd(new VectorInt2(WhitePixelBlockSize, WhitePixelBlockSize));
        if (!pos.HasValue)
            return;
        FillBlock(ls.Bytes, AtlasSize,
                  pos.Value.X, pos.Value.Y,
                  WhitePixelBlockSize, WhitePixelBlockSize,
                  0xFFFFFFFFu);
        _whitePixel = new AtlasEntry(0, new VectorInt2(pos.Value.X + 1, pos.Value.Y + 1));
        UploadRegion(0, pos.Value.X, pos.Value.Y, WhitePixelBlockSize, WhitePixelBlockSize);
    }

    private (int Layer, Vector2 Uv) GetAtlasUv(Texture? tex, Vector2 srcPixelCoord)
    {
        EnsureAtlasArray();
        AtlasEntry entry = EnsurePacked(tex);
        const float Inv = 1.0f / AtlasSize;
        return (entry.Layer, new Vector2(
            (entry.Origin.X + srcPixelCoord.X) * Inv,
            (entry.Origin.Y + srcPixelCoord.Y) * Inv));
    }

    private AtlasEntry EnsurePacked(Texture? tex)
    {
        if (tex is null || tex is TextureInvisible || tex.IsUnavailable)
            return _whitePixel;
        if (_texturePositions.TryGetValue(tex, out var existing))
            return existing;

        var padded = new VectorInt2(tex.Image.Width + Gutter * 2, tex.Image.Height + Gutter * 2);

        // Try every layer in order, allocating the next on demand. A packer
        // that returned null for one size keeps returning null for it, but a
        // smaller rect from a different texture might still fit.
        for (int i = 0; i < MaxLayers; i++)
        {
            var ls  = i < _layerCount ? _layers[i] : EnsureLayer(i);
            var pos = ls!.Packer!.TryAdd(padded);
            if (pos is null)
                continue;

            int paddedX = pos.Value.X;
            int paddedY = pos.Value.Y;
            var inner   = new VectorInt2(paddedX + Gutter, paddedY + Gutter);

            BlitWithGutter(ls.Bytes, AtlasSize, inner, tex.Image);
            UploadRegion(i, paddedX, paddedY, padded.X, padded.Y);

            var entry = new AtlasEntry(i, inner);
            _texturePositions[tex] = entry;
            return entry;
        }

        if (!_atlasPoolExhaustedReported)
        {
            _atlasPoolExhaustedReported = true;
            s_logger.Warn("Preview atlas pool exhausted ({0} layers, {1}x{1} each). " +
                         "Some textures will render as plain white. Consider raising MaxLayers " +
                         "or downscaling source textures.",
                         MaxLayers, AtlasSize);
        }
        return _whitePixel;
    }

    private static unsafe void BlitWithGutter(byte[] atlasBytes, int atlasSize, VectorInt2 inner, ImageC img)
    {
        int w = img.Width;
        int h = img.Height;
        byte[] src = img.ToByteArray();
        int rowBytes = w * 4;

        fixed (byte* atlasPtr = atlasBytes)
        fixed (byte* srcPtr   = src)
        {
            for (int y = 0; y < h; y++)
            {
                byte* dst = atlasPtr + ((inner.Y + y) * atlasSize + inner.X) * 4;
                SimdMemcpy(dst, srcPtr + y * rowBytes, rowBytes);
            }

            byte* topSrc = atlasPtr + ( inner.Y          * atlasSize + inner.X) * 4;
            byte* botSrc = atlasPtr + ((inner.Y + h - 1) * atlasSize + inner.X) * 4;
            for (int g = 1; g <= Gutter; g++)
            {
                byte* topDst = atlasPtr + ((inner.Y - g)         * atlasSize + inner.X) * 4;
                byte* botDst = atlasPtr + ((inner.Y + h - 1 + g) * atlasSize + inner.X) * 4;
                SimdMemcpy(topDst, topSrc, rowBytes);
                SimdMemcpy(botDst, botSrc, rowBytes);
            }

            for (int y = -Gutter; y < h + Gutter; y++)
            {
                int yc = y < 0 ? 0 : (y >= h ? h - 1 : y);
                byte* rowBase = atlasPtr + ((inner.Y + y) * atlasSize) * 4;
                uint  leftPx  = *(uint*)(atlasPtr + ((inner.Y + yc) * atlasSize + inner.X)         * 4);
                uint  rightPx = *(uint*)(atlasPtr + ((inner.Y + yc) * atlasSize + inner.X + w - 1) * 4);
                for (int g = 1; g <= Gutter; g++)
                {
                    *(uint*)(rowBase + (inner.X - g)         * 4) = leftPx;
                    *(uint*)(rowBase + (inner.X + w - 1 + g) * 4) = rightPx;
                }
            }
        }
    }

    // Ship the freshly-blitted CPU region to the GPU at (layer, x, y). With
    // mipLevels = 1, the subresource index is just the layer.
    private unsafe void UploadRegion(int layer, int x, int y, int w, int h)
    {
        var ls       = _layers[layer]!;
        int rowBytes = w * 4;
        var region   = new byte[rowBytes * h];
        fixed (byte* src = ls.Bytes)
        fixed (byte* dst = region)
        {
            for (int row = 0; row < h; row++)
            {
                SimdMemcpy(
                    dst + row * rowBytes,
                    src + ((y + row) * AtlasSize + x) * 4,
                    rowBytes);
            }
        }
        _device.UpdateTexture(_atlasArray, layer, x, y, w, h, rowBytes, region);
    }

    private static unsafe void FillBlock(byte[] atlasBytes, int atlasSize,
                                          int x, int y, int w, int h, uint px)
    {
        fixed (byte* ptr = atlasBytes)
        {
            for (int yy = 0; yy < h; yy++)
            {
                uint* row = (uint*)(ptr + ((y + yy) * atlasSize + x) * 4);
                for (int xx = 0; xx < w; xx++)
                    row[xx] = px;
            }
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
    private static unsafe void SimdMemcpy(byte* dst, byte* src, int byteCount)
    {
        int i = 0;
        if (Avx2.IsSupported)
        {
            int n = byteCount & ~31;
            for (; i < n; i += 32)
                Avx.Store(dst + i, Avx.LoadVector256(src + i));
        }
        else if (Sse2.IsSupported)
        {
            int n = byteCount & ~15;
            for (; i < n; i += 16)
                Sse2.Store(dst + i, Sse2.LoadVector128(src + i));
        }
        for (; i < byteCount; i++) dst[i] = src[i];
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
    private static uint PackColorRgba8(Vector3 c)
    {
        if (Sse2.IsSupported)
        {
            Vector128<float> v = Vector128.Create(c.X, c.Y, c.Z, 1.0f);
            v = Sse.Multiply(v, Vector128.Create(255.0f));
            Vector128<int>   vi = Sse2.ConvertToVector128Int32(v);
            Vector128<short> sh = Sse2.PackSignedSaturate(vi, vi);
            Vector128<byte>  by = Sse2.PackUnsignedSaturate(sh, sh);
            return by.AsUInt32().ToScalar();
        }
        uint r = (uint)Math.Clamp((int)(c.X * 255.0f + 0.5f), 0, 255);
        uint g = (uint)Math.Clamp((int)(c.Y * 255.0f + 0.5f), 0, 255);
        uint b = (uint)Math.Clamp((int)(c.Z * 255.0f + 0.5f), 0, 255);
        return r | (g << 8) | (b << 16) | (0xFFu << 24);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
    private static ushort PackUNorm16(float v) =>
        (ushort)Math.Clamp((int)(v * 65535.0f + 0.5f), 0, 65535);

    // ============================================================ Build path

    private PerObject? GetOrBuild(IWadObject obj)
    {
        if (_cache.TryGetValue(obj, out var existing))
        {
            if (obj is not ImportedGeometry imported || ReferenceEquals(imported.DirectXModel, existing.ImportedModel))
                return existing;

            _cache.Remove(obj);
            _device.Destroy(existing.Vb);
        }

        var per = Build(obj);
        if (per is not null)
            _cache[obj] = per;
        return per;
    }

    private PerObject? Build(IWadObject obj)
    {
        EnsureAtlasArray();

        var verts  = new List<ObjectVertex>();
        var bounds = new BoundingBox();
        bool boundsInit = false;

        void AccBounds(Vector3 p)
        {
            if (!boundsInit) { bounds = new BoundingBox(p, p); boundsInit = true; }
            else bounds = new BoundingBox(Vector3.Min(bounds.Minimum, p), Vector3.Max(bounds.Maximum, p));
        }

        var ranges = new List<DrawRange>(4);

        Matrix4x4[] transforms = [];
        WadMesh? posedSkin = null;

        if (obj is WadMoveable moveable)
        {
            var animations = moveable.Animations;
            var frame = animations.Count > 0 && animations[0].KeyFrames.Count > 0 ? animations[0].KeyFrames[0] : null;
            transforms = WadMoveablePose.ComputeBoneTransforms(moveable, frame);

            if (moveable.Skin is { VertexPositions.Count: > 0 } skin)
                posedSkin = WadMoveablePose.BakeSkin(moveable, skin, transforms);
        }

        // Group across all bones so additive faces follow the opaque geometry.
        for (int material = 0; material < 4; material++)
        {
            int first = verts.Count;

            if (obj is ImportedGeometry imported)
            {
                BuildImported(imported, verts, AccBounds, material);
            }
            else if (obj is WadStatic { Mesh: { } mesh })
            {
                AppendWadMesh(verts, mesh, Matrix4x4.Identity, AccBounds, material);
            }
            else if (obj is WadMoveable animated)
            {
                if (posedSkin is not null)
                    AppendWadMesh(verts, posedSkin, Matrix4x4.Identity, AccBounds, material);

                for (int i = 0; i < animated.Bones.Count; i++)
                {
                    if (animated.Bones[i].Mesh is { } part && (posedSkin is null || !part.Hidden))
                        AppendWadMesh(verts, part, transforms[i], AccBounds, material);
                }
            }

            if (verts.Count > first)
                ranges.Add(new DrawRange(material, first, verts.Count - first));
        }

        if (verts.Count == 0)
            return null;

        var span = MemoryMarshal.AsBytes(CollectionsMarshal.AsSpan(verts));
        var vb   = _device.CreateBuffer(
            new BufferDesc(
                sizeBytes: span.Length,
                usage:     BufferUsage.Immutable,
                bindFlags: BufferBindFlags.Vertex,
                debugName: "PreviewMesh"),
            span);

        return new PerObject
        {
            Ranges = [.. ranges],
            Vb          = vb,
            VertexCount = verts.Count,
            ImportedModel = (obj as ImportedGeometry)?.DirectXModel,
            Bounds      = boundsInit ? bounds : new BoundingBox(Vector3.Zero, Vector3.Zero),
        };
    }

    private void BuildImported(ImportedGeometry imp, List<ObjectVertex> verts, Action<Vector3> trackBounds, int material)
    {
        var model = imp.DirectXModel;
        if (model?.Meshes is null)
            return;

        foreach (var mesh in model.Meshes)
        {
            if (mesh.Vertices is null || mesh.Indices is null)
                continue;
            bool hasColors = mesh.HasVertexColors;
            foreach (var submesh in mesh.Submeshes.Values)
            {
                var source = submesh.Material;
                int group = (source.DoubleSided ? 1 : 0) | (source.AdditiveBlending ? 2 : 0);

                if (group != material)
                    continue;

                var tex = source.Texture;
                int baseIdx = submesh.BaseIndex;
                int count   = submesh.NumIndices;
                for (int k = 0; k < count; k++)
                {
                    int vi = mesh.Indices[baseIdx + k];
                    var v = mesh.Vertices[vi];
                    Vector3 col      = hasColors ? v.Color : Vector3.One;
                    // v.UV is already in source-pixel space (PremultiplyUV
                    // applied at import time), so we hand it straight to
                    // GetAtlasUv without rescaling.
                    var (layer, uv) = GetAtlasUv(tex, v.UV);
                    verts.Add(new ObjectVertex
                    {
                        Position = v.Position,
                        Color    = PackColorRgba8(col),
                        UvU      = PackUNorm16(uv.X),
                        UvV      = PackUNorm16(uv.Y),
                        Layer    = (uint)layer,
                    });
                    trackBounds(v.Position);
                }
            }
        }
    }

    private void AppendWadMesh(List<ObjectVertex> verts, WadMesh mesh, Matrix4x4 transform, Action<Vector3> trackBounds,
        int material = -1, List<SkinWeight>? weights = null, List<int>? indices = null)
    {
        if (mesh is null)
            return;
        var pos = mesh.VertexPositions;
        var col = mesh.VertexColors;
        bool hasColors = col is not null && col.Count == pos.Count;

        foreach (var poly in mesh.Polys)
        {
            var ta = poly.Texture;
            int group = (ta.DoubleSided ? 1 : 0) | (ta.BlendMode == BlendMode.Additive ? 2 : 0);

            if (material >= 0 && material != group)
                continue;

            // Half-pixel inset -- mirrors legacy ObjectMesh.FromWad2 which calls
            // poly.CorrectTexCoords(0.5f) to keep bilinear filtering from
            // sampling the atlas gutter at face edges (the "bordino" effect).
            var coords = Bilinear ? poly.CorrectTexCoords(0.5f) : ta.TexCoords;
            var (layer0, uv0) = GetAtlasUv(ta.Texture, coords[0]);
            var (_,      uv1) = GetAtlasUv(ta.Texture, coords[1]);
            var (_,      uv2) = GetAtlasUv(ta.Texture, coords[2]);
            var (_,      uv3) = poly.Shape == WadPolygonShape.Quad
                                ? GetAtlasUv(ta.Texture, coords[3])
                                : (layer0, default(Vector2));

            // All UVs of a single poly target the same texture -- one layer.
            uint layer = (uint)layer0;

            if (poly.Shape == WadPolygonShape.Triangle)
            {
                Push(poly.Index0, layer, uv0);
                Push(poly.Index1, layer, uv1);
                Push(poly.Index2, layer, uv2);
            }
            else
            {
                Push(poly.Index0, layer, uv0);
                Push(poly.Index1, layer, uv1);
                Push(poly.Index2, layer, uv2);
                Push(poly.Index0, layer, uv0);
                Push(poly.Index2, layer, uv2);
                Push(poly.Index3, layer, uv3);
            }
        }

        void Push(int i, uint layer, Vector2 uv)
        {
            if (i < 0 || i >= pos.Count)
                return;
            Vector3 c = hasColors && col is not null ? col[i] : Vector3.One;
            indices?.Add(i);
            weights?.Add(mesh.HasWeights ? SkinWeight.FromVertex(mesh.VertexWeights[i]) : SkinWeight.Root);
            Vector3 p = Vector3.Transform(pos[i], transform);
            verts.Add(new ObjectVertex
            {
                Position = p,
                Color    = PackColorRgba8(c),
                UvU      = PackUNorm16(uv.X),
                UvV      = PackUNorm16(uv.Y),
                Layer    = layer,
            });
            trackBounds(p);
        }
    }

    public void Dispose()
    {
        InvalidateAll();

        if (_spritePipeline.IsValid)
            _device.Destroy(_spritePipeline);

        if (_spriteVertices.IsValid)
            _device.Destroy(_spriteVertices);

        if (_spriteSampler.IsValid)
            _device.Destroy(_spriteSampler);

        if (_pointSampler.IsValid)
            _device.Destroy(_pointSampler);

        if (_sampler.IsValid)            _device.Destroy(_sampler);
        if (_dynamicInstanceVb.IsValid)  _device.Destroy(_dynamicInstanceVb);
        foreach (var view in _additionalViews)
            _device.Destroy(view);

        _additionalViews.Clear();

        if (_viewCb.IsValid)             _device.Destroy(_viewCb);
        if (_skinConstants.IsValid)
            _device.Destroy(_skinConstants);

        foreach (var pipeline in _pipelines)
        {
            if (pipeline.IsValid)
                _device.Destroy(pipeline);
        }
    }
}
