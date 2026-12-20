using System.Runtime.CompilerServices;
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.InteropServices;
using TombLib;
using TombLib.Graphics;
using TombLib.LevelData;
using TombLib.LevelData.SectorStructs;
using TombLib.Rendering;

using TombLib.Rendering.Preview;
using TombLib.Rendering.Graphics;
using TombLib.Rendering.Graphics.Rhi;
using TombLib.Rendering.Graphics.Text;
using TombLib.Utils;

namespace TombEditor.Rendering;

/// <summary>Records the level and editor overlays into the viewport's active render pass.</summary>
public sealed class LevelRenderer : IDisposable
{
    private readonly IRhiDevice _device;

    // Room geometry pass resources.
    private PipelineHandle          _roomPipeline;
    // Second room pipeline for additive / alpha-blended faces: premultiplied
    // blending, depth-tested but not depth-writing, drawn after the opaque pass.
    private PipelineHandle          _roomTransparentPipeline;
    private BufferHandle            _viewCb;
    // Same view params with RoomAlpha < 1, bound for the hidden-room pass.
    private BufferHandle            _viewCbHidden;
    private TextureAtlas?           _atlas;
    private Level?                  _atlasLevel;
    private ObjectTextureQuality _atlasQuality;
    // Per-mode mesh cache. Geometry / Texturing / Lighting each bake
    // completely different vertex streams, but a user toggling between two
    // modes does so frequently - keeping a separate slot per (kind, white)
    // means the second-visit-onward switch hits a warm cache and avoids the
    // visible lag from rebuilding every visible room synchronously. Memory
    // cost is bounded: 3 kinds x 2 white-flags x N rooms x ~24 KB / room,
    // well under a megabyte on typical levels.
    private readonly Dictionary<RoomMeshKey, RoomMesh> _roomMeshes = new();

    private readonly record struct RoomMeshKey(Room Room, RenderScene.RoomDrawKind Kind, bool WhiteOnly);
    // Moveables / statics / imported geometry pass.
    private ObjectRenderer?                     _objects;
    // Service objects (lights, cameras, sinks, sound sources, memos, placeholders).
    private ServiceObjectRenderer?              _services;
    // Gizmo overlay (translate / rotate / scale handles for the selected object).
    private TombLib.Rendering.Preview.GizmoRenderer? _gizmo;
    // Text overlay (room names, coordinates, object labels, cardinal directions, FPS).
    private TextRenderer?                       _text;
    // TR1 / TR2 sprite-instance pass (no-op on higher engines).
    private SpriteRenderer?                     _sprites;
    // Editor wireframe overlay (room / object bounding boxes, volumes, ghost
    // blocks, flyby paths, the selected object's height line).
    private EditorGeometryRenderer?             _editorGeo;

    // Reusable per-frame scratch arrays. Keeping these as fields avoids
    // a fresh managed allocation on every Bindings / SetVertexBuffers /
    // BeginPass call - adds up to thousands of GC allocations per second
    // otherwise.
    private readonly BufferHandle[]         _scratchCbuf     = new BufferHandle[1];
    private readonly TextureHandle[]        _scratchTex      = new TextureHandle[1];
    private readonly SamplerHandle[]        _scratchSamp     = new SamplerHandle[1];
    private readonly VertexBufferBinding[]  _scratchVb       = new VertexBufferBinding[1];

    [StructLayout(LayoutKind.Sequential, Pack = 1, Size = 256)]
    private struct ViewParams
    {
        public SceneView Scene;
        public Vector4   DofCenterRange;       // flyby DOF: xyz origin, w range
        public Vector4   DofDirectionDistance; // flyby DOF: xyz direction, w distance

        public Vector4 DofColorStrength;
        public Vector4 BrushCenter;
        public Vector4 BrushColor;
        public float ShowExtraBlendingModes;
        public int BrushShape;
        public float BrushRotation;
        public int RoomLightMode;
    }

    // Packed vertex layout (24 B vs the 40 B float-only version):
    //   Position : float3              (12 B)
    //   Color    : R8G8B8A8_UNorm      ( 4 B)
    //   AtlasUv  : R16G16_UNorm        ( 4 B)
    //   GridUv   : R16G16_Float (half) ( 4 B)
    //   Layer    : R32_UInt            ( 4 B)
    // Compaction strategy mirrors what the legacy Dx11RenderingDrawingRoom
    // does: room geometry is heavy on vertex count and the room shader only
    // needs limited precision for color / UV. The Layer attribute picks the
    // array-texture layer the atlas region lives in (atlas is Texture2DArray).
    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    private struct RoomVertex
    {
        public Vector3 Position;     // 0..12
        public uint    ColorRgba8;   // 12..16 (R8G8B8A8_UNorm)
        public ushort  UvU;          // 16..18 (R16G16_UNorm, atlas)
        public ushort  UvV;          // 18..20
        public Half    GridUvU;      // 20..22 (R16G16_Float)
        public Half    GridUvV;      // 22..24
        public uint    Layer;        // 24..28 (R32_UInt)
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
    private static uint PackColor(Vector3 c, uint alphaByte, float scale)
    {
        uint r = (uint)Math.Clamp((int)(c.X * scale + 0.5f), 0, 255);
        uint g = (uint)Math.Clamp((int)(c.Y * scale + 0.5f), 0, 255);
        uint b = (uint)Math.Clamp((int)(c.Z * scale + 0.5f), 0, 255);
        // The alpha byte is mode-dependent metadata, not opacity: in Geometry
        // mode it is the sector-overlay flag (255 = composite sprite add/sub),
        // in Texturing / Lighting mode it carries the face BlendMode (0-15).
        uint a = Math.Clamp(alphaByte, 0u, 255u);
        return r | (g << 8) | (b << 16) | (a << 24);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
    private static ushort PackUNorm16(float v) =>
        (ushort)Math.Clamp((int)(v * 65535f + 0.5f), 0, 65535);

    private readonly record struct RoomMesh(BufferHandle Vb, int VertexCount, int OpaqueVertexCount);

    private readonly List<RoomMesh> _transparentRooms = [];

    public LevelRenderer(IRhiDevice device, WadSceneGeometry geometry)
    {
        _device = device;
        InitRoomPipeline(geometry);
    }

    private void InitRoomPipeline(WadSceneGeometry geometry)
    {
        var (vs, ps) = ShaderLibrary.Load("RoomGeometry");

        // Two room pipelines sharing one shader. The opaque pass writes depth
        // and renders Normal / AlphaTest faces; the transparent pass blends
        // additive / alpha-blended faces with premultiplied alpha and does
        // NOT write depth, so they composite correctly over the geometry
        // already drawn behind them.
        PipelineHandle MakeRoomPipeline(BlendState blend, DepthStencilState depth, string name)
            => _device.CreatePipeline(new PipelineDesc
            {
                VertexShader   = vs,
                FragmentShader = ps,
                VertexAttributes = new[]
                {
                    new VertexAttribute("POSITION", 0, Format.R32G32B32_Float, bufferSlot: 0, offset: 0),
                    new VertexAttribute("COLOR",    0, Format.R8G8B8A8_UNorm,  bufferSlot: 0, offset: 12),
                    new VertexAttribute("TEXCOORD", 0, Format.R16G16_UNorm,    bufferSlot: 0, offset: 16),
                    new VertexAttribute("TEXCOORD", 1, Format.R16G16_Float,    bufferSlot: 0, offset: 20),
                    new VertexAttribute("TEXCOORD", 2, Format.R32_UInt,        bufferSlot: 0, offset: 24),
                },
                VertexBufferLayouts    = new[] { new VertexBufferLayout(strideBytes: 28) },
                Topology               = PrimitiveTopology.TriangleList,
                // TR room geometry is wound so triangles face *into* the room;
                // cull back faces so walls vanish when the camera is outside.
                Rasterizer             = new RasterizerState(CullMode.Back),
                DepthStencil           = depth,
                BlendStates            = new[] { blend },
                ColorAttachmentFormats = new[] { Format.B8G8R8A8_UNorm },
                DepthAttachmentFormat  = Format.D24_UNorm_S8_UInt,
                DebugName              = name,
            });

        _roomPipeline            = MakeRoomPipeline(BlendState.PremultipliedAlpha,
                                                    DepthStencilState.Default,
                                                    "RoomGeometryPipeline");
        _roomTransparentPipeline = MakeRoomPipeline(BlendState.PremultipliedAlpha,
                                                    DepthStencilState.DepthReadOnly,
                                                    "RoomGeometryTransparentPipeline");

        _viewCb = _device.CreateBuffer(
            new BufferDesc(
                sizeBytes: System.Runtime.CompilerServices.Unsafe.SizeOf<ViewParams>(),
                usage:     BufferUsage.DynamicUniform,
                bindFlags: BufferBindFlags.Constant,
                debugName: "RoomViewParams"),
            ReadOnlySpan<byte>.Empty);

        _viewCbHidden = _device.CreateBuffer(
            new BufferDesc(
                sizeBytes: System.Runtime.CompilerServices.Unsafe.SizeOf<ViewParams>(),
                usage:     BufferUsage.DynamicUniform,
                bindFlags: BufferBindFlags.Constant,
                debugName: "RoomViewParamsHidden"),
            ReadOnlySpan<byte>.Empty);

        _objects   = new ObjectRenderer(_device, geometry);
        _services  = new ServiceObjectRenderer(_device);
        _gizmo     = new TombLib.Rendering.Preview.GizmoRenderer(_device);
        _text      = new TextRenderer(_device);
        _sprites   = new SpriteRenderer(_device);
        _editorGeo = new EditorGeometryRenderer(_device);
    }

    public void RenderFrame(ICommandList cl, in RenderScene scene, Room[] visibleRooms)
    {
        if (_text != null && scene.Labels is { Count: > 0 })
            _text.Prepare(scene.Labels, scene.LabelFont);

        // Upload view-projection. NOTE: no transpose. .NET's Matrix4x4 is
        // row-major and HLSL matrices default to column-major, so the
        // raw byte upload is read by the shader as the transpose, which is
        // exactly what mul(M, v_column) expects when the CPU code uses
        // row-vector convention. The legacy renderer follows the same
        // convention - verified against Dx11RenderingStateBuffer.
        var vp = new ViewParams
        {
            Scene = new SceneView
            {
                ViewProjection = scene.ViewProjection,
                GridLineWidth = scene.GridLineWidth,
                GridEnabled = scene.DrawKind == RenderScene.RoomDrawKind.Geometry ? 1.0f : 0.0f,
                RoomAlpha = 1.0f,
                AlphaCutoff = scene.HideTransparentFaces ? 0.01f : -1.0f
            },
            ShowExtraBlendingModes = scene.ShowExtraBlendingModes ? 1.0f : 0.0f,
            RoomLightMode = !scene.LightingMode ? -1 : scene.Level.Settings.GameVersion switch
            {
                TRVersion.Game.TR1 or TRVersion.Game.TR1X or TRVersion.Game.TR2 or TRVersion.Game.TR2X => 2,
                TRVersion.Game.TR3 or TRVersion.Game.TR3X or TRVersion.Game.TR4 => 1,
                TRVersion.Game.TRNG when !scene.Level.Settings.Room32BitLighting => 1,
                _ => 0
            }
        };
        // Flyby depth-of-field overlay params (left zero - DofColorStrength.w
        // == 0 - when no DOF flyby is selected, so the shader skips it).
        if (scene.Dof is { } dof)
        {
            vp.DofCenterRange       = dof.CenterRange;
            vp.DofDirectionDistance = dof.DirectionDistance;
            vp.DofColorStrength     = dof.ColorStrength;
        }

        if (scene.Brush is { } brush)
        {
            vp.BrushCenter = brush.Center;
            vp.BrushColor = brush.Color;
            vp.BrushShape = brush.Shape;
            vp.BrushRotation = brush.Rotation;
        }

        // Same params with a reduced RoomAlpha - bound for the hidden-room pass.
        var vpHidden = vp;
        vpHidden.Scene.RoomAlpha = 0.45f;
        unsafe
        {
            cl.UpdateBuffer(_viewCb,       0, new ReadOnlySpan<byte>(&vp,       sizeof(ViewParams)));
            cl.UpdateBuffer(_viewCbHidden, 0, new ReadOnlySpan<byte>(&vpHidden, sizeof(ViewParams)));
        }

        if (scene.Level != null)
        {
            EnsureAtlas(scene.Level, scene.ObjectQuality, visibleRooms);

            // Bindings are persistent across pipeline switches in this RHI,
            // so we set them once up front: the room / object / skybox
            // pipelines share the same b0/t0/s0 layout (view-projection cbuf
            // + atlas texture + atlas sampler).
            cl.SetPipeline(_roomPipeline);
            _scratchCbuf[0] = _viewCb;
            _scratchTex [0] = _atlas!.Texture;
            _scratchSamp[0] = scene.BilinearFilter ? _atlas.Sampler : _atlas.PointSampler;
            cl.SetBindings(new Bindings
            {
                ConstantBuffers = _scratchCbuf,
                Textures        = _scratchTex,
                Samplers        = _scratchSamp,
            });

            // Horizon (skybox) - drawn first with depth disabled so room
            // geometry naturally paints over it. Skipped when the user has
            // turned off "Draw horizon" in the editor.
            if (scene.ShowHorizon && _objects != null)
            {
                _objects.RenderSkybox(cl, scene.Level, _atlas, scene.Camera.GetPosition());
                // RenderSkybox left the skybox pipeline bound. Restore the
                // room pipeline for the upcoming foreach.
                cl.SetPipeline(_roomPipeline);
            }

            // One SectorTextureDefault per frame, mutated per room: only the
            // selected room gets a populated SelectionArea / HighlightArea
            // (matches the legacy CacheRoom behavior).
            var st = new SectorTextureDefault
            {
                ColoringInfo                  = scene.ColoringInfo,
                DrawIllegalSlopes             = scene.ShowIllegalSlopes,
                DrawSlideDirections           = scene.ShowSlideDirections,
                ProbeAttributesThroughPortals = scene.ProbeAttributesThroughPortals,
                // Always false - hidden rooms keep full meshes and are faded
                // in a dedicated pass instead of having their faces stripped.
                HideHiddenRooms               = false,
            };

            _transparentRooms.Clear();
            SectorTextureGetDelegate getTexture = st.Get;

            // Opaque room pass - Normal / AlphaTest faces, depth write on.
            foreach (Room room in visibleRooms)
            {
                // Hidden rooms are drawn faded in a dedicated pass below.
                if (scene.HideHiddenRooms && room.Properties.Hidden) continue;

                if (ReferenceEquals(room, scene.SelectedRoom))
                {
                    st.SelectionArea  = scene.SelectionArea;
                    st.HighlightArea  = scene.HighlightArea;
                    st.SelectionArrow = scene.SelectionArrow;
                }
                else
                {
                    st.SelectionArea  = new RectangleInt2(-1, -1, -1, -1);
                    st.HighlightArea  = new RectangleInt2(-1, -1, -1, -1);
                    st.SelectionArrow = ArrowType.EntireFace;
                }

                var mesh = GetOrCreateRoomMesh(room, getTexture, scene.DrawKind, scene.ShowLightingWhiteTextureOnly);
                if (mesh.VertexCount > mesh.OpaqueVertexCount)
                    _transparentRooms.Add(mesh);

                if (mesh.OpaqueVertexCount == 0)
                    continue;

                _scratchVb[0] = new VertexBufferBinding(mesh.Vb, 0);
                cl.SetVertexBuffers(_scratchVb);
                cl.Draw(mesh.OpaqueVertexCount);
            }

            if (_transparentRooms.Count > 0)
                cl.SetPipeline(_roomTransparentPipeline);

            foreach (var mesh in _transparentRooms)
            {
                int transparentCount = mesh.VertexCount - mesh.OpaqueVertexCount;
                _scratchVb[0] = new VertexBufferBinding(mesh.Vb, 0);
                cl.SetVertexBuffers(_scratchVb);
                cl.Draw(transparentCount, 1, mesh.OpaqueVertexCount);
            }

            _objects?.Render(cl, visibleRooms, scene, _atlas);

            // Service objects (lights / cameras / sinks / sounds / memos / placeholders).
            // Billboards are alpha-blended + depth-tested so they read on top of
            // room floors but still hide behind walls. Volume lines for the
            // selected light / flyby use the same Z buffer.
            ServiceObjectRenderer.SelectionOverlay selectedIcons = default;

            if (_services is not null && (scene.ShowServiceObjects || scene.ShowVolumeMarkers))
                selectedIcons = _services.Render(cl, visibleRooms, scene.Level, scene.ViewProjection,
                                 scene.Camera.GetPosition(),
                                 scene.Highlighted, scene.SelectionTint,
                                 scene.ShowMoveables, scene.ShowStatics, scene.ShowImportedGeometry,
                                 scene.ShowLightMeshes, scene.UseServiceSprites,
                                 scene.ShowVolumeMarkers, scene.VolumeColor, scene.ShowServiceObjects);

            // Hidden-room pass - rooms flagged hidden are drawn last and
            // faded (RoomAlpha < 1 via _viewCbHidden) instead of being
            // culled, so the user still sees their outline and contents.
            if (scene.HideHiddenRooms)
            {
                cl.SetPipeline(_roomTransparentPipeline);
                _scratchCbuf[0] = _viewCbHidden;
                _scratchTex [0] = _atlas!.Texture;
                _scratchSamp[0] = scene.BilinearFilter ? _atlas.Sampler : _atlas.PointSampler;
                cl.SetBindings(new Bindings
                {
                    ConstantBuffers = _scratchCbuf,
                    Textures        = _scratchTex,
                    Samplers        = _scratchSamp,
                });
                st.SelectionArea  = new RectangleInt2(-1, -1, -1, -1);
                st.HighlightArea  = new RectangleInt2(-1, -1, -1, -1);
                st.SelectionArrow = ArrowType.EntireFace;
                foreach (Room room in visibleRooms)
                {
                    if (!room.Properties.Hidden) continue;
                    var mesh = GetOrCreateRoomMesh(room, getTexture, scene.DrawKind, scene.ShowLightingWhiteTextureOnly);
                    if (mesh.VertexCount == 0) continue;
                    _scratchVb[0] = new VertexBufferBinding(mesh.Vb, 0);
                    cl.SetVertexBuffers(_scratchVb);
                    cl.Draw(mesh.VertexCount);
                }
            }

            if (scene.ShowOtherObjects && _sprites is not null && _atlas is not null)
                _sprites.Render(cl, visibleRooms, _atlas, scene);

            // Editor wireframe overlay - room / object bounding boxes,
            // volumes, ghost blocks, flyby paths, height line. Depth-tested
            // so it sits naturally in the scene.
            if (_editorGeo != null)
                _editorGeo.Render(cl, visibleRooms, scene.Level, scene.ViewProjection, scene);

            // Gizmo overlay - depth-disabled, drawn last so it's always
            // visible over the selected object.
            if (_gizmo != null && scene.GizmoState.HasValue)
                _gizmo.Render(cl, scene.GizmoState.Value, scene.ViewProjection);

            selectedIcons.Draw(cl);

            // Text overlay - room names, coordinates, selected-object info,
            // cardinal directions, FPS. Drawn after the gizmo so labels read
            // on top of everything else.
            if (_text != null && scene.Labels is { Count: > 0 })
                _text.Render(cl, scene.Labels, scene.ViewProjection, scene.ViewportSize.Width, scene.ViewportSize.Height);

        }

    }

    private void EnsureAtlas(Level level, ObjectTextureQuality quality, ReadOnlySpan<Room> visibleRooms)
    {
        if (_atlas is not null && ReferenceEquals(_atlasLevel, level) && _atlasQuality == quality &&
            _atlas.TryIncludeRooms(visibleRooms))
            return;

        if (_atlas is not null)
        {
            _atlas.Dispose();
            _atlas = null;
            _objects?.InvalidateAll();
        }

        _atlas = new TextureAtlas(_device, level, quality: quality);
        _atlasQuality = quality;
        _atlasLevel = level;
        // Mesh UVs depend on the atlas layout, so previously cached meshes
        // (built against the OLD atlas) become invalid the moment we swap.
        DropRoomMeshes();
    }

    private RoomMesh GetOrCreateRoomMesh(Room room, SectorTextureGetDelegate sectorTextureGet,
                                          RenderScene.RoomDrawKind kind, bool whiteOnly)
    {
        // whiteOnly is only meaningful in Lighting mode - collapse the key
        // for other modes so we don't waste cache slots.
        bool keyWhite = kind == RenderScene.RoomDrawKind.Lighting && whiteOnly;
        var key = new RoomMeshKey(room, kind, keyWhite);
        if (_roomMeshes.TryGetValue(key, out var existing))
            return existing;
        var mesh = BuildRoomMesh(room, sectorTextureGet, kind, keyWhite);
        _roomMeshes[key] = mesh;
        return mesh;
    }

    private void DropRoomMeshes()
    {
        foreach (var m in _roomMeshes.Values)
            _device.Destroy(m.Vb);
        _roomMeshes.Clear();
    }

    /// <summary>
    /// Invalidate every cached mesh for the given room across all modes
    /// (RoomGeometryChanged / selection-rect changes touch every kind).
    /// </summary>
    public void InvalidateRoom(Room room)
    {
        _atlas?.InvalidateRoom(room);
        InvalidateRoomMesh(room);
    }

    /// <summary>Refreshes baked colors and highlights without rescanning the texture regions.</summary>
    internal void InvalidateRoomMesh(Room room)
    {
        Remove(RenderScene.RoomDrawKind.Geometry);
        Remove(RenderScene.RoomDrawKind.Texturing);
        Remove(RenderScene.RoomDrawKind.Lighting);
        Remove(RenderScene.RoomDrawKind.Lighting, true);

        void Remove(RenderScene.RoomDrawKind kind, bool whiteOnly = false)
        {
            if (_roomMeshes.Remove(new RoomMeshKey(room, kind, whiteOnly), out var mesh))
                _device.Destroy(mesh.Vb);
        }
    }

    /// <summary>Drop all cached room meshes and the atlas (call on LevelChanged).</summary>
    public void InvalidateAllRooms()
    {
        DropRoomMeshes();
        _atlas?.Dispose();
        _atlas = null;
        _atlasLevel = null;
        _objects?.InvalidateAll();
    }

    // Editor-look tints applied on top of the SectorTextureDefault.Color
    // classification. Match the legacy "selection red / highlight yellow"
    // visual reasonably closely without being pixel-perfect.
    private static readonly Vector3 _selectionTint   = new(1.0f, 0.15f, 0.15f);
    private static readonly Vector3 _highlightTint   = new(1.0f, 0.95f, 0.30f);

    private RoomMesh BuildRoomMesh(Room room, SectorTextureGetDelegate sectorTextureGet,
                                    RenderScene.RoomDrawKind kind, bool whiteOnly)
    {
        bool texturing = kind == RenderScene.RoomDrawKind.Texturing;
        bool lighting  = kind == RenderScene.RoomDrawKind.Lighting;
        var geom = room.RoomGeometry;
        int singleSidedVertexCount = geom.VertexPositions.Count;
        if (singleSidedVertexCount == 0 || _atlas == null)
            return new RoomMesh(default, 0, 0);

        int triCount = singleSidedVertexCount / 3;
        // Legacy out-of-bounds threshold: TombEngine clamps at 1024 px,
        // older engines at 256 px (see Dx11RenderingDrawingRoom).
        float maxTexCoordSpan = (room.Level?.IsTombEngine == true) ? 1024.0f : 256.0f;
        // Preserve the extended lighting range in the same packed vertex format.
        float colorScale = lighting ? 128.0f : 255.0f;
        bool textured = texturing || lighting;

        // Count visible triangles. Hidden / Invisible drop out of the VB.
        // Invisible faces (no texture / TextureInvisible) are skipped in
        // textured / lighting passes only -- in geometry mode they still
        // need to draw so the sector outline / classification stays visible.
        int visibleTris = 0;
        var triResults = new SectorTextureResult[triCount];
        for (int i = 0; i < triCount; i++)
        {
            var ta = geom.TriangleTextureAreas[i];
            if (textured && ta.TextureIsInvisible) continue;

            SectorFaceIdentity faceId = geom.TriangleSectorInfo[i];
            triResults[i] = sectorTextureGet(room, faceId.Position.X, faceId.Position.Y, faceId.Face);

            if (triResults[i].Hidden) continue;
            visibleTris++;
        }

        if (visibleTris == 0)
            return new RoomMesh(default, 0, 0);

        Vector3 wp = room.WorldPos;
        // Faces split into opaque (Normal / AlphaTest) and transparent
        // (additive / alpha-blended) groups, drawn in two passes with the
        // matching pipeline.
        var opaqueVerts      = new List<RoomVertex>(visibleTris * 3);
        var transparentVerts = new List<RoomVertex>();

        for (int i = 0; i < triCount; i++)
        {
            var ta = geom.TriangleTextureAreas[i];
            if (textured && ta.TextureIsInvisible) continue;

            var res = triResults[i];
            if (res.Hidden) continue;

            Vector2 eu0 = geom.VertexEditorUVs[i * 3 + 0];
            Vector2 eu1 = geom.VertexEditorUVs[i * 3 + 1];
            Vector2 eu2 = geom.VertexEditorUVs[i * 3 + 2];

            Vector3 c0, c1, c2;
            Vector2 uv0, uv1, uv2;
            uint    layer = (uint)_atlas.WhitePixelLayer;
            bool    overlay = false;

            if (texturing)
            {
                // Texturing mode:
                //   - Textured face   full-bright texture (RoomDisableVertexColors path)
                //   - File missing   tile texture_unavailable.png pattern across the sector quad
                //   - UVs out of bounds   tile texture_coord_out_of_bounds.png
                //   - (Invisible faces were already filtered out above.)
                Vector3 tint = res.Dimmed ? new Vector3(0.5f) : Vector3.One;
                if (res.Highlighted) tint = Vector3.Lerp(tint, _highlightTint, 0.30f);
                if (res.Selected)    tint = Vector3.Lerp(tint, _selectionTint, 0.45f);

                if (ta.TextureIsUnavailable)
                {
                    (int ul, Vector2 u0) = _atlas.GetUnavailableUv(eu0);
                    (_,     Vector2 u1) = _atlas.GetUnavailableUv(eu1);
                    (_,     Vector2 u2) = _atlas.GetUnavailableUv(eu2);
                    uv0 = u0; uv1 = u1; uv2 = u2;
                    layer = (uint)ul;
                    c0 = c1 = c2 = tint;
                }
                else if (ta.AreTriangleCoordsOutOfBounds(maxTexCoordSpan))
                {
                    (int ol, Vector2 o0) = _atlas.GetOutOfBoundsUv(eu0);
                    (_,     Vector2 o1) = _atlas.GetOutOfBoundsUv(eu1);
                    (_,     Vector2 o2) = _atlas.GetOutOfBoundsUv(eu2);
                    uv0 = o0; uv1 = o1; uv2 = o2;
                    layer = (uint)ol;
                    c0 = c1 = c2 = tint;
                }
                else
                {
                    var mapper = _atlas.MapFace(ta.Texture, ta.TexCoord0, ta.TexCoord1, ta.TexCoord2);
                    uv0 = mapper.Map(ta.TexCoord0);
                    uv1 = mapper.Map(ta.TexCoord1);
                    uv2 = mapper.Map(ta.TexCoord2);
                    layer = (uint)mapper.Layer;
                    c0 = c1 = c2 = tint;
                }
            }
            else if (lighting)
            {
                // Lighting mode: real textures x per-vertex lighting (matches
                // legacy RoomDisableVertexColors=false + RoomGridForce=false
                // path). With whiteOnly on, swap the texture for the atlas
                // white pixel so the user sees pure lighting on a uniform
                // surface - the "DrawWhiteLighting" toggle.
                if (whiteOnly)
                {
                    uv0 = uv1 = uv2 = _atlas.WhitePixelUv;
                }
                else if (ta.TextureIsUnavailable)
                {
                    (int ul, Vector2 u0) = _atlas.GetUnavailableUv(eu0);
                    (_,     Vector2 u1) = _atlas.GetUnavailableUv(eu1);
                    (_,     Vector2 u2) = _atlas.GetUnavailableUv(eu2);
                    uv0 = u0; uv1 = u1; uv2 = u2;
                    layer = (uint)ul;
                }
                else if (ta.AreTriangleCoordsOutOfBounds(maxTexCoordSpan))
                {
                    (int ol, Vector2 o0) = _atlas.GetOutOfBoundsUv(eu0);
                    (_,     Vector2 o1) = _atlas.GetOutOfBoundsUv(eu1);
                    (_,     Vector2 o2) = _atlas.GetOutOfBoundsUv(eu2);
                    uv0 = o0; uv1 = o1; uv2 = o2;
                    layer = (uint)ol;
                }
                else
                {
                    var mapper = _atlas.MapFace(ta.Texture, ta.TexCoord0, ta.TexCoord1, ta.TexCoord2);
                    uv0 = mapper.Map(ta.TexCoord0);
                    uv1 = mapper.Map(ta.TexCoord1);
                    uv2 = mapper.Map(ta.TexCoord2);
                    layer = (uint)mapper.Layer;
                }

                c0 = geom.VertexColors[i * 3 + 0];
                c1 = geom.VertexColors[i * 3 + 1];
                c2 = geom.VertexColors[i * 3 + 2];

                // Keep the selection / highlight cue visible so the user
                // doesn't lose track of which sectors they have selected.
                if (res.Highlighted)
                {
                    c0 = Vector3.Lerp(c0, _highlightTint, 0.30f);
                    c1 = Vector3.Lerp(c1, _highlightTint, 0.30f);
                    c2 = Vector3.Lerp(c2, _highlightTint, 0.30f);
                }
                if (res.Selected)
                {
                    c0 = Vector3.Lerp(c0, _selectionTint, 0.45f);
                    c1 = Vector3.Lerp(c1, _selectionTint, 0.45f);
                    c2 = Vector3.Lerp(c2, _selectionTint, 0.45f);
                }
            }
            else
            {
                // Geometry / ObjectPlacement modes (handled here): sector
                // classification colour + sector overlay sprite (slope
                // arrows, slide markers, ...).
                Vector3 baseColor = new(res.Color.X, res.Color.Y, res.Color.Z);
                if (res.Dimmed)      baseColor *= 0.5f;
                if (res.Highlighted) baseColor = Vector3.Lerp(baseColor, _highlightTint, 0.55f);
                if (res.Selected)    baseColor = Vector3.Lerp(baseColor, _selectionTint, 0.70f);
                c0 = c1 = c2 = baseColor;

                if (res.SectorTexture != SectorTexture.None)
                {
                    var (ovLayer, ov0) = _atlas.GetSectorOverlayUv(res.SectorTexture, Vector2.Abs(eu0));
                    var (_,       ov1) = _atlas.GetSectorOverlayUv(res.SectorTexture, Vector2.Abs(eu1));
                    var (_,       ov2) = _atlas.GetSectorOverlayUv(res.SectorTexture, Vector2.Abs(eu2));
                    uv0 = ov0; uv1 = ov1; uv2 = ov2;
                    layer   = (uint)ovLayer;
                    overlay = true;
                }
                else
                {
                    uv0 = uv1 = uv2 = _atlas.WhitePixelUv;
                }
            }

            // The face BlendMode decides which pass the triangle joins. In
            // Geometry mode there are no real textures, so the alpha byte
            // keeps its sector-overlay meaning and every face is opaque.
            uint alphaByte;
            bool transparent;
            if (texturing || lighting)
            {
                int bm      = (int)ta.BlendMode;
                alphaByte   = (uint)Math.Clamp(bm, 0, 15);
                transparent = bm >= 2;   // Additive(2) and up are blended
            }
            else
            {
                alphaByte   = overlay ? 255u : 0u;
                transparent = false;
            }

            var dst = transparent ? transparentVerts : opaqueVerts;
            dst.Add(new RoomVertex
            {
                Position   = geom.VertexPositions[i * 3 + 0] + wp,
                ColorRgba8 = PackColor(c0, alphaByte, colorScale),
                UvU        = PackUNorm16(uv0.X),
                UvV        = PackUNorm16(uv0.Y),
                GridUvU    = (Half)eu0.X,
                GridUvV    = (Half)eu0.Y,
                Layer      = layer,
            });
            dst.Add(new RoomVertex
            {
                Position   = geom.VertexPositions[i * 3 + 1] + wp,
                ColorRgba8 = PackColor(c1, alphaByte, colorScale),
                UvU        = PackUNorm16(uv1.X),
                UvV        = PackUNorm16(uv1.Y),
                GridUvU    = (Half)eu1.X,
                GridUvV    = (Half)eu1.Y,
                Layer      = layer,
            });
            dst.Add(new RoomVertex
            {
                Position   = geom.VertexPositions[i * 3 + 2] + wp,
                ColorRgba8 = PackColor(c2, alphaByte, colorScale),
                UvU        = PackUNorm16(uv2.X),
                UvV        = PackUNorm16(uv2.Y),
                GridUvU    = (Half)eu2.X,
                GridUvV    = (Half)eu2.Y,
                Layer      = layer,
            });
        }

        // Opaque first, transparent appended after - the render loop draws
        // [0, OpaqueVertexCount) then [OpaqueVertexCount, VertexCount).
        int opaqueCount = opaqueVerts.Count;
        var verts = new RoomVertex[opaqueCount + transparentVerts.Count];
        opaqueVerts.CopyTo(verts, 0);
        transparentVerts.CopyTo(verts, opaqueCount);
        if (verts.Length == 0)
            return new RoomMesh(default, 0, 0);

        var bytes = MemoryMarshal.AsBytes(verts.AsSpan());
        var vb = _device.CreateBuffer(
            new BufferDesc(
                sizeBytes: bytes.Length,
                usage:     BufferUsage.Immutable,
                bindFlags: BufferBindFlags.Vertex,
                debugName: "Room:" + (room.Name ?? "?")),
            bytes);
        return new RoomMesh(vb, verts.Length, opaqueCount);
    }

    public void Dispose()
    {
        _device.WaitIdle();
        InvalidateAllRooms();
        _atlas?.Dispose();
        _objects?.Dispose();
        _services?.Dispose();
        _gizmo?.Dispose();
        _text?.Dispose();
        _sprites?.Dispose();
        _editorGeo?.Dispose();
        if (_viewCb.IsValid)                   _device.Destroy(_viewCb);
        if (_viewCbHidden.IsValid)             _device.Destroy(_viewCbHidden);
        if (_roomPipeline.IsValid)             _device.Destroy(_roomPipeline);
        if (_roomTransparentPipeline.IsValid)  _device.Destroy(_roomTransparentPipeline);
    }
}
