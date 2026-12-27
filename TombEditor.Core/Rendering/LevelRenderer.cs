using NLog;
using System;
using System.Buffers;
using System.Collections.Generic;
using System.Diagnostics;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using TombEditor.SectorEditing;
using TombLib;
using TombLib.Graphics;
using TombLib.LevelData;
using TombLib.LevelData.Engines;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorEnums.Extensions;
using TombLib.LevelData.SectorStructs;
using TombLib.Rendering;
using TombLib.Rendering.Graphics;
using TombLib.Rendering.Graphics.Rhi;
using TombLib.Rendering.Graphics.Text;
using TombLib.Rendering.Preview;
using TombLib.Utils;

namespace TombEditor.Rendering;

/// <summary>Records the level and editor overlays into the viewport's active render pass.</summary>
public sealed class LevelRenderer : IDisposable
{
    private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();
    private readonly IRhiDevice _device;
    private bool _safeMode;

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
    // Each draw kind bakes different vertex colors. White lighting shares the textured lighting mesh.
    private readonly Dictionary<RoomMeshKey, RoomMesh> _roomMeshes = new();
    private readonly SectorTextureDefault _sectorTextures = new() { HideHiddenRooms = false };
    private readonly SectorTextureGetDelegate _getSectorTexture;
    private float _maxTexCoordSpan;

    private readonly record struct RoomMeshKey(Room Room, RenderScene.RoomDrawKind Kind);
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
    private readonly Dictionary<Room, GhostBlockInstance[]> _roomGhosts = [];
    private readonly List<GhostBlockInstance> _visibleGhosts = [];
    private EditorGeometryRenderer?             _editorGeo;

    // Reusable per-frame scratch arrays. Keeping these as fields avoids
    // a fresh managed allocation on every Bindings / SetVertexBuffers /
    // BeginPass call - adds up to thousands of GC allocations per second
    // otherwise.
    private readonly BufferHandle[]         _scratchCbuf     = new BufferHandle[1];
    private readonly TextureHandle[]        _scratchTex      = new TextureHandle[1];
    private readonly SamplerHandle[]        _scratchSamp     = new SamplerHandle[1];
    private readonly VertexBufferBinding[]  _scratchVb       = new VertexBufferBinding[1];
    private readonly BufferHandle[]         _scratchStorage  = new BufferHandle[1];

    // The selected sectors of a selection of another shape than a rectangle or with halves, one byte per sector of its bounds (SelectionMask).
    // The shader reads it only when the selection is masked, but the room pipeline always binds it. The halves depend on the splits of the
    // room, so a change of its geometry packs the mask again.
    private BufferHandle  _selectionMask;
    private SectorRegion? _selectionMaskRegion;
    private Room?         _selectionMaskRoom;
    private ArrowType?    _selectionMaskArrow;

    // One horizontal face, three wall bands per compass direction and per diagonal split, then the halves of split floors and ceilings.
    private const int SplitHalfArrowStart = 28;
    private const int ArrowTileCount = SplitHalfArrowStart + 2 * 4 * 2 * 2;

    // Layer bits of a vertex for the RoomGeometry shader. In the texture views a face draws its texture, or it is
    // invisible and draws its grid outline alone; every other face draws its sector color as in the geometry view.
    private const uint TextureFaceBit = 0x80u;
    private const uint InvisibleFaceBit = 0x40u;

    // Water rooms take an aqua tint in every 3D view. Sector colors are blended here; textured faces carry
    // WaterFaceBit, the highest bit of the sector X field, and the shader tints them.
    private const uint WaterFaceBit = 0x80000u;
    private static readonly Vector3 s_waterSectorColor = new(128.0f / 255.0f, 224.0f / 255.0f, 1.0f); // #80E0FF, as in the games.
    private const float WaterSectorBlend = 0.35f;

    [InlineArray(ArrowTileCount)]
    private struct ArrowTable
    {
        private ArrowTile _first;
    }

    // Flags: bit 0 draws the picture as an overlay; bits 1-2 fit it into a half of a split sector (1 the whole half, 2 a square in the half). For the whole half, bits 3-4 are its
    // corner at the right angle (bit 3 east, bit 4 south); for a square, bits 5-12 and 13-20 are its west and north sides and bits 21-28 its size, in 255ths of the sector.
    private readonly record struct ArrowTile(uint Start, uint End, uint Layer, uint Flags);

    private ArrowTable _arrows;
    private (ArrowType Arrow, bool KeepsSteps)? _cachedArrow;
    private SplitArrowFit _splitArrowFit = SplitArrowFit.Unstretched;

    [StructLayout(LayoutKind.Sequential, Pack = 1, Size = 1200)]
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
        public float WhiteLighting;
        public Vector3 SelectionOutline;
        public RectangleInt2 SelectionArea;
        public RectangleInt2 HighlightArea;
        public ArrowTable Arrows;
        public uint SelectionMasked;
    }

    // Packed vertex layout (28 B):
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
        // The alpha byte is metadata, not opacity: a face in its sector color
        // encodes the arrow index, dimming and sector overlay flags, a face with
        // a texture carries its BlendMode (0-15) and, in its high four bits, the
        // half of a split sector the face draws.
        uint a = Math.Clamp(alphaByte, 0u, 255u);
        return r | (g << 8) | (b << 16) | (a << 24);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
    private static ushort PackUNorm16(float v) =>
        (ushort)Math.Clamp((int)(v * 65535f + 0.5f), 0, 65535);

    // SectorColored marks a mesh that bakes the sector colors and overlays, which the color settings change.
    private readonly record struct RoomMesh(BufferHandle Vb, int VertexCount, int OpaqueVertexCount, bool SectorColored);

    private readonly List<(RoomMesh Mesh, int FirstInstance)> _transparentRooms = [];

    public LevelRenderer(IRhiDevice device, WadSceneGeometry geometry, bool safeMode = false)
    {
        _device = device;
        _safeMode = safeMode;
        _getSectorTexture = _sectorTextures.Get;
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

        _selectionMask = CreateSelectionMask([0u]);

        _objects   = new ObjectRenderer(_device, geometry);
        _services  = new ServiceObjectRenderer(_device);
        _gizmo     = new TombLib.Rendering.Preview.GizmoRenderer(_device);
        _text      = new TextRenderer(_device);
        _sprites   = new SpriteRenderer(_device);
        _editorGeo = new EditorGeometryRenderer(_device);
    }

    public void RenderFrame(ICommandList cl, in RenderScene scene, ReadOnlySpan<Room> visibleRooms)
    {
        _sprites?.ClearDisplayedSprites();
        var labels = scene.Labels;

        if (_text is not null && labels is { Count: > 0 })
            labels = _text.PrepareVisible(labels, scene.ViewProjection, scene.ViewportSize.Width, scene.ViewportSize.Height, scene.LabelFont);

        // Upload view-projection. NOTE: no transpose. .NET's Matrix4x4 is
        // row-major and HLSL matrices default to column-major, so the
        // raw byte upload is read by the shader as the transpose, which is
        // exactly what mul(M, v_column) expects when the CPU code uses
        // row-vector convention. The legacy renderer follows the same
        // convention - verified against Dx11RenderingStateBuffer.
        var selection = scene.ColoringInfo.SectorColorScheme.ColorSelection;
        var vp = new ViewParams
        {
            Scene = new SceneView
            {
                ViewProjection = scene.ViewProjection,
                GridLineWidth = scene.GridLineWidth,
                RoomAlpha = 1.0f,
                AlphaCutoff = scene.HideTransparentFaces ? 0.01f : -1.0f
            },
            ShowExtraBlendingModes = scene.ShowExtraBlendingModes ? 1.0f : 0.0f,
            SelectionArea = scene.Selection.Bounds,
            SelectionMasked = IsMasked(scene.Selection) ? 1u : 0u,
            HighlightArea = scene.HighlightArea,
            SelectionOutline = new Vector3(selection.X, selection.Y, selection.Z),
            WhiteLighting = scene.LightingMode && scene.ShowLightingWhiteTextureOnly ? 1.0f : 0.0f,
            RoomLightMode = !scene.LightingMode ? -1 : scene.Level.Settings.Engine.Lights.RoomLightDepth(scene.Level.Settings) switch
            {
                LightColorDepth.Gray => 2,
                LightColorDepth.Bits15 => 1,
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

        if (scene.Level != null)
        {
            EnsureAtlas(scene.Level, scene.ObjectQuality, visibleRooms);

            // The texture views draw the arrows on the faces without a texture too.
            bool keepsSteps = SectorArrowEdit.KeepsSteps(scene.Selection);

            if (_cachedArrow != (scene.SelectionArrow, keepsSteps))
                UpdateArrowTable(scene.SelectionArrow, keepsSteps, _atlas!);

            vp.Arrows = _arrows;
        }

        // Same params with a reduced RoomAlpha - bound for the hidden-room pass.
        var vpHidden = vp;
        vpHidden.Scene.RoomAlpha = 0.4f;
        unsafe
        {
            cl.UpdateBuffer(_viewCb,       0, new ReadOnlySpan<byte>(&vp,       sizeof(ViewParams)));
            cl.UpdateBuffer(_viewCbHidden, 0, new ReadOnlySpan<byte>(&vpHidden, sizeof(ViewParams)));
        }

        if (scene.Level != null)
        {
            // Warning tiles are baked into the UVs and depend on the target engine.
            float maxTexCoordSpan = scene.Level.Settings.Engine.Textures.MaxFaceSpan;

            if (_maxTexCoordSpan != maxTexCoordSpan)
            {
                _maxTexCoordSpan = maxTexCoordSpan;
                DropRoomMeshes();
            }

            UpdateSelectionMask(scene.Selection, scene.SelectedRoom, scene.DrawKind == RenderScene.RoomDrawKind.Geometry ? scene.SelectionArrow : null);

            // Bindings are persistent across pipeline switches in this RHI,
            // so we set them once up front: the room / object / skybox
            // pipelines share the same b0/t0/s0 layout (view-projection cbuf
            // + atlas texture + atlas sampler), and the room pipeline also
            // reads the selection mask.
            cl.SetPipeline(_roomPipeline);
            _scratchCbuf[0] = _viewCb;
            _scratchTex [0] = _atlas!.Texture;
            _scratchSamp[0] = scene.BilinearFilter ? _atlas.Sampler : _atlas.PointSampler;
            _scratchStorage[0] = _selectionMask;
            cl.SetBindings(new Bindings
            {
                ConstantBuffers = _scratchCbuf,
                Textures        = _scratchTex,
                Samplers        = _scratchSamp,
                StorageBuffers  = _scratchStorage,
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

            _transparentRooms.Clear();

            // Opaque room pass - Normal / AlphaTest faces, depth write on.
            foreach (Room room in visibleRooms)
            {
                // Hidden rooms are drawn faded in a dedicated pass below.
                if (scene.HideHiddenRooms && room.Properties.Hidden) continue;

                var mesh = GetOrCreateRoomMesh(room, scene);
                // The instance index enables sector overlays only in the active room.
                int firstInstance = ReferenceEquals(room, scene.SelectedRoom) ? 1 : 0;

                if (mesh.VertexCount > mesh.OpaqueVertexCount)
                    _transparentRooms.Add((mesh, firstInstance));

                if (mesh.OpaqueVertexCount == 0)
                    continue;

                _scratchVb[0] = new VertexBufferBinding(mesh.Vb, 0);
                cl.SetVertexBuffers(_scratchVb);
                cl.Draw(mesh.OpaqueVertexCount, firstInstance: firstInstance);
            }

            // Objects must establish depth and color before room faces blend over them.
            _objects?.Render(cl, visibleRooms, scene, _atlas);

            if (_transparentRooms.Count > 0)
                cl.SetPipeline(_roomTransparentPipeline);

            foreach (var (mesh, firstInstance) in _transparentRooms)
            {
                int transparentCount = mesh.VertexCount - mesh.OpaqueVertexCount;
                _scratchVb[0] = new VertexBufferBinding(mesh.Vb, 0);
                cl.SetVertexBuffers(_scratchVb);
                cl.Draw(transparentCount, 1, mesh.OpaqueVertexCount, firstInstance);
            }

            // Service objects (lights / cameras / sinks / sounds / memos / placeholders).
            // Billboards are alpha-blended + depth-tested so they read on top of
            // room floors but still hide behind walls. Volume lines for the
            // selected light / flyby use the same Z buffer.
            SpriteRenderer? gameSprites = null;

            if (scene.ShowOtherObjects && _sprites is not null && _atlas is not null && _sprites.Prepare(cl, visibleRooms, _atlas, scene))
                gameSprites = _sprites;

            ServiceObjectRenderer.SelectionOverlay selectedIcons = default;

            _visibleGhosts.Clear();

            if (scene.ShowGhostBlocks)
            {
                foreach (var room in visibleRooms)
                    _visibleGhosts.AddRange(GetGhostBlocks(room));
            }

            var ghosts = CollectionsMarshal.AsSpan(_visibleGhosts);

            // Editor overlay - room / object bounding boxes, volumes, ghost blocks,
            // flyby paths, height line. Depth-tested so it sits naturally in the
            // scene, and drawn before the service icons so that translucent
            // volumes do not tint the icons inside or behind them.
            _editorGeo?.Render(cl, visibleRooms, scene.Level, scene.ViewProjection, scene, ghosts);

            if (_services is not null && (scene.ShowServiceObjects || scene.ShowVolumeMarkers || (scene.ShowGhostMarkers && !ghosts.IsEmpty)))
                selectedIcons = _services.Render(cl, visibleRooms, scene.Level, scene.ViewProjection,
                                 scene.Camera.GetPosition(),
                                 scene.Highlighted, scene.SelectionTint,
                                 scene.ShowMoveables, scene.ShowStatics, scene.ShowImportedGeometry,
                                 scene.ShowLightMeshes, scene.UseServiceSprites,
                                 scene.ShowVolumeMarkers, scene.VolumeColor, scene.ShowServiceObjects, scene.BilinearFilter, gameSprites,
                                 scene.ShowGhostMarkers ? ghosts : default, scene.GhostBlockColor, scene.ViewportSize.Height, scene.FlybyPathSequence, _atlas);

            gameSprites?.DrawThrough(cl, 0.0f);

            // Hidden-room pass - rooms flagged hidden are drawn last and
            // faded (RoomAlpha < 1 via _viewCbHidden) instead of being
            // culled, so the user still sees their outline and contents.
            if (scene.HideHiddenRooms)
            {
                cl.SetPipeline(_roomTransparentPipeline);
                _scratchCbuf[0] = _viewCbHidden;
                _scratchTex [0] = _atlas!.Texture;
                _scratchSamp[0] = scene.BilinearFilter ? _atlas.Sampler : _atlas.PointSampler;
                _scratchStorage[0] = _selectionMask;
                cl.SetBindings(new Bindings
                {
                    ConstantBuffers = _scratchCbuf,
                    Textures        = _scratchTex,
                    Samplers        = _scratchSamp,
                    StorageBuffers  = _scratchStorage,
                });
                foreach (Room room in visibleRooms)
                {
                    if (!room.Properties.Hidden) continue;
                    var mesh = GetOrCreateRoomMesh(room, scene);
                    if (mesh.VertexCount == 0) continue;
                    _scratchVb[0] = new VertexBufferBinding(mesh.Vb, 0);
                    cl.SetVertexBuffers(_scratchVb);
                    cl.Draw(mesh.VertexCount, firstInstance: ReferenceEquals(room, scene.SelectedRoom) ? 1 : 0);
                }
            }

            // The gizmo starts its own depth layer above the scene.
            if (_gizmo != null && scene.GizmoState.HasValue)
                _gizmo.Render(cl, scene.GizmoState.Value, scene.ViewProjection);

            selectedIcons.Draw(cl);

            // Text overlay - room names, coordinates, selected-object info,
            // cardinal directions, FPS. Drawn after the gizmo so labels read
            // on top of everything else.
            if (_text is not null && labels is { Count: > 0 })
                _text.Render(cl, labels, Matrix4x4.Identity, scene.ViewportSize.Width, scene.ViewportSize.Height);

        }

    }

    internal bool TryPickSprite(SpriteInstance sprite, in BillboardProjection projection, Ray ray, Vector3 camera, out float distance)
    {
        distance = 0.0f;
        return _atlas is not null && _sprites is not null && _sprites.TryPick(sprite, _atlas, projection, ray, camera, out distance);
    }

    // A sprite without a picture is shown as a service object. One that lost its picture after the last frame still shows it.
    internal bool ShowsPicture(SpriteInstance sprite)
        => _sprites?.IsDisplayed(sprite) == true || _atlas?.HasPicture(sprite) == true;

    private void EnsureAtlas(Level level, ObjectTextureQuality quality, ReadOnlySpan<Room> visibleRooms)
    {
        try
        {
            UpdateAtlas(level, quality, visibleRooms);
        }
        catch (InsufficientMemoryException exception) when (!_safeMode)
        {
            s_logger.Warn(exception, "Insufficient device memory for the level atlas. Retrying in safe mode.");
            _safeMode = true;
            UpdateAtlas(level, quality, visibleRooms);
        }
    }

    private void UpdateAtlas(Level level, ObjectTextureQuality quality, ReadOnlySpan<Room> visibleRooms)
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

        _cachedArrow = null;
        // Safe mode caps the resident BGRA atlas at 128 MiB.
        _atlas = _safeMode
            ? new TextureAtlas(_device, level, atlasSize: 2048, quality: quality, maxLayers: 8)
            : new TextureAtlas(_device, level, quality: quality);
        _atlasQuality = quality;
        _atlasLevel = level;
        // Mesh UVs depend on the atlas layout, so previously cached meshes
        // (built against the OLD atlas) become invalid the moment we swap.
        DropRoomMeshes();
    }

    // A rectangle of whole sectors needs no mask: the shader tests the bounds alone.
    private static bool IsMasked(SectorRegion selection)
        => !selection.IsWholeRectangle || selection.HasHalves;

    // The buffer keeps the last mask until a selection that needs another one replaces it.
    private void UpdateSelectionMask(SectorRegion selection, Room? room, ArrowType? geometryArrow)
    {
        if (!IsMasked(selection))
            return;

        // Only halves read the arrow.
        if (_selectionMaskRegion == selection && ReferenceEquals(_selectionMaskRoom, room) && (_selectionMaskArrow == geometryArrow || !selection.HasHalves))
            return;

        _device.Destroy(_selectionMask);
        _selectionMask = CreateSelectionMask(SelectionMask.Pack(selection, room, geometryArrow));
        _selectionMaskRegion = selection;
        _selectionMaskRoom = room;
        _selectionMaskArrow = geometryArrow;
    }

    private BufferHandle CreateSelectionMask(uint[] words)
    {
        var bytes = MemoryMarshal.AsBytes(words.AsSpan());
        return _device.CreateBuffer(
            new BufferDesc(
                sizeBytes:       bytes.Length,
                usage:           BufferUsage.StructuredReadOnly,
                bindFlags:       BufferBindFlags.Structured,
                structureStride: sizeof(uint),
                debugName:       "SelectionMask"),
            bytes);
    }

    /// <summary>How the selection arrow of a half of a split floor or ceiling fills the half: <see cref="SplitArrowFit.Unstretched"/> by default. Only tests change it, to compare the two.</summary>
    internal SplitArrowFit SplitArrowFit
    {
        get => _splitArrowFit;
        set
        {
            _splitArrowFit = value;
            _cachedArrow = null;
        }
    }

    // The tile of a face: a horizontal face of a split surface has one per half, a sector of another shape shares the one of the whole face.
    private static int ArrowIndex(Sector sector, SectorFace face)
    {
        var direction = face.GetDirection();

        if (direction != Direction.None)
        {
            DiagonalSplit wallSplit = sector.Floor.DiagonalSplit;

            // The reverse face of a step whose halves cross looks the way that the wall of the step turned round does.
            if (face.IsReverseDiagonal() && wallSplit != DiagonalSplit.None)
                wallSplit = wallSplit.GetOpposite();

            return ArrowIndex(direction, face.GetFaceType(), wallSplit);
        }

        bool ceiling = face is SectorFace.Ceiling or SectorFace.Ceiling_Triangle2;
        var split = ceiling ? sector.Ceiling.DiagonalSplit : sector.Floor.DiagonalSplit;

        if (split == DiagonalSplit.None)
            return 0;

        return SplitHalfArrowIndex(ceiling, split, split.GetHalfOf(face), sector.Type == SectorType.Wall);
    }

    private static int ArrowIndex(Direction direction, SectorFaceType type, DiagonalSplit split)
    {
        if (direction == Direction.None)
            return 0;

        int group = direction == Direction.Diagonal ? 4 + (int)split : (int)direction - 1;
        return 1 + group * 3 + (int)type;
    }

    private static int SplitHalfArrowIndex(bool ceiling, DiagonalSplit split, SurfaceHalf half, bool isWall)
        // The shader reads bit 1 of the tile as "the main half" (RoomGeometry.hlsl, FaceShowsPart), so the bit does not follow the order of SurfaceHalf.
        => SplitHalfArrowStart + (((ceiling ? 4 : 0) + (int)split - 1) * 2 + (half == SurfaceHalf.Main ? 1 : 0)) * 2 + (isWall ? 1 : 0);

    private void UpdateArrowTable(ArrowType arrow, bool keepsSteps, TextureAtlas atlas)
    {
        SetTile(ArrowIndex(Direction.None, default, default), SectorTextureDefault.GetSelectionTexture(arrow, Direction.None, default, default), 0u);

        for (var type = SectorFaceType.Floor; type <= SectorFaceType.Wall; type++)
        {
            for (var direction = Direction.PositiveZ; direction <= Direction.NegativeX; direction++)
                SetTile(ArrowIndex(direction, type, default), SectorTextureDefault.GetSelectionTexture(arrow, direction, type, default), 0u);

            for (var split = DiagonalSplit.None; split <= DiagonalSplit.XnZn; split++)
                SetTile(ArrowIndex(Direction.Diagonal, type, split), SectorTextureDefault.GetSelectionTexture(arrow, Direction.Diagonal, type, split), 0u);
        }

        foreach (bool ceiling in (ReadOnlySpan<bool>)[false, true])
        {
            for (var split = DiagonalSplit.XnZp; split <= DiagonalSplit.XnZn; split++)
            {
                for (var half = SurfaceHalf.Main; half <= SurfaceHalf.Step; half++)
                {
                    // The shader reads the tile of a face to find its half and whether it is a wall.
                    foreach (bool isWall in (ReadOnlySpan<bool>)[false, true])
                    {
                        bool keepsStep = keepsSteps && !isWall;
                        SetTile(SplitHalfArrowIndex(ceiling, split, half, isWall), SplitArrowPictures.Get(arrow, split, half, keepsStep), SplitHalfFitFlags(arrow, split, half, keepsStep));
                    }
                }
            }
        }

        _cachedArrow = (arrow, keepsSteps);

        void SetTile(int index, SectorTexture texture, uint fitFlags)
        {
            var (layer, start) = atlas.GetSectorOverlayUv(texture, Vector2.Zero);
            var (_, end) = atlas.GetSectorOverlayUv(texture, Vector2.One);

            // The plain selection colour needs no fitting.
            uint flags = texture == SectorTexture.None ? 0u : 1u | fitFlags;
            _arrows[index] = new ArrowTile(Pack(start), Pack(end), (uint)layer, flags);
        }

        static uint Pack(Vector2 uv) => PackUNorm16(uv.X) | ((uint)PackUNorm16(uv.Y) << 16);
    }

    // The fit flags of the tile of a half (see ArrowTile).
    private uint SplitHalfFitFlags(ArrowType arrow, DiagonalSplit split, SurfaceHalf half, bool keepsStep)
    {
        if (_splitArrowFit == SplitArrowFit.Unstretched)
        {
            Rectangle2 square = SplitArrowPictures.GetSquare(arrow, split, half, keepsStep);
            return (2u << 1) | (PackSquarePart(square.Start.X) << 5) | (PackSquarePart(square.Start.Y) << 13) | (PackSquarePart(square.End.X - square.Start.X) << 21);
        }

        var corner = split.GetOwnCorner(half);
        return (1u << 1) | (corner is SectorEdge.XpZp or SectorEdge.XpZn ? 8u : 0u) | (corner is SectorEdge.XpZn or SectorEdge.XnZn ? 16u : 0u);

        static uint PackSquarePart(float part) => (uint)MathF.Round(Math.Clamp(part, 0.0f, 1.0f) * 255.0f);
    }

    private RoomMesh GetOrCreateRoomMesh(Room room, in RenderScene scene)
    {
        var key = new RoomMeshKey(room, scene.DrawKind);

        if (_roomMeshes.TryGetValue(key, out var existing))
            return existing;

        _sectorTextures.ColoringInfo = scene.ColoringInfo;
        _sectorTextures.DrawIllegalSlopes = scene.ShowIllegalSlopes;
        _sectorTextures.DrawSeamCracks = scene.ShowSeamCracks;
        _sectorTextures.DrawSlideDirections = scene.ShowSlideDirections;
        _sectorTextures.ProbeAttributesThroughPortals = scene.ProbeAttributesThroughPortals;

        var mesh = BuildRoomMesh(room, _getSectorTexture, scene.DrawKind);
        _roomMeshes[key] = mesh;
        return mesh;
    }

    // Keep references so edits to heights and handles are visible without rebuilding the list.
    internal ReadOnlySpan<GhostBlockInstance> GetGhostBlocks(Room room)
    {
        if (_roomGhosts.TryGetValue(room, out var cached))
            return cached;

        List<GhostBlockInstance>? ghosts = null;

        foreach (var sector in room.Sectors)
        {
            if (sector.GhostBlock is { } ghost)
                (ghosts ??= []).Add(ghost);
        }

        cached = ghosts?.ToArray() ?? [];
        _roomGhosts.Add(room, cached);
        return cached;
    }

    internal void InvalidateGhostBlocks(Room room) => _roomGhosts.Remove(room);

    private void DropRoomMeshes()
    {
        foreach (var m in _roomMeshes.Values)
            _device.Destroy(m.Vb);
        _roomMeshes.Clear();
        _roomGhosts.Clear();
        _visibleGhosts.Clear();
    }

    /// <summary>
    /// Invalidate every cached mesh for the given room across all modes
    /// (RoomGeometryChanged / selection-rect changes touch every kind).
    /// </summary>
    public void InvalidateRoom(Room room)
    {
        InvalidateGhostBlocks(room);
        _atlas?.InvalidateRoom(room);
        InvalidateRoomMesh(room);
    }

    /// <summary>Refreshes the textured views after a repaint. The geometry view draws no texture and no back faces, so its mesh stays.</summary>
    internal void InvalidateRoomTextures(Room room)
    {
        _atlas?.InvalidateRoom(room);
        InvalidateRoomMesh(room, RenderScene.RoomDrawKind.Texturing);
        InvalidateRoomMesh(room, RenderScene.RoomDrawKind.Lighting);
    }

    // The geometry view, and the untextured faces of the texture views, bake the color scheme and sector overlays into vertices.
    internal void InvalidateSectorColors()
    {
        foreach (var (key, mesh) in _roomMeshes)
        {
            if (!mesh.SectorColored)
                continue;

            _roomMeshes.Remove(key);
            _device.Destroy(mesh.Vb);
        }
    }

    /// <summary>Refreshes baked colors and sector overlays without rescanning the texture regions.</summary>
    internal void InvalidateRoomMesh(Room room)
    {
        if (ReferenceEquals(room, _selectionMaskRoom))
            _selectionMaskRegion = null;

        InvalidateRoomMesh(room, RenderScene.RoomDrawKind.Geometry);
        InvalidateRoomMesh(room, RenderScene.RoomDrawKind.Texturing);
        InvalidateRoomMesh(room, RenderScene.RoomDrawKind.Lighting);
    }

    /// <summary>Only the lighting mesh stores the baked vertex colors.</summary>
    internal void InvalidateRoomLighting(Room room) => InvalidateRoomMesh(room, RenderScene.RoomDrawKind.Lighting);

    private void InvalidateRoomMesh(Room room, RenderScene.RoomDrawKind kind)
    {
        if (_roomMeshes.Remove(new RoomMeshKey(room, kind), out var mesh))
            _device.Destroy(mesh.Vb);
    }

    /// <summary>Drop all cached room meshes and the atlas (call on LevelChanged).</summary>
    public void InvalidateAllRooms()
    {
        _sprites?.ClearDisplayedSprites();
        DropRoomMeshes();
        _atlas?.Dispose();
        _atlas = null;
        _atlasLevel = null;
        _objects?.InvalidateAll();
    }

    private RoomMesh BuildRoomMesh(Room room, SectorTextureGetDelegate sectorTextureGet, RenderScene.RoomDrawKind kind)
    {
        var geom = room.RoomGeometry;
        int triCount = geom.VertexPositions.Count / 3;

        if (triCount == 0 || _atlas is null)
            return new RoomMesh(default, 0, 0, false);

        bool textured = kind != RenderScene.RoomDrawKind.Geometry;

        // Reserve both draw ranges in one upload, preserving triangle order in each.
        int opaqueCount = 0;
        int transparentCount = 0;
        bool sectorColored = !textured;

        for (int i = 0; i < triCount; i++)
        {
            var texture = geom.TriangleTextureAreas[i];

            int count = DrawsBackFace(texture, textured) ? 6 : 3;

            sectorColored |= texture.Texture is null;

            if (IsTransparent(texture, textured))
                transparentCount += count;
            else
                opaqueCount += count;
        }

        int vertexCount = opaqueCount + transparentCount;

        if (vertexCount == 0)
            return new RoomMesh(default, 0, 0, false);

        var buffer = ArrayPool<RoomVertex>.Shared.Rent(vertexCount);

        try
        {
            var vertices = buffer.AsSpan(0, vertexCount);
            FillRoomVertices(room, sectorTextureGet, kind, _atlas, vertices, opaqueCount);

            var bytes = MemoryMarshal.AsBytes(vertices);
            var vb = _device.CreateBuffer(
                new BufferDesc(
                    sizeBytes: bytes.Length,
                    usage: BufferUsage.Immutable,
                    bindFlags: BufferBindFlags.Vertex,
                    debugName: "Room:" + (room.Name ?? "?")),
                bytes);
            return new RoomMesh(vb, vertexCount, opaqueCount, sectorColored);
        }
        finally
        {
            ArrayPool<RoomVertex>.Shared.Return(buffer);
        }
    }

    // Double-sided is a texture attribute, so the untextured geometry view shows only the front of every face.
    private static bool DrawsBackFace(in TextureArea texture, bool textured)
        => textured && texture.DoubleSided;

    // Faces without a texture draw in the opaque range, which writes depth for their grid outline.
    private static bool IsTransparent(in TextureArea texture, bool textured)
        => textured && !texture.TextureIsInvisible && texture.BlendMode >= BlendMode.Additive;

    private void FillRoomVertices(Room room, SectorTextureGetDelegate sectorTextureGet, RenderScene.RoomDrawKind kind,
        TextureAtlas atlas, Span<RoomVertex> verts, int opaqueCount)
    {
        var geom = room.RoomGeometry;
        int triCount = geom.VertexPositions.Count / 3;
        bool textured = kind != RenderScene.RoomDrawKind.Geometry;
        bool lighting = kind == RenderScene.RoomDrawKind.Lighting;
        bool waterTinted = room.Properties.Type == RoomType.Water;

        // Preserve the extended lighting range in the same packed vertex format.
        float colorScale = lighting ? 128.0f : 255.0f;

        int nextOpaque = 0;
        int nextTransparent = opaqueCount;
        SectorTextureResult faceTexture = default;
        Vector3 wp = room.WorldPos;

        for (int i = 0; i < triCount; i++)
        {
            var ta = geom.TriangleTextureAreas[i];

            SectorFaceIdentity faceId = geom.TriangleSectorInfo[i];
            Vector2 eu0 = geom.VertexEditorUVs[i * 3 + 0];
            Vector2 eu1 = geom.VertexEditorUVs[i * 3 + 1];
            Vector2 eu2 = geom.VertexEditorUVs[i * 3 + 2];

            Vector3 c0, c1, c2;
            Vector2 uv0, uv1, uv2;
            uint    layer = (uint)atlas.WhitePixelLayer;
            uint alphaByte;
            float scale = colorScale;

            if (textured && !ta.TextureIsInvisible)
            {
                // The high bits name the half that the face draws, for a selection of halves (SelectionMask.FaceHalfCode).
                alphaByte = Math.Min((uint)ta.BlendMode, 15u) | (SelectionMask.FaceHalfCode(room.Sectors[faceId.Position.X, faceId.Position.Y], faceId.Face) << 4);

                if (ta.TextureIsUnavailable)
                {
                    (int ul, Vector2 u0) = atlas.GetUnavailableUv(eu0);
                    (_,     Vector2 u1) = atlas.GetUnavailableUv(eu1);
                    (_,     Vector2 u2) = atlas.GetUnavailableUv(eu2);
                    uv0 = u0; uv1 = u1; uv2 = u2;
                    layer = (uint)ul;
                }
                else if (ta.AreTriangleCoordsOutOfBounds(_maxTexCoordSpan) ||
                         (!ta.ParentArea.IsZero && !ta.ParentArea.Intersects(ta.GetRect())))
                {
                    (int ol, Vector2 o0) = atlas.GetOutOfBoundsUv(eu0);
                    (_,     Vector2 o1) = atlas.GetOutOfBoundsUv(eu1);
                    (_,     Vector2 o2) = atlas.GetOutOfBoundsUv(eu2);
                    uv0 = o0; uv1 = o1; uv2 = o2;
                    layer = (uint)ol;
                }
                else
                {
                    var mapper = atlas.MapFace(ta.Texture, ta.TexCoord0, ta.TexCoord1, ta.TexCoord2);
                    uv0 = mapper.Map(ta.TexCoord0);
                    uv1 = mapper.Map(ta.TexCoord1);
                    uv2 = mapper.Map(ta.TexCoord2);
                    layer = (uint)mapper.Layer;
                }

                if (lighting)
                {
                    c0 = geom.VertexColors[i * 3 + 0];
                    c1 = geom.VertexColors[i * 3 + 1];
                    c2 = geom.VertexColors[i * 3 + 2];
                }
                else
                {
                    c0 = c1 = c2 = Vector3.One;
                }
            }
            else
            {
                // A quad contributes two adjacent triangles with identical sector attributes.
                if (i == 0 || !faceId.Equals(geom.TriangleSectorInfo[i - 1]))
                    faceTexture = sectorTextureGet(room, faceId.Position.X, faceId.Position.Y, faceId.Face);

                var res = faceTexture;
                alphaByte = ((uint)ArrowIndex(room.Sectors[faceId.Position.X, faceId.Position.Y], faceId.Face) << 2) | (res.Dimmed ? 2u : 0u);
                scale = 255.0f;

                var color = res.SectorTexture == SectorTexture.None ? res.Color : res.Overlay;
                var sectorColor = new Vector3(color.X, color.Y, color.Z);

                if (waterTinted)
                    sectorColor = Vector3.Lerp(sectorColor, s_waterSectorColor, WaterSectorBlend);

                c0 = c1 = c2 = sectorColor * (res.Dimmed ? 0.7f : 1.0f);

                if (res.SectorTexture != SectorTexture.None)
                {
                    var (ovLayer, ov0) = atlas.GetSectorOverlayUv(res.SectorTexture, Vector2.Abs(eu0));
                    var (_,       ov1) = atlas.GetSectorOverlayUv(res.SectorTexture, Vector2.Abs(eu1));
                    var (_,       ov2) = atlas.GetSectorOverlayUv(res.SectorTexture, Vector2.Abs(eu2));
                    uv0 = ov0; uv1 = ov1; uv2 = ov2;
                    layer   = (uint)ovLayer;
                    alphaByte |= 1u;
                }
                else
                {
                    uv0 = uv1 = uv2 = atlas.WhitePixelUv;
                }
            }

            // Keep the 28-byte vertex layout. Each face carries its sector even on shared edges.
            layer |= (uint)faceId.Position.X << 8 | (uint)faceId.Position.Y << 20;

            if (textured && !ta.TextureIsInvisible)
                layer |= waterTinted ? TextureFaceBit | WaterFaceBit : TextureFaceBit;
            else if (textured && ta.Texture is not null)
                layer |= InvisibleFaceBit;

            ref int next = ref (IsTransparent(ta, textured) ? ref nextTransparent : ref nextOpaque);
            verts[next++] = new RoomVertex
            {
                Position   = geom.VertexPositions[i * 3 + 0] + wp,
                ColorRgba8 = PackColor(c0, alphaByte, scale),
                UvU        = PackUNorm16(uv0.X),
                UvV        = PackUNorm16(uv0.Y),
                GridUvU    = (Half)eu0.X,
                GridUvV    = (Half)eu0.Y,
                Layer      = layer,
            };
            verts[next++] = new RoomVertex
            {
                Position   = geom.VertexPositions[i * 3 + 1] + wp,
                ColorRgba8 = PackColor(c1, alphaByte, scale),
                UvU        = PackUNorm16(uv1.X),
                UvV        = PackUNorm16(uv1.Y),
                GridUvU    = (Half)eu1.X,
                GridUvV    = (Half)eu1.Y,
                Layer      = layer,
            };
            verts[next++] = new RoomVertex
            {
                Position   = geom.VertexPositions[i * 3 + 2] + wp,
                ColorRgba8 = PackColor(c2, alphaByte, scale),
                UvU        = PackUNorm16(uv2.X),
                UvV        = PackUNorm16(uv2.Y),
                GridUvU    = (Half)eu2.X,
                GridUvV    = (Half)eu2.Y,
                Layer      = layer,
            };

            // Reverse the winding without changing the UVs or switching culling pipelines.
            if (DrawsBackFace(ta, textured))
            {
                verts[next] = verts[next - 1];
                verts[next + 1] = verts[next - 2];
                verts[next + 2] = verts[next - 3];
                next += 3;
            }
        }

        Debug.Assert(nextOpaque == opaqueCount && nextTransparent == verts.Length);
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
        if (_selectionMask.IsValid)            _device.Destroy(_selectionMask);
        if (_roomPipeline.IsValid)             _device.Destroy(_roomPipeline);
        if (_roomTransparentPipeline.IsValid)  _device.Destroy(_roomTransparentPipeline);
    }
}
