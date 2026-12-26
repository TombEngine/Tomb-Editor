using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using TombEditor.Navigation;
using TombLib;
using TombLib.Graphics;
using TombLib.LevelData;
using TombLib.LevelData.Engines;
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
    private readonly List<(GpuMesh Mesh, int InstanceOffset, int InstanceCount)> _groups = [];
    private (GpuMesh Mesh, int InstanceOffset)? _opaqueSelection;
    // The horizon is a background without editor overlays or depth writes.
    private PipelineHandle      _skyboxPipeline;
    private BufferHandle        _skyboxInstanceVb; // single InstanceData per frame
    private TextureAtlas? _atlas;
    private TextureAtlas Atlas => _atlas ?? throw new InvalidOperationException("Object rendering requires a level atlas.");

    // Per-asset GPU mesh (immutable VB, mesh in default-pose model space).
    private readonly Dictionary<WadStatic,        GpuMesh> _statics    = new();
    private readonly Dictionary<WadMoveable,      GpuMesh> _moveables  = new();
    private readonly Dictionary<ImportedGeometry, GpuMesh> _imported   = new();

    private readonly Frustum _frustum = new();

    private BufferHandle _instanceVb;
    private int          _instanceCapacity = 4096;
    private byte[]? _instanceCpu;

    private readonly VertexBufferBinding[] _scratchVbs = new VertexBufferBinding[2];

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    private struct ObjectVertex
    {
        public Vector3 Position;
        public uint    Color;       // ObjectVertexColor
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
        public readonly List<InstanceData> Instances = [];
        public BoundingSphere Bounds;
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
                new VertexAttribute("COLOR",    0, Format.R32_UInt,  bufferSlot: 0, offset: 12),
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

        if (level.Settings.Engine.Wads.HorizonSlot is not { } horizonSlot) return;
        var horizon = level.Settings.WadTryGetMoveable(new WadMoveableId(horizonSlot));
        if (horizon == null) return;

        var mesh = GetMoveable(horizon, level.Settings);
        EnsureMoveableUploaded(mesh, horizon, level.Settings);

        if (mesh.VertexCount == 0) return;

        // The horizon stands around the camera and is drawn without depth, so its scale does not show. It only has to
        // keep every face between the near plane and the far plane.
        float reach = mesh.Bounds.Center.Length() + mesh.Bounds.Radius;
        float scale = MathF.Min(128.0f, LookCamera.MaxDistance * 0.9f / reach);
        var model = Matrix4x4.CreateScale(scale) * Matrix4x4.CreateTranslation(camPos);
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
        if (_instanceVb.IsValid)
            _device.Destroy(_instanceVb);

        _instanceCapacity = capacity;

        if (!_device.Capabilities.SupportsMappedVertexWrites)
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
        _statics.Clear();
        _moveables.Clear();
        _imported.Clear();
    }

    private static Vector4 ObjectTint(Vector3 color, EngineSpec engine, bool vertexColors, bool imported = false)
    {
        color = engine.Lights.ObjectColorDepth switch
        {
            LightColorDepth.Gray => new Vector3(color.GetLuma()),
            LightColorDepth.Full => color,
            _ => new Vector3(MathF.Floor(color.X * 32.0f), MathF.Floor(color.Y * 32.0f), MathF.Floor(color.Z * 32.0f)) / 32.0f
        };

        // The tint alpha selects replacement, RGB multiplication or classic WAD luminance.
        if (!vertexColors)
            return new Vector4(color, 1.0f);

        return new Vector4(color, imported || engine.Wads.HasVertexColors ? 0.0f : -1.0f);
    }

    private static Vector4 StaticTint(in RenderScene scene, StaticInstance instance, WadMesh mesh)
    {
        if (!scene.LightingMode)
            return Vector4.One;

        var settings = scene.Level.Settings;
        var entry = settings.GetStaticMergeEntry(instance.WadObjectId);
        bool hasVertexColors = mesh.LightingType == WadMeshLightingType.VertexColors;
        bool vertexColors = entry is { Merge: true } ? !entry.ClearShades : !settings.Engine.Wads.HasMeshLightingTypes || hasVertexColors;
        var color = instance.Color;

        if (scene.ShowRealTintForObjects && !(entry is null && hasVertexColors) && entry is not { Merge: true, TintAsAmbient: true })
        {
            var ambient = instance.Room.Properties.AmbientLight;
            color = settings.Engine.Objects.MixesTintWithRoomLight ? ambient * instance.Color : ambient;
        }

        return ObjectTint(color, settings.Engine, vertexColors);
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

        return ObjectTint(color, scene.Level.Settings.Engine,
            instance.LightingModel == ImportedGeometryLightingModel.VertexColors, imported: true);
    }

    private static InstanceData MoveableData(in RenderScene scene, MoveableInstance instance, in Matrix4x4 model, Vector4? selection)
    {
        var tint = selection ?? Vector4.One;
        var normalTint = tint;

        if (selection is null && scene.LightingMode && scene.ShowRealTintForObjects)
        {
            var engine = scene.Level.Settings.Engine;
            var ambient = instance.Room.Properties.AmbientLight;
            tint = ObjectTint(instance.Color, engine, true);
            normalTint = engine.Objects.TintReplacesRoomLight && instance.CanBeColored()
                ? tint
                : ObjectTint(engine.Objects.MixesTintWithRoomLight ? ambient * instance.Color : ambient, engine, engine.Wads.HasVertexColors);
        }

        return new InstanceData
        {
            Model = Matrix4x4.Transpose(model),
            Tint = tint,
            NormalTint = normalTint
        };
    }

    public void Render(ICommandList cl, ReadOnlySpan<Room> visibleRooms, in RenderScene scene, TextureAtlas atlas)
    {
        _atlas = atlas;
        var level = scene.Level;
        var highlighted = scene.HideObjectSelection ? null : scene.Highlighted;
        var selTint = scene.SelectionTint with { W = 1.0f };
        var opaque = scene.HideTransparentFaces ? scene.Highlighted?.SingleSelection : null;
        bool allowAlphaTest = level.Settings.Engine.Objects.HasAlphaTestOfImportedGeometry && scene.HideTransparentFaces && !scene.DisablePickingForImportedGeometry;

        if (scene.DisablePickingForImportedGeometry && opaque is ImportedGeometryInstance)
            opaque = null;

        _frustum.Update(scene.ViewProjection);
        int totalInstances = 0;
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
            totalInstances++;
        }

        foreach (var mesh in _statics.Values)
            mesh.Instances.Clear();

        foreach (var mesh in _moveables.Values)
            mesh.Instances.Clear();

        foreach (var mesh in _imported.Values)
            mesh.Instances.Clear();
        foreach (var room in visibleRooms)
        {
            if (room?.Objects == null) continue;
            foreach (var obj in room.Objects)
            {
                switch (obj)
                {
                    case StaticInstance si when scene.ShowStatics:
                        {
                            var s = level.Settings.WadTryGetStatic(si.WadObjectId);
                            if (s?.Mesh == null) continue;

                            var mesh = GetStatic(s);
                            var model = si.ObjectMatrix;

                            if (!IsVisible(mesh.Bounds, model, si.Scale))
                                continue;

                            if (mesh.Ranges.Length == 0)
                            {
                                BeginMesh();
                                AppendWadMesh(s.Mesh, Matrix4x4.Identity);
                                UploadMesh(mesh, "Static:" + s.Id);
                            }

                            bool isSelected = highlighted is not null && highlighted.Contains(obj);
                            AddInstance(mesh.Instances, obj, new InstanceData
                            {
                                Model = Matrix4x4.Transpose(model),
                                Tint = isSelected ? selTint : StaticTint(scene, si, s.Mesh),
                            });
                            break;
                        }
                    case MoveableInstance mi when scene.ShowMoveables:
                        {
                            var mv = level.Settings.WadTryGetMoveable(mi.WadObjectId);
                            if (mv == null) continue;

                            var mesh = GetMoveable(mv, level.Settings);
                            var model = mi.ObjectMatrix;

                            if (!IsVisible(mesh.Bounds, model))
                                continue;

                            EnsureMoveableUploaded(mesh, mv, level.Settings);

                            bool isSelected = highlighted is not null && highlighted.Contains(obj);
                            AddInstance(mesh.Instances, obj, MoveableData(scene, mi, model, isSelected ? selTint : null));
                            break;
                        }
                    case ImportedGeometryInstance ig when scene.ShowImportedGeometry:
                        {
                            if (ig.Hidden || ig.Model?.LoadedModel is not { } imported)
                                continue;

                            var model = ig.ObjectMatrix;

                            if (!IsVisible(imported.RenderBounds, model, ig.Scale))
                                continue;

                            var mesh = GetOrBuildImported(ig.Model);

                            bool isSelected = highlighted is not null && highlighted.Contains(obj);
                            AddInstance(mesh.Instances, obj, new InstanceData
                            {
                                Model = Matrix4x4.Transpose(model),
                                Tint = isSelected ? selTint : ImportedTint(scene, ig),
                                // Imports have no normal-lit bones, so this channel can select the material per instance.
                                NormalTint = allowAlphaTest && ig != opaque && ig.UseAlphaTestInsteadOfAlphaBlend ? Vector4.UnitX : Vector4.Zero
                            });
                            break;
                        }
                }
            }
        }

        if (scene.ScaleFigure is var (figure, figureTransform) && GetMoveable(figure, level.Settings) is { } figureMesh && IsVisible(figureMesh.Bounds, figureTransform))
        {
            EnsureMoveableUploaded(figureMesh, figure, level.Settings);
            figureMesh.Instances.Add(new InstanceData { Model = Matrix4x4.Transpose(figureTransform), Tint = Vector4.One, NormalTint = Vector4.One });
            totalInstances++;
        }

        if (totalInstances == 0)
            return;
        if (totalInstances > _instanceCapacity)
            AllocInstanceBuffer(Math.Max(totalInstances, _instanceCapacity * 2));

        _groups.Clear();
        _opaqueSelection = null;
        int offset = 0;

        foreach (var mesh in _statics.Values)
            Pack(mesh);

        foreach (var mesh in _moveables.Values)
            Pack(mesh);

        int firstImported = _groups.Count;

        foreach (var mesh in _imported.Values)
            Pack(mesh);

        void Pack(GpuMesh mesh)
        {
            if (mesh.Instances.Count > 0)
                AddGroup(cl, mesh, mesh.Instances, SelectedIndex(mesh.Instances), ref offset);
        }

        if (offset == 0)
            return;

        if (_instanceCpu is not null)
            cl.UpdateBuffer(_instanceVb, 0, _instanceCpu.AsSpan(0, offset));

        // Selection overrides all materials, so it must establish depth before additive faces.
        if (_opaqueSelection is { } selection)
        {
            for (int material = 0; material < _vertices.Length; material++)
            {
                if (selection.Mesh.Ranges[material].Count == 0)
                    continue;

                cl.SetPipeline(MaterialPipeline(material, false, false));
                DrawInstances(cl, selection.Mesh, material, selection.InstanceOffset, 1);
            }
        }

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
            bool bound = false;

            for (int i = start; i < end; i++)
            {
                var group = _groups[i];

                if (group.Mesh.Ranges[material].Count == 0)
                    continue;

                if (!bound)
                {
                    cl.SetPipeline(MaterialPipeline(material, transparency, forceAdditive));
                    bound = true;
                }

                DrawInstances(cl, group.Mesh, material, group.InstanceOffset, group.InstanceCount);
            }
        }
    }

    private void DrawInstances(ICommandList cl, GpuMesh mesh, int material, int instanceOffset, int instanceCount)
    {
        var range = mesh.Ranges[material];
        _scratchVbs[0] = new VertexBufferBinding(mesh.Vb, 0);
        _scratchVbs[1] = new VertexBufferBinding(_instanceVb, instanceOffset);
        cl.SetVertexBuffers(_scratchVbs);
        cl.Draw(range.Count, instanceCount, range.First);
    }

    private void AddGroup(ICommandList cl, GpuMesh mesh, List<InstanceData> instances, int selected, ref int offset)
    {
        if (mesh.VertexCount == 0)
            return;

        var bytes = MemoryMarshal.AsBytes(CollectionsMarshal.AsSpan(instances));

        if (_instanceCpu is null)
            cl.UpdateBuffer(_instanceVb, offset, bytes);
        else
            bytes.CopyTo(_instanceCpu.AsSpan(offset));

        // Split the draw around the selection without repacking the instance buffer.
        if (selected < 0)
        {
            _groups.Add((mesh, offset, instances.Count));
        }
        else
        {
            if (selected > 0)
                _groups.Add((mesh, offset, selected));

            int selectedOffset = offset + selected * InstanceStride;
            _opaqueSelection = (mesh, selectedOffset);

            int remaining = instances.Count - selected - 1;

            if (remaining > 0)
                _groups.Add((mesh, selectedOffset + InstanceStride, remaining));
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
            _pipeline.DepthStencil = transparency && additive ? DepthStencilState.DepthReadOnly : DepthStencilState.Default;
            _pipeline.BlendStates[0] = !transparency ? BlendState.Opaque : additive ? BlendState.Additive : BlendState.AlphaBlend;
            _materials[index] = _device.CreatePipeline(_pipeline);
        }

        return _materials[index];
    }
    // ----------------------------------------------------------- Mesh cache

    private static BoundingSphere EnclosingSphere(BoundingBox bounds)
    {
        if (bounds.Minimum.X > bounds.Maximum.X)
            return default;

        return new BoundingSphere(bounds.Center, bounds.Size.Length() * 0.5f);
    }

    private GpuMesh GetStatic(WadStatic item)
    {
        if (!_statics.TryGetValue(item, out var mesh))
        {
            mesh = new GpuMesh { Bounds = EnclosingSphere(item.Mesh.CalculateBoundingBox()) };
            _statics.Add(item, mesh);
        }

        return mesh;
    }

    private GpuMesh GetMoveable(WadMoveable item, LevelSettings settings)
    {
        if (!_moveables.TryGetValue(item, out var mesh))
        {
            mesh = new GpuMesh { Bounds = EnclosingSphere(_geometry.GetPoseBounds(item, settings)) };
            _moveables.Add(item, mesh);
        }

        return mesh;
    }

    private GpuMesh GetOrBuildImported(ImportedGeometry imp)
    {
        if (_imported.TryGetValue(imp, out var m)) return m;
        m = BuildImportedMesh(imp);
        _imported[imp] = m;
        return m;
    }

    // ------------------------------------------------------------ Mesh build

    private void EnsureMoveableUploaded(GpuMesh mesh, WadMoveable item, LevelSettings settings)
    {
        if (mesh.Ranges.Length != 0)
            return;

        BeginMesh();

        foreach (var part in _geometry.GetPose(item, settings))
            AppendWadMesh(part.Mesh, part.Transform, part.IsSkin || part.Mesh.LightingType == WadMeshLightingType.Normals);

        UploadMesh(mesh, "Moveable:" + item.Id);
    }

    private GpuMesh BuildImportedMesh(ImportedGeometry imp)
    {
        BeginMesh();
        if (imp.LoadedModel?.Meshes != null)
        {
            foreach (var mesh in imp.LoadedModel.Meshes)
            {
                if (mesh.Vertices == null || mesh.Indices == null) continue;
                bool hasColors = mesh.HasVertexColors;
                foreach (var submesh in mesh.Submeshes.Values)
                {
                    var material = submesh.Material;
                    var list = _vertices[MaterialIndex(material?.DoubleSided == true, material?.AdditiveBlending == true)];
                    var igTex = material?.Texture;
                    var igMapper = Atlas.MapImported(igTex);
                    uint igLayer = ImportedAtlasGeometry.PackLayer(igMapper.Layer);

                    // Only non-additive faces can switch from alpha blending to alpha testing.
                    if (material?.AdditiveBlending != true)
                        igLayer |= 0x40000000u;

                    ImportedAtlasGeometry.Emit(mesh, submesh, vertex =>
                        PushImported(list, vertex, igMapper.Map(vertex.UV), igLayer, hasColors));
                }
            }
        }

        var result = new GpuMesh();
        UploadMesh(result, "Imported:" + (imp.ToString() ?? "?"));
        return result;
    }

    private static void PushImported(List<ObjectVertex> list, ImportedGeometryVertex v,
                                     Vector2 atlasUv, uint layer, bool hasColors)
    {
        Vector3 col = hasColors ? v.Color : Vector3.One;
        list.Add(new ObjectVertex
        {
            Position = v.Position,
            Color    = ObjectVertexColor.PackImported(col),
            UvU      = PackUNorm16(atlasUv.X),
            UvV      = PackUNorm16(atlasUv.Y),
            Layer    = layer,
        });
    }

    private void AppendWadMesh(WadMesh mesh, Matrix4x4 transform, bool normalLit = false)
    {
        if (mesh is null)
            return;

        var pos = mesh.VertexPositions;
        var col = mesh.VertexColors;
        bool hasColors = col is not null && col.Count == pos.Count;
        List<ObjectVertex> verts;
        Span<Vector2> coords = stackalloc Vector2[4];

        foreach (ref readonly var poly in CollectionsMarshal.AsSpan(mesh.Polys))
        {
            if (!poly.HasValidIndices(pos.Count))
                continue;

            ref readonly var ta = ref poly.Texture;
            verts = _vertices[MaterialIndex(ta.DoubleSided, ta.BlendMode == BlendMode.Additive)];
            var corners = poly.CopyTextureCoordinates(coords);

            // Atlas keys use the original bounds. Only the sampled coordinates move inward.
            var mapper = Atlas.MapFace(ta.Texture, corners);
            MathC.InsetTextureCoordinates(corners, 0.5f);
            uint layer = (uint)mapper.Layer;

            foreach (ref var uv in corners)
                uv = mapper.Map(uv);

            Push(poly.Index0, coords[0], layer);
            Push(poly.Index1, coords[1], layer);

            if (!poly.IsTriangle)
            {
                Push(poly.Index3, coords[3], layer);
                Push(poly.Index3, coords[3], layer);
                Push(poly.Index1, coords[1], layer);
            }

            Push(poly.Index2, coords[2], layer);
        }

        void Push(int i, Vector2 uv, uint layer)
        {
            Vector3 c = hasColors && col is not null ? col[i] : Vector3.One;
            verts.Add(new ObjectVertex
            {
                Position = Vector3.Transform(pos[i], transform),
                Color    = ObjectVertexColor.Pack(c, normalLit),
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

    private bool IsVisible(BoundingSphere bounds, in Matrix4x4 model, float scale = 1.0f)
    {
        var center = Vector3.Transform(bounds.Center, model);
        return _frustum.Contains(new BoundingSphere(center, bounds.Radius * MathF.Abs(scale)));
    }

    private void UploadMesh(GpuMesh mesh, string debugName)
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
        {
            mesh.Ranges = ranges;
            return;
        }

        var span = MemoryMarshal.AsBytes(CollectionsMarshal.AsSpan(_combined));
        var vb = _device.CreateBuffer(
            new BufferDesc(
                sizeBytes: span.Length,
                usage:     BufferUsage.Immutable,
                bindFlags: BufferBindFlags.Vertex,
                debugName: debugName),
            span);

        mesh.Vb = vb;
        mesh.VertexCount = _combined.Count;
        mesh.Ranges = ranges;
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
