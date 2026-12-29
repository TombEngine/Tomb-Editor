#nullable enable
using NLog;
using System;
using System.Buffers;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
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
    /// <summary>Number of bone transforms in the skinned object shader palette.</summary>
    public const int MaxBones = 128;

    /// <summary>Render-only geometry. Mesh data can be shared with the source WAD and must not be edited.</summary>
    public readonly record struct Part(WadMesh Mesh, Matrix4x4 Transform)
    {
        /// <summary>Identifies the skin even when its pose has been baked into a separate mesh.</summary>
        public bool IsSkin { get; init; }
    }

    /// <summary>A skin only replaces hidden rigid meshes when it can draw triangles.</summary>
    public static WadMesh? GetRenderableSkin(WadMoveable model)
    {
        if (model.Skin is not { VertexPositions.Count: > 0 } skin)
            return null;

        int vertexCount = skin.VertexPositions.Count;

        foreach (ref readonly var face in CollectionsMarshal.AsSpan(skin.Polys))
        {
            if (!face.HasValidIndices(vertexCount))
                continue;

            // Both halves of a quad share the diagonal from corner 1 to corner 3.
            int end = face.IsTriangle ? face.Index2 : face.Index3;

            if (face.Index1 == end)
                continue;

            if (face.Index0 != face.Index1 && face.Index0 != end)
                return skin;

            if (!face.IsTriangle && face.Index2 != face.Index1 && face.Index2 != end)
                return skin;
        }

        return null;
    }

    /// <summary>Uses the skeleton's first pose even when a separate model supplies the meshes.</summary>
    public static Part[] BuildDefaultPose(WadMoveable skeleton, WadMoveable model, bool showSkin)
    {
        if (skeleton.Bones.Count != model.Bones.Count)
            throw new ArgumentException("The mesh and skeleton bone counts must match.", nameof(model));

        var animations = skeleton.Animations;
        var frame = animations.Count > 0 && animations[0].KeyFrames.Count > 0 ? animations[0].KeyFrames[0] : null;
        var transforms = ComputeBoneTransforms(skeleton, frame);
        var skin = showSkin ? GetRenderableSkin(model) : null;
        var bones = model.Bones;
        int count = skin is null ? 0 : 1;

        foreach (var bone in bones)
        {
            if (bone.Mesh is { } mesh && (skin is null || !mesh.Hidden))
                count++;
        }

        var parts = new Part[count];
        int index = 0;

        if (skin is not null)
        {
            var posed = frame is null ? skin : BakeSkin(skeleton, skin, transforms);
            parts[index++] = new Part(posed, Matrix4x4.Identity) { IsSkin = true };
        }

        for (int i = 0; i < bones.Count; i++)
        {
            if (bones[i].Mesh is { } mesh && (skin is null || !mesh.Hidden))
                parts[index++] = new Part(mesh, transforms[i]);
        }

        return parts;
    }

    private static Matrix4x4[] ComputeBoneTransforms(WadMoveable mv, WadKeyFrame? frame)
    {
        int n = mv.Bones.Count;
        var transforms = new Matrix4x4[n];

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
    private static WadMesh BakeSkin(WadMoveable skeleton, WadMesh skin, ReadOnlySpan<Matrix4x4> transforms)
    {
        var bind = ComputeBoneTransforms(skeleton, null);
        Span<Matrix4x4> palette = stackalloc Matrix4x4[WadMoveablePose.MaxBones];
        palette.Fill(Matrix4x4.Identity);
        int count = Math.Min(palette.Length, Math.Min(bind.Length, transforms.Length));

        for (int i = 0; i < count; i++)
        {
            // Bind transforms contain only translations.
            palette[i] = Matrix4x4.CreateTranslation(-bind[i].Translation) * transforms[i];
        }

        // Only positions and normals change. The topology and vertex attributes belong to the source WAD.
        int vertexCount = skin.VertexPositions.Count;
        bool hasWeights = skin.HasWeights;
        bool hasNormals = skin.HasNormals;
        var result = new WadMesh
        {
            Name = skin.Name,
            LightingType = skin.LightingType,
            Hidden = skin.Hidden,
            Polys = skin.Polys,
            VertexColors = skin.VertexColors,
            VertexAttributes = skin.VertexAttributes
        };
        result.VertexPositions.EnsureCapacity(vertexCount);

        if (hasNormals)
            result.VertexNormals.EnsureCapacity(vertexCount);

        var minimum = new Vector3(float.MaxValue);
        var maximum = new Vector3(float.MinValue);

        for (int i = 0; i < vertexCount; i++)
        {
            var blend = hasWeights ? SkinWeight.FromVertex(skin.VertexWeights[i], count) : SkinWeight.Root;
            var sourcePosition = skin.VertexPositions[i];
            var sourceNormal = hasNormals ? skin.VertexNormals[i] : Vector3.Zero;
            var position = Vector3.Zero;
            var normal = Vector3.Zero;

            for (int j = 0; j < 4; j++)
            {
                float weight = blend.Weights[j];

                if (weight == 0.0f)
                    continue;

                ref readonly var matrix = ref palette[(int)(blend.Indices >> (8 * j)) & 255];
                position += Vector3.Transform(sourcePosition, matrix) * weight;

                if (hasNormals)
                    normal += Vector3.TransformNormal(sourceNormal, matrix) * weight;
            }

            result.VertexPositions.Add(position);
            minimum = Vector3.Min(minimum, position);
            maximum = Vector3.Max(maximum, position);

            if (hasNormals)
                result.VertexNormals.Add(normal.LengthSquared() > 0.0f ? Vector3.Normalize(normal) : sourceNormal);
        }

        result.BoundingBox = new BoundingBox(minimum, maximum);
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

    private const int FullTextureLimit = AtlasSize - Gutter * 2;

    private readonly RectPackerSimpleStack?[] _packers = new RectPackerSimpleStack?[MaxLayers];
    private TextureHandle _atlasArray;
    private int _capacity;
    private int _textureLimit = FullTextureLimit;

    /// <summary>At least one texture could not fit since the last cache reset.</summary>
    public bool AtlasExhausted { get; private set; }

    public bool HasPackedTextures => _texturePositions.Count > 0;

    private readonly record struct AtlasEntry(int Layer, Vector2 Origin, Vector2 Scale);

    private readonly Dictionary<(Texture Texture, bool Repeat), AtlasEntry> _texturePositions = new();
    private AtlasEntry _whitePixel;

    private sealed class PerObject
    {
        public BufferHandle Vb;
        public int          VertexCount;
        public BoundingBox  Bounds;
        public DrawRange[] Ranges = [];
        public int OpaqueRangeCount;
        public ImportedGeometry.Model? ImportedModel;
        public BufferHandle Weights;
        public int? BoneCount;
        public ObjectVertex[]? DynamicVertices;
        public int[] SourceIndices = [];
    }
    private readonly Dictionary<IWadObject, PerObject> _cache = new(ReferenceEqualityComparer.Instance);
    private readonly Dictionary<WadMesh, PerObject>    _meshCache = new(ReferenceEqualityComparer.Instance);

    private readonly IRhiDevice    _device;
    private readonly record struct DrawRange(int Material, int First, int Count);

    private readonly PipelineDesc _objectPipeline;
    private readonly PipelineHandle[] _pipelines = new PipelineHandle[32];
    private PipelineDesc? _skinPipeline;
    private BufferHandle _skinConstants;

    private readonly Dictionary<WadMesh, PerObject> _skinCache = new(ReferenceEqualityComparer.Instance);
    private readonly BufferHandle   _viewCb;
    private readonly List<BufferHandle> _additionalViews = [];
    private BufferHandle _previewInstances;
    private BufferHandle _dynamicInstanceVb;
    private int                     _dynamicInstanceCapacity;
    private byte[]                  _batchCpu = new byte[InstanceStride * 16];
    private readonly List<(WadMesh Source, PerObject Mesh, int InstanceOffset)> _pendingDraws = [];
    private bool _canReclaimAtlas;
    private int                     _pendingInstanceCount;
    private readonly SamplerHandle _sampler;
    private SamplerHandle _pointSampler;
    private bool _useVertexLuminance;
    private bool _bilinear = true;
    private WadMeshPicker? _picker;

    // A smaller inset keeps point samples inside the face at antialiased edges.
    internal float TextureInset => Bilinear ? 0.5f : 0.15f;

    /// <summary>Tests a rigid preview mesh with the current texture filter and transparency settings.</summary>
    public bool TryPickMesh(WadMesh mesh, Matrix4x4 transform, Ray ray, ref float nearest)
    {
        _picker ??= new WadMeshPicker();
        return _picker.TryPick(mesh, transform, ray, ref nearest, AlphaTest, Bilinear, TextureInset, cullBackfaces: true);
    }

    /// <summary>Allow atlas replacement between draws when each frame contains only one object or sprite.</summary>
    public bool SingleObjectPreview { get; init; }

    public bool AlphaTest { get; set; } = true;

    /// <summary>Blend ordinary faces after alpha testing. Additive materials retain their own blend mode.</summary>
    public bool BlendTransparentFaces { get; set; } = true;

    /// <summary>Draw the edges of every face, opaque and unculled, instead of filling them. Needs <see cref="RhiCapabilities.SupportsWireframe"/>.</summary>
    public bool Wireframe { get; set; }

    /// <summary>Classic engines shade vertices by luminance. Set before queuing any meshes.</summary>
    public bool UseVertexLuminance
    {
        get => _useVertexLuminance;
        set
        {
            if (_useVertexLuminance == value)
                return;

            InvalidateGeometry();
            _useVertexLuminance = value;
        }
    }

    public bool Bilinear
    {
        get => _bilinear;
        set
        {
            if (_bilinear == value)
                return;

            if (!value)
                EnsurePointSampler();

            // Filtering changes the inset baked into the atlas coordinates.
            InvalidateGeometry();
            _bilinear = value;
        }
    }

    private readonly List<ObjectVertex> _scratchVertices = [];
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
                new VertexAttribute("COLOR",    0, Format.R32_UInt,  bufferSlot: 0, offset: 12),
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
    }

    private BufferHandle GetPreviewInstances()
    {
        if (_previewInstances.IsValid)
            return _previewInstances;

        // A single Vulkan submission can contain both unlit WAD previews and vertex-colored imported models.
        ReadOnlySpan<InstanceData> instances =
        [
            new() { Model = Matrix4x4.Identity, Tint = Vector4.One },
            new() { Model = Matrix4x4.Identity, Tint = new Vector4(Vector3.One, 0.0f) }
        ];
        var bytes = MemoryMarshal.AsBytes(instances);
        _previewInstances = _device.CreateBuffer(new BufferDesc(bytes.Length, BufferUsage.Immutable,
            BufferBindFlags.Vertex, debugName: "PreviewInstances"), bytes);
        return _previewInstances;
    }

    private void EnsureBatchCapacity(int instanceCount)
    {
        int needed = instanceCount * InstanceStride;
        if (_batchCpu.Length < needed)
            Array.Resize(ref _batchCpu, Math.Max(needed, _batchCpu.Length * 2));

        if (_dynamicInstanceCapacity >= instanceCount)
            return;
        int newCap = Math.Max(16, _dynamicInstanceCapacity);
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

    /// <summary>Releases complete object meshes while retaining the shared texture atlas and editable mesh buffers.</summary>
    public void ClearObjectGeometry()
    {
        foreach (var per in _cache.Values)
        {
            if (per.Vb.IsValid)
                _device.Destroy(per.Vb);
        }

        _cache.Clear();
    }

    private void ReleasePreviousPreview()
    {
        if (!SingleObjectPreview)
            return;

        if (_textureLimit != FullTextureLimit)
            InvalidateAll();
        else if (_cache.Count > 0)
            ClearObjectGeometry();
    }

    private void InvalidateGeometry()
    {
        _picker?.Clear();
        ClearObjectGeometry();

        foreach (var per in _meshCache.Values)
            if (per.Vb.IsValid) _device.Destroy(per.Vb);
        _meshCache.Clear();

        foreach (var skin in _skinCache.Values)
        {
            _device.Destroy(skin.Vb);
            _device.Destroy(skin.Weights);
        }

        _skinCache.Clear();
    }

    /// <summary>Retry an isolated preview at a smaller texture size after all pending draws have completed.</summary>
    public bool TryReduceTextureLimit()
    {
        if (!AtlasExhausted || _textureLimit == 1)
            return false;

        int nextLimit = Math.Max(1, _textureLimit / 2 - Gutter);
        InvalidateAll();
        _textureLimit = nextLimit;
        return true;
    }

    public void InvalidateAll()
    {
        _textureLimit = FullTextureLimit;
        InvalidateGeometry();
        _scratchVertices.Clear();
        _scratchVertices.TrimExcess();
        _texturePositions.Clear();
        Array.Clear(_packers);
        _capacity = 0;
        _whitePixel = default;
        AtlasExhausted = false;

        if (_atlasArray.IsValid)
        {
            _device.Destroy(_atlasArray);
            _atlasArray = default;
        }
    }

    public void InvalidateMesh(WadMesh mesh)
    {
        if (mesh is null)
            return;

        _picker?.Clear();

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

    private void DrawRanges(ICommandList commands, ReadOnlySpan<DrawRange> ranges, bool skinned, ref int active)
    {
        bool bound = false;

        foreach (var range in ranges)
        {
            int previous = active;
            BindMaterial(commands, (AlphaTest ? range.Material : range.Material & 1) + (skinned ? 4 : 0), ref active);

            // Each OpenGL material pipeline owns a separate vertex array.
            if (!bound || previous != active)
            {
                commands.SetVertexBuffers(_scratchVbs);
                bound = true;
            }

            commands.Draw(range.Count, 1, range.First);
        }
    }

    private void BindMaterial(ICommandList commands, int index, ref int active)
    {
        // Wireframe pipelines draw every edge with no culling and no blending.
        if (Wireframe)
            index = 16 | 1 | (index & 4);
        else if (AlphaTest && (BlendTransparentFaces || (index & 2) != 0))
            index |= 8;

        if (index == active)
            return;

        if (!_pipelines[index].IsValid)
        {
            var description = (index & 4) == 0 ? _objectPipeline : _skinPipeline ??= CreateSkinPipeline();
            description.Rasterizer = new RasterizerState((index & 1) == 0 ? CullMode.Back : CullMode.None, (index & 16) == 0 ? FillMode.Solid : FillMode.Wireframe);
            description.DepthStencil = (index & 2) != 0 ? DepthStencilState.DepthReadOnly : DepthStencilState.Default;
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
                new("COLOR", 0, Format.R32_UInt, 0, 12),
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

    /// <summary>Flushes queued rigid bones and the weighted skin together, with additive faces after opaque geometry.</summary>
    public void RenderSkin(ICommandList commands, WadMesh skin, Matrix4x4 viewProjection, ReadOnlySpan<Matrix4x4> palette)
    {
        int count = Math.Min(palette.Length, WadMoveablePose.MaxBones);
        var mesh = PrepareMeshBatch(skin, count);

        if (mesh is null)
        {
            FlushMeshBatch(commands, viewProjection);
            return;
        }

        int bufferSize = Unsafe.SizeOf<SceneView>() + WadMoveablePose.MaxBones * 64;

        if (!_skinConstants.IsValid)
            _skinConstants = _device.CreateBuffer(new BufferDesc(bufferSize, BufferUsage.DynamicUniform, BufferBindFlags.Constant), []);

        Span<byte> data = stackalloc byte[bufferSize];
        var view = new SceneView { ViewProjection = viewProjection, AlphaCutoff = AlphaTest ? 0.01f : -1.0f };
        MemoryMarshal.Write(data, in view);
        var matrices = MemoryMarshal.Cast<byte, Matrix4x4>(data[Unsafe.SizeOf<SceneView>()..]);
        palette[..count].CopyTo(matrices);
        matrices[count..].Fill(Matrix4x4.Identity);

        commands.UpdateBuffer(_skinConstants, 0, data);
        FlushMeshBatch(commands, viewProjection, 0, mesh);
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
        _canReclaimAtlas = HasPackedTextures;
        _pendingDraws.Clear();
        _pendingInstanceCount = 0;
    }

    /// <summary>Honor the mesh lighting mode when previewing a static or skeleton.</summary>
    public void QueueLitMesh(WadMesh mesh, Matrix4x4 model)
    {
        var tint = mesh.LightingType == WadMeshLightingType.Normals ? Vector4.One : new Vector4(Vector3.One, 0.0f);
        QueueMesh(mesh, model, tint);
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

        int instanceIndex = _pendingInstanceCount;
        EnsureBatchCapacity(instanceIndex + 1);

        var data = new InstanceData
        {
            Model = Matrix4x4.Transpose(model),
            Tint  = tint,
        };
        MemoryMarshal.Write(_batchCpu.AsSpan(instanceIndex * InstanceStride), in data);

        _pendingDraws.Add((mesh, per, instanceIndex * InstanceStride));
        _pendingInstanceCount++;
    }

    public void FlushMeshBatch(ICommandList cl, Matrix4x4 viewProjection, int viewIndex = 0)
    {
        PrepareMeshBatch(null, 0);
        FlushMeshBatch(cl, viewProjection, viewIndex, null);
    }

    private PerObject? PrepareMeshBatch(WadMesh? skin, int boneCount)
    {
        var weighted = skin is null ? null : GetOrBuildMesh(skin, boneCount);

        // All queued buffers contain atlas coordinates. Repack the entire batch before
        // binding any of them, including the skin that may have filled the last layer.
        while (SingleObjectPreview && AtlasExhausted)
        {
            if (_canReclaimAtlas)
            {
                _canReclaimAtlas = false;
                InvalidateAll();
            }
            else if (!TryReduceTextureLimit())
            {
                break;
            }

            for (int i = 0; i < _pendingDraws.Count; i++)
            {
                var (source, previous, offset) = _pendingDraws[i];
                var rebuilt = GetOrBuildMesh(source, dynamicVertices: previous.DynamicVertices is not null)
                    ?? throw new InvalidOperationException("Queued mesh geometry changed while repacking the atlas.");
                _pendingDraws[i] = (source, rebuilt, offset);
            }

            weighted = skin is null ? null : GetOrBuildMesh(skin, boneCount);
        }

        return weighted;
    }

    private void FlushMeshBatch(ICommandList cl, Matrix4x4 viewProjection, int viewIndex, PerObject? skin)
    {
        if ((_pendingInstanceCount == 0 && skin is null) || !_atlasArray.IsValid)
            return;

        int active = -1;
        bool hasAdditive = false;

        if (_pendingInstanceCount > 0)
        {
            cl.UpdateBuffer(_dynamicInstanceVb, 0, _batchCpu.AsSpan(0, _pendingInstanceCount * InstanceStride));
            BindView(cl, viewProjection, viewIndex);

            hasAdditive = DrawRigidMeshes(cl, false, ref active);
        }

        if (skin is not null)
        {
            BindMeshResources(cl, _skinConstants);
            _scratchVbs[0] = new VertexBufferBinding(skin.Vb, 0);
            _scratchVbs[1] = new VertexBufferBinding(skin.Weights, 0);
            DrawRanges(cl, skin.Ranges, true, ref active);
        }

        if (hasAdditive)
        {
            if (skin is not null)
                BindMeshResources(cl, GetViewBuffer(viewIndex));

            DrawRigidMeshes(cl, true, ref active);
        }

        _pendingDraws.Clear();
        _pendingInstanceCount = 0;
    }

    private bool DrawRigidMeshes(ICommandList commands, bool additive, ref int active)
    {
        bool hasAdditive = false;

        foreach (var (_, mesh, instanceOffset) in _pendingDraws)
        {
            ReadOnlySpan<DrawRange> ranges = mesh.Ranges;
            int split = AlphaTest ? mesh.OpaqueRangeCount : ranges.Length;
            hasAdditive |= split < ranges.Length;
            ranges = additive ? ranges[split..] : ranges[..split];

            if (ranges.IsEmpty)
                continue;

            _scratchVbs[0] = new VertexBufferBinding(mesh.Vb, 0);
            _scratchVbs[1] = new VertexBufferBinding(_dynamicInstanceVb, instanceOffset);
            DrawRanges(commands, ranges, false, ref active);
        }

        return hasAdditive;
    }

    private BufferHandle GetViewBuffer(int viewIndex)
    {
        // Distinct camera constants must survive until all frames in the batch are submitted.
        while (_additionalViews.Count < viewIndex)
        {
            var desc = new BufferDesc(Unsafe.SizeOf<SceneView>(), BufferUsage.DynamicUniform, BufferBindFlags.Constant);
            _additionalViews.Add(_device.CreateBuffer(desc, []));
        }

        return viewIndex == 0 ? _viewCb : _additionalViews[viewIndex - 1];
    }

    private void BindView(ICommandList cl, Matrix4x4 viewProjection, int viewIndex)
    {
        var view = GetViewBuffer(viewIndex);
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

        BindMeshResources(cl, view);
    }

    private void BindMeshResources(ICommandList commands, BufferHandle constants)
    {
        _scratchCbuf[0] = constants;
        _scratchTex[0] = _atlasArray;
        _scratchSamp[0] = Bilinear ? _sampler : _pointSampler;
        commands.SetBindings(new Bindings
        {
            ConstantBuffers = _scratchCbuf,
            Textures = _scratchTex,
            Samplers = _scratchSamp
        });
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
    /// <param name="colorsOnly">Keep the cached positions and bounds when editing lighting alone.</param>
    public void UpdateDeformation(ICommandList commands, WadMesh mesh, bool colorsOnly = false)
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
            vertices[i].Color = PackVertexColor(hasColors ? mesh.VertexColors[index] : Vector3.One);

            if (colorsOnly)
                continue;

            var position = mesh.VertexPositions[index];
            vertices[i].Position = position;
            minimum = Vector3.Min(minimum, position);
            maximum = Vector3.Max(maximum, position);
        }

        if (!colorsOnly)
            cached.Bounds = new BoundingBox(minimum, maximum);

        commands.UpdateBuffer(cached.Vb, 0, MemoryMarshal.AsBytes(vertices.AsSpan()));
    }

    private PerObject? GetOrBuildMesh(WadMesh mesh, int? boneCount = null, bool dynamicVertices = false)
    {
        var cache = boneCount.HasValue ? _skinCache : _meshCache;

        if (cache.TryGetValue(mesh, out var existing))
        {
            if (existing.BoneCount == boneCount)
                return existing;

            // The same mesh can be previewed against a skeleton with a different set of valid influences.
            cache.Remove(mesh);
            _device.Destroy(existing.Vb);
            _device.Destroy(existing.Weights);
        }

        EnsureAtlasArray();

        var verts = _scratchVertices;
        verts.Clear();

        var bounds = new BoundingBox();
        bool boundsInit = false;
        void AccBounds(Vector3 p)
        {
            if (!boundsInit) { bounds = new BoundingBox(p, p); boundsInit = true; }
            else bounds = new BoundingBox(Vector3.Min(bounds.Minimum, p), Vector3.Max(bounds.Maximum, p));
        }
        List<int>? indices = dynamicVertices ? [] : null;
        List<SkinWeight>? weights = boneCount.HasValue ? [] : null;
        var ranges = new List<DrawRange>(4);

        for (int material = 0; material < 4; material++)
        {
            int first = verts.Count;
            AppendWadMesh(verts, mesh, Matrix4x4.Identity, AccBounds, material, weights, indices, boneCount.GetValueOrDefault());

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
        per.OpaqueRangeCount = ranges.Count;

        while (per.OpaqueRangeCount > 0 && (per.Ranges[per.OpaqueRangeCount - 1].Material & 2) != 0)
            per.OpaqueRangeCount--;

        if (indices is not null)
        {
            per.DynamicVertices = verts.ToArray();
            per.SourceIndices = indices.ToArray();
        }

        if (weights is not null)
        {
            var bytes = MemoryMarshal.AsBytes(CollectionsMarshal.AsSpan(weights));
            per.BoneCount = boneCount;
            per.Weights = _device.CreateBuffer(new BufferDesc(bytes.Length, BufferUsage.Immutable, BufferBindFlags.Vertex), bytes);
        }

        cache[mesh] = per;
        return per;
    }

    public ArcBallCamera? CreateCamera(IWadObject obj, float fieldOfView)
    {
        if (!TryGetBounds(obj, out var bounds))
            return null;

        float radius = GetFramingRadius(bounds, obj is WadMoveable) * 1.15f;
        return new ArcBallCamera(bounds.Center, MathC.DegToRad(35), MathC.DegToRad(35),
            -MathF.PI / 2.0f, MathF.PI / 2.0f, radius * 3.0f, 50.0f, 1000000.0f, MathC.DegToRad(fieldOfView));
    }

    /// <summary>
    /// Frames an object with the radius halfway between the inscribed and circumscribed spheres of its bounds,
    /// as the classic previews and thumbnails did. For a moveable the inscribed sphere follows the horizontal
    /// extent only, which keeps tall characters at the size users know from those previews.
    /// </summary>
    private static float GetFramingRadius(BoundingBox bounds, bool horizontalInscribedSphere)
    {
        var size = bounds.Size;
        float inscribed = (horizontalInscribedSphere ? MathF.Max(size.X, size.Z) : MathF.Max(MathF.Max(size.X, size.Y), size.Z)) * 0.5f;
        float circumscribed = size.Length() * 0.5f;
        return (inscribed + circumscribed) * 0.5f;
    }

    public bool TryGetBounds(IWadObject obj, out BoundingBox box)
    {
        // A selection may change several times before WPF draws the next frame.
        // Thumbnail batches still prepare GPU resources before recording any draws.
        var cached = SingleObjectPreview ? GetCached(obj) : GetOrBuild(obj);

        if (cached is not null)
        {
            box = cached.Bounds;
            return true;
        }

        if (SingleObjectPreview)
            return TryMeasureBounds(obj, out box);

        box = default;
        return false;
    }

    private static bool TryMeasureBounds(IWadObject obj, out BoundingBox box)
    {
        var minimum = new Vector3(float.MaxValue);
        var maximum = new Vector3(float.MinValue);

        void Include(Vector3 position)
        {
            minimum = Vector3.Min(minimum, position);
            maximum = Vector3.Max(maximum, position);
        }

        void IncludeMesh(WadMesh mesh, Matrix4x4 transform)
        {
            var positions = mesh.VertexPositions;

            foreach (ref readonly var face in CollectionsMarshal.AsSpan(mesh.Polys))
            {
                if (!face.HasValidIndices(positions.Count))
                    continue;

                Include(Vector3.Transform(positions[face.Index0], transform));
                Include(Vector3.Transform(positions[face.Index1], transform));
                Include(Vector3.Transform(positions[face.Index2], transform));

                if (!face.IsTriangle)
                    Include(Vector3.Transform(positions[face.Index3], transform));
            }
        }

        switch (obj)
        {
            case WadStatic { Mesh: { } mesh }:
                IncludeMesh(mesh, Matrix4x4.Identity);
                break;
            case WadMoveable moveable:
                foreach (var part in WadMoveablePose.BuildDefaultPose(moveable, moveable, showSkin: true))
                    IncludeMesh(part.Mesh, part.Transform);

                break;
            case ImportedGeometry { LoadedModel: { } model }:
                foreach (var imported in model.Meshes)
                {
                    foreach (int index in imported.Indices)
                        Include(imported.Vertices[index].Position);
                }

                break;
        }

        if (minimum.X > maximum.X)
        {
            box = default;
            return false;
        }

        box = new BoundingBox(minimum, maximum);
        return true;
    }

    // A preview has no fog, but Sprite.hlsl reads one for each vertex.
    [StructLayout(LayoutKind.Sequential)]
    private readonly record struct SpriteVertex(Vector2 Position, Vector2 Uv, uint Color, uint Layer, uint Fog = 0);

    private PipelineHandle _spritePipeline;
    private readonly List<BufferHandle> _spriteVertices = [];

    private void EnsurePointSampler()
    {
        if (!_pointSampler.IsValid)
            _pointSampler = _device.CreateSampler(new SamplerDesc(FilterMode.Nearest, AddressMode.Clamp));
    }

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
                new("TEXCOORD", 1, Format.R32_UInt, 0, 20),
                new("TEXCOORD", 2, Format.R8G8B8A8_UNorm, 0, 24)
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

        EnsurePointSampler();
    }

    /// <summary>Pack before recording a batch so atlas growth cannot invalidate earlier draws.</summary>
    public void PrepareSprite(WadTexture texture) => GetSpriteEntry(texture);

    private AtlasEntry GetSpriteEntry(WadTexture texture)
    {
        ReleasePreviousPreview();

        EnsureAtlasArray();
        var entry = EnsurePacked(texture);

        if (!SingleObjectPreview || !AtlasExhausted)
            return entry;

        InvalidateAll();
        EnsureAtlasArray();
        return EnsurePacked(texture);
    }

    /// <summary>Fits a sprite inside the viewport with a five percent margin on each side.</summary>
    public void RenderSprite(ICommandList commands, WadTexture texture, int width, int height, int viewIndex = 0)
    {
        if (!_spritePipeline.IsValid)
            CreateSpritePipeline();

        var size = new Vector2(texture.Image.Width, texture.Image.Height);
        var viewport = new Vector2(width, height);
        var scale = viewport / size;
        var extent = size * (0.45f * Math.Min(scale.X, scale.Y));
        var min = viewport * 0.5f - extent;
        var max = viewport * 0.5f + extent;

        // Interpolate between texel centers in the packed image, including resized sprites.
        var entry = GetSpriteEntry(texture);
        int layer = entry.Layer;
        var inset = new Vector2(0.5f);
        var start = (entry.Origin + inset) / AtlasSize;
        var end = (entry.Origin + size * entry.Scale - inset) / AtlasSize;

        if (entry.Scale == Vector2.Zero)
            start = end = entry.Origin / AtlasSize;

        var topLeft = new SpriteVertex(min, start, uint.MaxValue, (uint)layer);
        var bottomRight = new SpriteVertex(max, end, uint.MaxValue, (uint)layer);
        ReadOnlySpan<SpriteVertex> vertices =
        [
            topLeft, new(new(max.X, min.Y), new(end.X, start.Y), uint.MaxValue, (uint)layer), bottomRight,
            topLeft, bottomRight, new(new(min.X, max.Y), new(start.X, end.Y), uint.MaxValue, (uint)layer)
        ];
        ReadOnlySpan<Vector4> parameters = [new(2.0f / width, 2.0f / height, 0.0f, 0.0f)];

        while (_spriteVertices.Count <= viewIndex)
        {
            var desc = new BufferDesc(6 * Unsafe.SizeOf<SpriteVertex>(), BufferUsage.DynamicVertex, BufferBindFlags.Vertex);
            _spriteVertices.Add(_device.CreateBuffer(desc, []));
        }

        var view = GetViewBuffer(viewIndex);
        commands.UpdateBuffer(view, 0, MemoryMarshal.AsBytes(parameters));
        commands.UpdateBuffer(_spriteVertices[viewIndex], 0, MemoryMarshal.AsBytes(vertices));
        commands.SetPipeline(_spritePipeline);
        commands.SetBindings(new Bindings
        {
            ConstantBuffers = [view],
            Textures = [_atlasArray],
            Samplers = [_pointSampler]
        });
        commands.SetVertexBuffers([new(_spriteVertices[viewIndex], 0)]);
        commands.Draw(6, 1, 0);
    }

    public void Render(ICommandList cl, IWadObject obj, Matrix4x4 viewProjection, int viewIndex = 0)
    {
        if (obj is null)
            return;
        var per = GetOrBuild(obj);
        if (per is null || per.VertexCount == 0)
            return;

        BindView(cl, viewProjection, viewIndex);
        _scratchVbs[0] = new VertexBufferBinding(per.Vb, 0);
        _scratchVbs[1] = new VertexBufferBinding(GetPreviewInstances(), obj is ImportedGeometry ? InstanceStride : 0);
        int active = -1;
        if (per.Ranges.Length == 0)
        {
            BindMaterial(cl, 0, ref active);
            cl.SetVertexBuffers(_scratchVbs);
            cl.Draw(per.VertexCount);
            return;
        }

        DrawRanges(cl, per.Ranges, false, ref active);
    }

    // ==================================================== Shared atlas state

    private void EnsureAtlasArray()
    {
        if (_atlasArray.IsValid)
            return;

        var first = EnsureLayer(0);
        var origin = first.TryAdd(new VectorInt2(WhitePixelBlockSize, WhitePixelBlockSize))
            ?? throw new InvalidOperationException("The white texel must fit in an empty atlas.");
        Span<byte> pixels = stackalloc byte[WhitePixelBlockSize * WhitePixelBlockSize * 4];
        pixels.Fill(byte.MaxValue);
        _device.UpdateTexture(_atlasArray, 0, origin.X, origin.Y, WhitePixelBlockSize, WhitePixelBlockSize,
            WhitePixelBlockSize * 4, pixels);
        _whitePixel = new AtlasEntry(0, new Vector2(origin.X + 1.5f, origin.Y + 1.5f), Vector2.Zero);
    }

    private RectPackerSimpleStack EnsureLayer(int index)
    {
        if (index >= _capacity)
        {
            int capacity = Math.Min(MaxLayers, Math.Max(1, _capacity * 2));
            var replacement = _device.CreateTexture(
                new TextureDesc(TextureKind.Texture2DArray, AtlasSize, AtlasSize, Format.B8G8R8A8_UNorm,
                    TextureBindFlags.ShaderResource, arrayLayers: capacity, debugName: "PreviewAtlasArray"), []);

            if (_atlasArray.IsValid)
            {
                try
                {
                    _device.CopyTextureLayers(_atlasArray, replacement);
                }
                catch
                {
                    _device.Destroy(replacement);
                    throw;
                }

                _device.Destroy(_atlasArray);
            }

            _atlasArray = replacement;
            _capacity = capacity;
        }

        return _packers[index] ??= new RectPackerSimpleStack(new VectorInt2(AtlasSize, AtlasSize));
    }

    private AtlasEntry EnsurePacked(Texture? tex, bool repeat = false)
    {
        if (tex is null || tex is TextureInvisible || tex.IsUnavailable)
            return _whitePixel;
        if (_texturePositions.TryGetValue((tex, repeat), out var existing))
            return existing;

        var source = tex.Image;

        if (source.Width <= 0 || source.Height <= 0)
            return _whitePixel;

        // A full-width image starts on the row below the reserved white block.
        int width = Math.Min(source.Width, _textureLimit);
        int height = Math.Min(source.Height, _textureLimit);

        if (width > FullTextureLimit - WhitePixelBlockSize)
            height = Math.Min(height, FullTextureLimit - WhitePixelBlockSize);
        var padded = new VectorInt2(width + Gutter * 2, height + Gutter * 2);

        // Try every layer in order, allocating the next on demand. A packer
        // that returned null for one size keeps returning null for it, but a
        // smaller rect from a different texture might still fit.
        for (int i = 0; i < MaxLayers; i++)
        {
            var pos = EnsureLayer(i).TryAdd(padded);
            if (pos is null)
                continue;

            int paddedX = pos.Value.X;
            int paddedY = pos.Value.Y;
            var inner = new Vector2(paddedX + Gutter, paddedY + Gutter);
            var scale = new Vector2((float)width / source.Width, (float)height / source.Height);
            var image = width == source.Width && height == source.Height ? source : ImageC.Resize(source, width, height);
            UploadRegion(i, paddedX, paddedY, padded, image, repeat);

            var entry = new AtlasEntry(i, inner, scale);
            _texturePositions[(tex, repeat)] = entry;
            return entry;
        }

        if (!AtlasExhausted)
        {
            AtlasExhausted = true;
            s_logger.Warn("Preview atlas full ({0} layers, {1}x{1} each). Unpacked textures use white until the cache resets.",
                MaxLayers, AtlasSize);
        }
        return _whitePixel;
    }

    private void UploadRegion(int layer, int x, int y, VectorInt2 padded, ImageC image, bool repeat)
    {
        int length = padded.X * padded.Y * 4;
        var buffer = ArrayPool<byte>.Shared.Rent(length);

        try
        {
            var bytes = buffer.AsSpan(0, length);
            var pixels = MemoryMarshal.Cast<byte, uint>(bytes);
            var source = MemoryMarshal.Cast<byte, uint>(image.ToByteArray().AsSpan());

            if (repeat)
            {
                ImportedAtlasGeometry.CopyRepeatingImage(source, image.Width, image.Height, pixels, padded.X, Gutter);
            }
            else
            {
                for (int row = 0; row < padded.Y; row++)
                {
                    int sourceY = Math.Clamp(row - Gutter, 0, image.Height - 1);
                    var input = source.Slice(sourceY * image.Width, image.Width);
                    var output = pixels.Slice(row * padded.X, padded.X);
                    output[..Gutter].Fill(input[0]);
                    input.CopyTo(output[Gutter..]);
                    output[^Gutter..].Fill(input[^1]);
                }
            }

            _device.UpdateTexture(_atlasArray, layer, x, y, padded.X, padded.Y, padded.X * 4, bytes);
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer);
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
    private uint PackVertexColor(Vector3 color)
        => ObjectVertexColor.Pack(UseVertexLuminance ? new Vector3(color.GetLuma()) : color);

    [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
    private static ushort PackUNorm16(float v) =>
        (ushort)Math.Clamp((int)(v * 65535.0f + 0.5f), 0, 65535);

    // ============================================================ Build path

    private PerObject? GetCached(IWadObject obj)
    {
        if (!_cache.TryGetValue(obj, out var existing))
            return null;

        if (obj is not ImportedGeometry imported || ReferenceEquals(imported.LoadedModel, existing.ImportedModel))
            return existing;

        _cache.Remove(obj);
        _device.Destroy(existing.Vb);
        return null;
    }

    private PerObject? GetOrBuild(IWadObject obj)
    {
        if (GetCached(obj) is { } existing)
            return existing;

        ReleasePreviousPreview();

        bool canReclaimSpace = SingleObjectPreview && HasPackedTextures;
        var per = BuildAndCache(obj);

        if (!SingleObjectPreview || !AtlasExhausted)
            return per;

        if (canReclaimSpace)
        {
            InvalidateAll();
            per = BuildAndCache(obj);
        }

        while (TryReduceTextureLimit())
            per = BuildAndCache(obj);

        return per;
    }

    private PerObject? BuildAndCache(IWadObject obj)
    {
        var per = Build(obj);

        if (per is not null)
            _cache[obj] = per;

        return per;
    }

    private PerObject? Build(IWadObject obj)
    {
        EnsureAtlasArray();

        var verts = _scratchVertices;
        verts.Clear();

        var bounds = new BoundingBox();
        bool boundsInit = false;

        void AccBounds(Vector3 p)
        {
            if (!boundsInit) { bounds = new BoundingBox(p, p); boundsInit = true; }
            else bounds = new BoundingBox(Vector3.Min(bounds.Minimum, p), Vector3.Max(bounds.Maximum, p));
        }

        var ranges = new List<DrawRange>(4);

        WadMoveablePose.Part[] parts = [];

        if (obj is WadMoveable moveable)
            parts = WadMoveablePose.BuildDefaultPose(moveable, moveable, showSkin: true);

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
            else
            {
                foreach (var part in parts)
                    AppendWadMesh(verts, part.Mesh, part.Transform, AccBounds, material);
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
            ImportedModel = (obj as ImportedGeometry)?.LoadedModel,
            Bounds      = boundsInit ? bounds : new BoundingBox(Vector3.Zero, Vector3.Zero),
        };
    }

    private void BuildImported(ImportedGeometry imp, List<ObjectVertex> verts, Action<Vector3> trackBounds, int material)
    {
        var model = imp.LoadedModel;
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

                var entry = EnsurePacked(source.Texture, repeat: true);
                ImportedAtlasGeometry.Emit(mesh, submesh, v =>
                {
                    Vector3 col = hasColors ? v.Color : Vector3.One;
                    var uv = (entry.Origin + v.UV * entry.Scale) / AtlasSize;
                    verts.Add(new ObjectVertex
                    {
                        Position = v.Position,
                        Color    = ObjectVertexColor.PackImported(col),
                        UvU      = PackUNorm16(uv.X),
                        UvV      = PackUNorm16(uv.Y),
                        Layer    = ImportedAtlasGeometry.PackLayer(entry.Layer),
                    });
                    trackBounds(v.Position);
                });
            }
        }
    }

    private void AppendWadMesh(List<ObjectVertex> verts, WadMesh mesh, Matrix4x4 transform, Action<Vector3> trackBounds,
        int material = -1, List<SkinWeight>? weights = null, List<int>? indices = null, int boneCount = 0)
    {
        if (mesh is null)
            return;
        var pos = mesh.VertexPositions;
        var col = mesh.VertexColors;
        bool hasColors = col is not null && col.Count == pos.Count;
        Span<Vector2> coords = stackalloc Vector2[4];

        foreach (ref readonly var poly in CollectionsMarshal.AsSpan(mesh.Polys))
        {
            if (!poly.HasValidIndices(pos.Count))
                continue;

            ref readonly var ta = ref poly.Texture;
            int group = (ta.DoubleSided ? 1 : 0) | (ta.BlendMode == BlendMode.Additive ? 2 : 0);

            if (material >= 0 && material != group)
                continue;

            var corners = poly.CopyTextureCoordinates(coords);

            MathC.InsetTextureCoordinates(corners, TextureInset);

            var entry = EnsurePacked(ta.Texture);
            uint layer = (uint)entry.Layer;

            foreach (ref var uv in corners)
                uv = (entry.Origin + uv * entry.Scale) * (1.0f / AtlasSize);

            if (poly.Shape == WadPolygonShape.Triangle)
            {
                Push(poly.Index0, layer, coords[0]);
                Push(poly.Index1, layer, coords[1]);
                Push(poly.Index2, layer, coords[2]);
            }
            else
            {
                Push(poly.Index0, layer, coords[0]);
                Push(poly.Index1, layer, coords[1]);
                Push(poly.Index3, layer, coords[3]);
                Push(poly.Index3, layer, coords[3]);
                Push(poly.Index1, layer, coords[1]);
                Push(poly.Index2, layer, coords[2]);
            }
        }

        void Push(int i, uint layer, Vector2 uv)
        {
            Vector3 c = hasColors && col is not null ? col[i] : Vector3.One;
            indices?.Add(i);
            weights?.Add(mesh.HasWeights ? SkinWeight.FromVertex(mesh.VertexWeights[i], boneCount) : SkinWeight.Root);
            Vector3 p = Vector3.Transform(pos[i], transform);
            verts.Add(new ObjectVertex
            {
                Position = p,
                Color    = weights is null ? PackVertexColor(c) : ObjectVertexColor.Pack(Vector3.One),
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

        foreach (var buffer in _spriteVertices)
            _device.Destroy(buffer);

        _spriteVertices.Clear();

        if (_pointSampler.IsValid)
            _device.Destroy(_pointSampler);

        if (_sampler.IsValid)            _device.Destroy(_sampler);
        if (_previewInstances.IsValid)
            _device.Destroy(_previewInstances);

        if (_dynamicInstanceVb.IsValid)
            _device.Destroy(_dynamicInstanceVb);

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
