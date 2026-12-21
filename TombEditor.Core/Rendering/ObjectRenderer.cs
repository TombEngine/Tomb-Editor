using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using TombLib;
using TombLib.LevelData;
using TombLib.Rendering;
using TombLib.Rendering.Graphics.Rhi;
using TombLib.Utils;
using TombLib.Wad;

namespace TombEditor.Rendering;

/// <summary>
/// Draws visible instances in batches by asset and material. Immutable geometry
/// is shared by all instances, while transforms and lighting change per frame.
/// </summary>
internal sealed class ObjectRenderer : IDisposable
{
    private readonly IRhiDevice _device;
    private readonly WadSceneGeometry _geometry;
    private readonly PipelineDesc _pipeline;
    private readonly PipelineHandle[] _materials = new PipelineHandle[6];
    private readonly List<ObjectVertex>[] _vertices = [[], [], [], []];
    private readonly List<ObjectVertex> _combined = [];
    private readonly List<(GpuMesh Mesh, int InstanceOffset, int InstanceCount, bool Opaque)> _groups = [];
    // The horizon is a background without editor overlays or depth writes.
    private PipelineHandle      _skyboxPipeline;
    private BufferHandle        _skyboxInstanceVb; // single InstanceData per frame
    private TextureAtlas? _atlas;
    private TextureAtlas Atlas => _atlas ?? throw new InvalidOperationException("Object rendering requires a level atlas.");

    // Per-asset GPU mesh (immutable VB, mesh in default-pose model space).
    private readonly Dictionary<WadStatic,        GpuMesh> _statics    = new();
    private readonly Dictionary<WadMoveable,      GpuMesh> _moveables  = new();
    private readonly Dictionary<ImportedGeometry, GpuMesh> _imported   = new();

    // Per-frame instance gathering. Cleared at the top of Render().
    private readonly Dictionary<WadStatic,        List<InstanceData>> _staticBatch    = new();
    private readonly Dictionary<WadMoveable,      List<InstanceData>> _moveableBatch  = new();
    private readonly Dictionary<ImportedGeometry, List<InstanceData>> _importedBatch  = new();

    private BufferHandle _instanceVb;
    private int          _instanceCapacity = 4096;
    private byte[] _instanceCpu = [];

    private readonly VertexBufferBinding[] _scratchVbs = new VertexBufferBinding[2];

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    private struct ObjectVertex
    {
        public Vector3 Position;
        public uint    Color;       // R8G8B8A8_UNorm
        public ushort  UvU;
        public ushort  UvV;
        public uint    Layer;       // Texture2DArray layer index
    }
    private const int ObjectVertexStride = 24;

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    private struct InstanceData
    {
        public Matrix4x4 Model;     // TRANSPOSED before write - see Object.hlsl docs
        public Vector4 Tint;
        public Vector4 NormalTint;
    }
    private const int InstanceStride = 96;

    private readonly record struct DrawRange(int First, int Count);

    private sealed class GpuMesh
    {
        public BufferHandle Vb;
        public int          VertexCount;
        public DrawRange[] Ranges = [];
    }

    public ObjectRenderer(IRhiDevice device, WadSceneGeometry geometry)
    {
        _device = device;
        _geometry = geometry;

        var (vs, ps) = ShaderLibrary.Load("LevelObject");
        _pipeline = new PipelineDesc
        {
            VertexShader   = vs,
            FragmentShader = ps,
            VertexAttributes = new[]
            {
                // Slot 0 - per-vertex.
                new VertexAttribute("POSITION", 0, Format.R32G32B32_Float, bufferSlot: 0, offset: 0),
                new VertexAttribute("COLOR",    0, Format.R8G8B8A8_UNorm,  bufferSlot: 0, offset: 12),
                new VertexAttribute("TEXCOORD", 0, Format.R16G16_UNorm,    bufferSlot: 0, offset: 16),
                // Slot 1 - per-instance: 4xfloat4 model matrix + 1xfloat4 tint.
                new VertexAttribute("TEXCOORD", 1, Format.R32G32B32A32_Float, bufferSlot: 1, offset: 0,  perInstance: true),
                new VertexAttribute("TEXCOORD", 2, Format.R32G32B32A32_Float, bufferSlot: 1, offset: 16, perInstance: true),
                new VertexAttribute("TEXCOORD", 3, Format.R32G32B32A32_Float, bufferSlot: 1, offset: 32, perInstance: true),
                new VertexAttribute("TEXCOORD", 4, Format.R32G32B32A32_Float, bufferSlot: 1, offset: 48, perInstance: true),
                new VertexAttribute("TEXCOORD", 5, Format.R32G32B32A32_Float, bufferSlot: 1, offset: 64, perInstance: true),
                new VertexAttribute("TEXCOORD", 6, Format.R32_UInt,        bufferSlot: 0, offset: 20),
                new VertexAttribute("TEXCOORD", 7, Format.R32G32B32A32_Float, bufferSlot: 1, offset: 80, perInstance: true),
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
            ColorAttachmentFormats = new[] { Format.B8G8R8A8_UNorm },
            DepthAttachmentFormat  = Format.D24_UNorm_S8_UInt,
            DebugName = "ObjectPipeline"
        };

        AllocInstanceBuffer(_instanceCapacity);
        var (skyVertex, skyFragment) = ShaderLibrary.Load("Skybox");
        _skyboxPipeline = device.CreatePipeline(new PipelineDesc
        {
            VertexShader = skyVertex,
            FragmentShader = skyFragment,
            VertexAttributes = _pipeline.VertexAttributes,
            VertexBufferLayouts = _pipeline.VertexBufferLayouts,
            Topology = PrimitiveTopology.TriangleList,
            Rasterizer = new RasterizerState(CullMode.None),
            DepthStencil = DepthStencilState.Disabled,
            BlendStates = [BlendState.Opaque],
            ColorAttachmentFormats = _pipeline.ColorAttachmentFormats,
            DepthAttachmentFormat = _pipeline.DepthAttachmentFormat,
            DebugName = "ObjectSkyboxPipeline"
        });
        _skyboxInstanceVb = device.CreateBuffer(
            new BufferDesc(
                sizeBytes: InstanceStride,
                usage:     BufferUsage.DynamicVertex,
                bindFlags: BufferBindFlags.Vertex,
                debugName: "SkyboxInstance"),
            ReadOnlySpan<byte>.Empty);
    }

    /// <summary>
    /// Draw the level's horizon (skybox) moveable at the camera position.
    /// Must be called inside an active pass, *before* room geometry - the
    /// skybox writes color with depth disabled so subsequent geometry
    /// naturally paints over it.
    /// </summary>
    public void RenderSkybox(ICommandList cl, Level level, TextureAtlas atlas, Vector3 camPos)
    {
        if (level == null || atlas == null) return;
        _atlas = atlas;

        var horizonId = WadMoveableId.GetHorizon(level.Settings.GameVersion);
        if (!horizonId.HasValue) return;
        var horizon = level.Settings.WadTryGetMoveable(horizonId.Value);
        if (horizon == null) return;

        var mesh = GetOrBuildMoveable(horizon, level.Settings);
        if (mesh.VertexCount == 0) return;

        // Scale x Translate(camPos). Matches the legacy DrawSkybox transform.
        var model = Matrix4x4.CreateScale(128f) * Matrix4x4.CreateTranslation(camPos);
        var inst = new InstanceData
        {
            Model = Matrix4x4.Transpose(model),
            // alpha=1   full-replace path: o.Color = white, so the horizon
            // shows its pure texture with no vertex-colour modulation - matches
            // the legacy DrawSkybox (ColoredVertices = false).
            Tint = Vector4.One,
            NormalTint = Vector4.One,
        };
        unsafe
        {
            var span = new ReadOnlySpan<byte>(&inst, InstanceStride);
            cl.UpdateBuffer(_skyboxInstanceVb, 0, span);
        }

        cl.SetPipeline(_skyboxPipeline);
        _scratchVbs[0] = new VertexBufferBinding(mesh.Vb, 0);
        _scratchVbs[1] = new VertexBufferBinding(_skyboxInstanceVb, 0);
        cl.SetVertexBuffers(_scratchVbs);
        cl.Draw(mesh.VertexCount, instanceCount: 1);
    }

    private void AllocInstanceBuffer(int capacity)
    {
        if (_instanceVb.IsValid) _device.Destroy(_instanceVb);
        _instanceCapacity = capacity;
        _instanceCpu = new byte[capacity * InstanceStride];
        _instanceVb = _device.CreateBuffer(
            new BufferDesc(
                sizeBytes: capacity * InstanceStride,
                usage:     BufferUsage.DynamicVertex,
                bindFlags: BufferBindFlags.Vertex,
                debugName: "ObjectInstances"),
            ReadOnlySpan<byte>.Empty);
    }

    public void InvalidateAll()
    {
        foreach (var m in _statics.Values)   _device.Destroy(m.Vb);
        foreach (var m in _moveables.Values) _device.Destroy(m.Vb);
        foreach (var m in _imported.Values)  _device.Destroy(m.Vb);
        _geometry.Clear();
        _staticBatch.Clear();
        _moveableBatch.Clear();
        _importedBatch.Clear();
        _statics.Clear();
        _moveables.Clear();
        _imported.Clear();
    }

    private static Vector4 ObjectTint(Vector3 color, TRVersion.Game version, bool vertexColors, bool imported = false)
    {
        color = version switch
        {
            TRVersion.Game.TR1 or TRVersion.Game.TR2 => new Vector3(color.GetLuma()),
            TRVersion.Game.TombEngine => color,
            _ => new Vector3(MathF.Floor(color.X * 32.0f), MathF.Floor(color.Y * 32.0f), MathF.Floor(color.Z * 32.0f)) / 32.0f
        };

        // The tint alpha selects replacement, RGB multiplication or classic WAD luminance.
        if (!vertexColors)
            return new Vector4(color, 1.0f);

        return new Vector4(color, imported || version == TRVersion.Game.TombEngine ? 0.0f : -1.0f);
    }

    private static Vector4 StaticTint(in RenderScene scene, StaticInstance instance, WadMesh mesh)
    {
        if (!scene.LightingMode)
            return Vector4.One;

        var settings = scene.Level.Settings;
        var entry = settings.GetStaticMergeEntry(instance.WadObjectId);
        bool hasVertexColors = mesh.LightingType == WadMeshLightingType.VertexColors;
        bool vertexColors = entry is { Merge: true } ? !entry.ClearShades : scene.Level.IsTombEngine || hasVertexColors;
        var color = instance.Color;

        if (scene.ShowRealTintForObjects && !(entry is null && hasVertexColors) && entry is not { Merge: true, TintAsAmbient: true })
        {
            var ambient = instance.Room.Properties.AmbientLight;
            color = scene.Level.IsTombEngine ? ambient * instance.Color : ambient;
        }

        return ObjectTint(color, settings.GameVersion.Native(), vertexColors);
    }

    private static Vector4 ImportedTint(in RenderScene scene, ImportedGeometryInstance instance)
    {
        if (scene.DisablePickingForImportedGeometry)
            return new Vector4(0.4f, 0.4f, 1.0f, 1.0f);

        if (!scene.LightingMode || !scene.ShowRealTintForObjects)
            return Vector4.One;

        var color = instance.Color;

        if (instance.LightingModel is ImportedGeometryLightingModel.NoLighting or ImportedGeometryLightingModel.CalculateFromLightsInRoom)
            color *= instance.Room.Properties.AmbientLight;

        return ObjectTint(color, scene.Level.Settings.GameVersion.Native(),
            instance.LightingModel == ImportedGeometryLightingModel.VertexColors, imported: true);
    }

    private static InstanceData MoveableData(in RenderScene scene, MoveableInstance instance, Vector4? selection)
    {
        var tint = selection ?? Vector4.One;
        var normalTint = tint;

        if (selection is null && scene.LightingMode && scene.ShowRealTintForObjects)
        {
            var version = scene.Level.Settings.GameVersion.Native();
            var ambient = instance.Room.Properties.AmbientLight;
            tint = ObjectTint(instance.Color, version, true);
            normalTint = version <= TRVersion.Game.TR2 && instance.CanBeColored()
                ? tint
                : ObjectTint(scene.Level.IsTombEngine ? ambient * instance.Color : ambient, version, scene.Level.IsTombEngine);
        }

        return new InstanceData
        {
            Model = Matrix4x4.Transpose(instance.ObjectMatrix),
            Tint = tint,
            NormalTint = normalTint
        };
    }

    public void Render(ICommandList cl, IList<Room> visibleRooms, in RenderScene scene, TextureAtlas atlas)
    {
        _atlas = atlas;
        var level = scene.Level;
        var highlighted = scene.HideObjectSelection ? null : scene.Highlighted;
        var selTint = scene.SelectionTint with { W = 1.0f };
        var opaque = scene.HideTransparentFaces ? scene.Highlighted?.SingleSelection : null;

        if (scene.DisablePickingForImportedGeometry && opaque is ImportedGeometryInstance)
            opaque = null;

        List<InstanceData>? selectedBatch = null;
        int selectedIndex = -1;

        int SelectedIndex(List<InstanceData> batch) => batch == selectedBatch ? selectedIndex : -1;

        void AddInstance(List<InstanceData> batch, ObjectInstance instance, InstanceData data)
        {
            if (instance == opaque)
            {
                selectedBatch = batch;
                selectedIndex = batch.Count;
            }

            batch.Add(data);
        }

        foreach (var v in _staticBatch.Values)   v.Clear();
        foreach (var v in _moveableBatch.Values) v.Clear();
        foreach (var v in _importedBatch.Values) v.Clear();

        foreach (var room in visibleRooms)
        {
            if (room?.Objects == null) continue;
            foreach (var obj in room.Objects)
            {
                bool isSelected = highlighted != null && highlighted.Contains(obj);
                switch (obj)
                {
                    case StaticInstance si when scene.ShowStatics:
                        {
                            var s = level.Settings.WadTryGetStatic(si.WadObjectId);
                            if (s?.Mesh == null) continue;
                            if (!_staticBatch.TryGetValue(s, out var list))
                                _staticBatch[s] = list = new List<InstanceData>();
                            AddInstance(list, obj, new InstanceData
                            {
                                Model = Matrix4x4.Transpose(si.ObjectMatrix),
                                Tint = isSelected ? selTint : StaticTint(scene, si, s.Mesh),
                            });
                            break;
                        }
                    case MoveableInstance mi when scene.ShowMoveables:
                        {
                            var mv = level.Settings.WadTryGetMoveable(mi.WadObjectId);
                            if (mv == null) continue;
                            if (!_moveableBatch.TryGetValue(mv, out var list))
                                _moveableBatch[mv] = list = new List<InstanceData>();
                            AddInstance(list, obj, MoveableData(scene, mi, isSelected ? selTint : null));
                            break;
                        }
                    case ImportedGeometryInstance ig when scene.ShowImportedGeometry:
                        {
                            if (ig.Hidden || ig.Model?.DirectXModel is null)
                                continue;
                            if (!_importedBatch.TryGetValue(ig.Model, out var list))
                                _importedBatch[ig.Model] = list = new List<InstanceData>();
                            var m = ig.ObjectMatrix;
                            AddInstance(list, obj, new InstanceData
                            {
                                Model = Matrix4x4.Transpose(m),
                                Tint = isSelected ? selTint : ImportedTint(scene, ig),
                            });
                            break;
                        }
                }
            }
        }

        // ----- 2. Pack everything into the dynamic instance VB.
        int totalInstances = 0;
        foreach (var v in _staticBatch.Values)   totalInstances += v.Count;
        foreach (var v in _moveableBatch.Values) totalInstances += v.Count;
        foreach (var v in _importedBatch.Values) totalInstances += v.Count;
        if (totalInstances == 0) return;

        if (totalInstances > _instanceCapacity)
            AllocInstanceBuffer(Math.Max(totalInstances, _instanceCapacity * 2));

        _groups.Clear();
        int offset = 0;

        foreach (var (asset, instances) in _staticBatch)
        {
            if (instances.Count > 0)
                AddGroup(GetOrBuildStatic(asset), instances, SelectedIndex(instances), ref offset);
        }

        foreach (var (asset, instances) in _moveableBatch)
        {
            if (instances.Count > 0)
                AddGroup(GetOrBuildMoveable(asset, level.Settings), instances, SelectedIndex(instances), ref offset);
        }

        int firstImported = _groups.Count;

        foreach (var (asset, instances) in _importedBatch)
        {
            if (instances.Count > 0)
                AddGroup(GetOrBuildImported(asset), instances, SelectedIndex(instances), ref offset);
        }

        if (offset == 0)
            return;

        cl.UpdateBuffer(_instanceVb, 0, _instanceCpu.AsSpan(0, offset));

        int regularCount = scene.DisablePickingForImportedGeometry ? firstImported : _groups.Count;
        DrawGroups(cl, 0, regularCount, scene.HideTransparentFaces, forceAdditive: false);

        // Locked imports blend over all WAD materials, including when transparent faces are shown as opaque.
        if (regularCount < _groups.Count)
            DrawGroups(cl, regularCount, _groups.Count, transparency: true, forceAdditive: true);
    }

    private void DrawGroups(ICommandList cl, int start, int end, bool transparency, bool forceAdditive)
    {
        for (int material = 0; material < _vertices.Length; material++)
        {
            bool? boundTransparency = null;

            for (int i = start; i < end; i++)
            {
                var group = _groups[i];
                var range = group.Mesh.Ranges[material];

                if (range.Count == 0)
                    continue;

                bool blend = forceAdditive || (transparency && !group.Opaque);

                if (boundTransparency != blend)
                {
                    cl.SetPipeline(MaterialPipeline(material, blend, forceAdditive));
                    boundTransparency = blend;
                }

                _scratchVbs[0] = new VertexBufferBinding(group.Mesh.Vb, 0);
                _scratchVbs[1] = new VertexBufferBinding(_instanceVb, group.InstanceOffset);
                cl.SetVertexBuffers(_scratchVbs);
                cl.Draw(range.Count, group.InstanceCount, range.First);
            }
        }
    }

    private void AddGroup(GpuMesh mesh, List<InstanceData> instances, int selected, ref int offset)
    {
        if (mesh.VertexCount == 0)
            return;

        var bytes = MemoryMarshal.AsBytes(CollectionsMarshal.AsSpan(instances));
        bytes.CopyTo(_instanceCpu.AsSpan(offset));

        // Preserve instance order and the single upload when only one instance overrides material blending.
        if (selected < 0)
        {
            _groups.Add((mesh, offset, instances.Count, false));
        }
        else
        {
            if (selected > 0)
                _groups.Add((mesh, offset, selected, false));

            int selectedOffset = offset + selected * InstanceStride;
            _groups.Add((mesh, selectedOffset, 1, true));

            int remaining = instances.Count - selected - 1;

            if (remaining > 0)
                _groups.Add((mesh, selectedOffset + InstanceStride, remaining, false));
        }

        offset += bytes.Length;
    }

    private PipelineHandle MaterialPipeline(int material, bool transparency, bool forceAdditive)
    {
        bool doubleSided = (material & 1) != 0;
        bool additive = forceAdditive || (material & 2) != 0;
        int index = transparency ? MaterialIndex(doubleSided, additive) + 2 : material & 1;

        if (!_materials[index].IsValid)
        {
            _pipeline.Rasterizer = new RasterizerState(doubleSided ? CullMode.None : CullMode.Back);
            _pipeline.BlendStates[0] = !transparency ? BlendState.Opaque : additive ? BlendState.Additive : BlendState.AlphaBlend;
            _materials[index] = _device.CreatePipeline(_pipeline);
        }

        return _materials[index];
    }
    // ----------------------------------------------------------- Mesh cache

    private GpuMesh GetOrBuildStatic(WadStatic s)
    {
        if (_statics.TryGetValue(s, out var m)) return m;
        m = BuildStaticMesh(s);
        _statics[s] = m;
        return m;
    }
    private GpuMesh GetOrBuildMoveable(WadMoveable mv, LevelSettings settings)
    {
        if (_moveables.TryGetValue(mv, out var m)) return m;
        m = BuildMoveableMesh(mv, settings);
        _moveables[mv] = m;
        return m;
    }
    private GpuMesh GetOrBuildImported(ImportedGeometry imp)
    {
        if (_imported.TryGetValue(imp, out var m)) return m;
        m = BuildImportedMesh(imp);
        _imported[imp] = m;
        return m;
    }

    // ------------------------------------------------------------ Mesh build

    private GpuMesh BuildStaticMesh(WadStatic stat)
    {
        BeginMesh();
        AppendWadMesh(stat.Mesh, Matrix4x4.Identity);
        return UploadMesh("Static:" + stat.Id);
    }

    private GpuMesh BuildMoveableMesh(WadMoveable mv, LevelSettings settings)
    {
        BeginMesh();
        foreach (var part in _geometry.GetPose(mv, settings))
            AppendWadMesh(part.Mesh, part.Transform, part.Mesh.LightingType == WadMeshLightingType.Normals);

        return UploadMesh("Moveable:" + mv.Id);
    }

    private GpuMesh BuildImportedMesh(ImportedGeometry imp)
    {
        BeginMesh();
        if (imp.DirectXModel?.Meshes != null)
        {
            foreach (var mesh in imp.DirectXModel.Meshes)
            {
                if (mesh.Vertices == null || mesh.Indices == null) continue;
                bool hasColors = mesh.HasVertexColors;
                foreach (var submesh in mesh.Submeshes.Values)
                {
                    var material = submesh.Material;
                    var list = _vertices[MaterialIndex(material?.DoubleSided == true, material?.AdditiveBlending == true)];
                    var igTex = material?.Texture;
                    var igMapper = Atlas.MapImported(igTex);
                    uint igLayer = (uint)igMapper.Layer;
                    ImportedAtlasGeometry.Emit(mesh, submesh, vertex =>
                        PushImported(list, vertex, igMapper.Map(vertex.UV), igLayer, hasColors));
                }
            }
        }
        return UploadMesh("Imported:" + (imp.ToString() ?? "?"));
    }

    private static void PushImported(List<ObjectVertex> list, ImportedGeometryVertex v,
                                     Vector2 atlasUv, uint layer, bool hasColors)
    {
        Vector3 col = hasColors ? v.Color : Vector3.One;
        list.Add(new ObjectVertex
        {
            Position = v.Position,
            Color    = PackColorRgba8(col),
            UvU      = PackUNorm16(atlasUv.X),
            UvV      = PackUNorm16(atlasUv.Y),
            Layer    = layer,
        });
    }

    private void AppendWadMesh(WadMesh mesh, Matrix4x4 transform, bool normalLit = false)
    {
        if (mesh == null) return;
        var pos = mesh.VertexPositions;
        var col = mesh.VertexColors;
        bool hasColors = col != null && col.Count == pos.Count;
        List<ObjectVertex> verts;

        foreach (var poly in mesh.Polys)
        {
            var ta = poly.Texture;
            verts = _vertices[MaterialIndex(ta.DoubleSided, ta.BlendMode == BlendMode.Additive)];
            uint bm = (uint)ta.BlendMode | (normalLit ? 128u : 0u);
            bool isTriangle = poly.Shape == WadPolygonShape.Triangle;

            // Resolve the packed atlas region from the polygon's texcoords.
            var mapper = isTriangle
                ? Atlas.MapFace(ta.Texture, ta.TexCoord0, ta.TexCoord1, ta.TexCoord2)
                : Atlas.MapFace(ta.Texture, ta.TexCoord0, ta.TexCoord1, ta.TexCoord2, ta.TexCoord3);
            Vector2 uv0 = mapper.Map(ta.TexCoord0);
            Vector2 uv1 = mapper.Map(ta.TexCoord1);
            Vector2 uv2 = mapper.Map(ta.TexCoord2);
            uint    layer = (uint)mapper.Layer;

            if (isTriangle)
            {
                Push(poly.Index0, uv0, bm, layer); Push(poly.Index1, uv1, bm, layer); Push(poly.Index2, uv2, bm, layer);
            }
            else
            {
                Vector2 uv3 = mapper.Map(ta.TexCoord3);
                Push(poly.Index0, uv0, bm, layer);
                Push(poly.Index1, uv1, bm, layer);
                Push(poly.Index3, uv3, bm, layer);
                Push(poly.Index3, uv3, bm, layer);
                Push(poly.Index1, uv1, bm, layer);
                Push(poly.Index2, uv2, bm, layer);
            }
        }

        void Push(int i, Vector2 uv, uint blendMode, uint layer)
        {
            if (i < 0 || i >= pos.Count) return;
            Vector3 c = hasColors && col is not null ? col[i] : Vector3.One;
            verts.Add(new ObjectVertex
            {
                Position = Vector3.Transform(pos[i], transform),
                Color    = PackColor(c, blendMode),
                UvU      = PackUNorm16(uv.X),
                UvV      = PackUNorm16(uv.Y),
                Layer    = layer,
            });
        }
    }

    private static int MaterialIndex(bool doubleSided, bool additive) => (doubleSided ? 1 : 0) | (additive ? 2 : 0);

    private void BeginMesh()
    {
        foreach (var vertices in _vertices)
            vertices.Clear();
    }

    private GpuMesh UploadMesh(string debugName)
    {
        _combined.Clear();
        var ranges = new DrawRange[_vertices.Length];

        for (int i = 0; i < _vertices.Length; i++)
        {
            var vertices = _vertices[i];
            ranges[i] = new DrawRange(_combined.Count, vertices.Count);
            _combined.AddRange(vertices);
        }

        if (_combined.Count == 0)
            return new GpuMesh();

        var span = MemoryMarshal.AsBytes(CollectionsMarshal.AsSpan(_combined));
        var vb = _device.CreateBuffer(
            new BufferDesc(
                sizeBytes: span.Length,
                usage:     BufferUsage.Immutable,
                bindFlags: BufferBindFlags.Vertex,
                debugName: debugName),
            span);
        return new GpuMesh { Vb = vb, VertexCount = _combined.Count, Ranges = ranges };
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
    private static uint PackColorRgba8(Vector3 c) => PackColor(c, 0u);

    // Packs an RGB tint plus an 8-bit alpha payload - for WAD meshes the alpha
    // byte carries the face BlendMode so the shader can alpha-test cutouts.
    [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
    private static uint PackColor(Vector3 c, uint alphaByte)
    {
        uint r = (uint)Math.Clamp((int)(c.X * 255f + 0.5f), 0, 255);
        uint g = (uint)Math.Clamp((int)(c.Y * 255f + 0.5f), 0, 255);
        uint b = (uint)Math.Clamp((int)(c.Z * 255f + 0.5f), 0, 255);
        return r | (g << 8) | (b << 16) | ((alphaByte & 0xFFu) << 24);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
    private static ushort PackUNorm16(float v) =>
        (ushort)Math.Clamp((int)(v * 65535f + 0.5f), 0, 65535);

    public void Dispose()
    {
        InvalidateAll();
        if (_instanceVb.IsValid)       _device.Destroy(_instanceVb);
        if (_skyboxInstanceVb.IsValid) _device.Destroy(_skyboxInstanceVb);

        foreach (var pipeline in _materials)
        {
            if (pipeline.IsValid)
                _device.Destroy(pipeline);
        }

        if (_skyboxPipeline.IsValid)   _device.Destroy(_skyboxPipeline);
    }
}
