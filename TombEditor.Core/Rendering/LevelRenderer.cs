using NLog;
using System;
using System.Buffers;
using System.Collections.Generic;
using System.Diagnostics;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using TombEditor.Rendering.DirectionMarks;
using TombEditor.Rendering.Emitters;
using TombEditor.SectorEditing;
using TombLib;
using TombLib.Graphics;
using TombLib.LevelData;
using TombLib.LevelData.AddedFaces;
using TombLib.LevelData.Compilers.Lighting;
using TombLib.LevelData.Compilers.TexturePacking.Preview;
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
    // Same view params for the objects whose faces the fog treats differently, made when there is fog.
    private BufferHandle            _viewCbAdditive;
    private BufferHandle            _viewCbLight;
    private BufferHandle            _viewCbAdditiveLight;
    private readonly Action<ICommandList, FogFaceKind> _bindFogFaces;
    private bool                    _bilinear;
    private TextureAtlas?           _atlas;
    private Level?                  _atlasLevel;
    private ObjectTextureQuality _atlasQuality;
    // Each draw kind bakes different vertex colors. White lighting shares the textured lighting mesh.
    private readonly Dictionary<RoomMeshKey, RoomMesh> _roomMeshes = new();
    // While the textures are animated, the faces that move lie in meshes of their own and the meshes above are without them.
    private readonly Dictionary<RoomMeshKey, AnimatedRoomMesh> _animatedMeshes = [];
    private readonly Frustum _animationFrustum = new();
    private RoomAnimations? _animations;
    private readonly SectorTextureDefault _sectorTextures = new() { HideHiddenRooms = false };
    private readonly SectorTextureGetDelegate _getSectorTexture;
    private float _maxTexCoordSpan;
    // The light of the rooms as the compiler blends it at portals, in the lighting view.
    private PortalLight? _portalLight;

    private readonly record struct RoomMeshKey(Room Room, RenderScene.RoomDrawKind Kind);
    // Moveables / statics / imported geometry pass.
    private ObjectRenderer?                     _objects;
    // Service objects (lights, cameras, sinks, sound sources, memos, placeholders).
    private ServiceObjectRenderer?              _services;
    // Gizmo overlay (translate / rotate / scale handles for the selected object).
    private TombLib.Rendering.Preview.GizmoRenderer? _gizmo;
    // Text overlay (room names, coordinates, object labels, cardinal directions, FPS).
    private TextRenderer?                       _text;
    private CrosshairRenderer?                  _crosshair;
    // TR1 / TR2 sprite-instance pass (no-op on higher engines).
    private SpriteRenderer?                     _sprites;
    private EmitterRenderer?                    _emitters;
    // Editor wireframe overlay (room / object bounding boxes, volumes, ghost
    // blocks, flyby paths, the selected object's height line).
    private readonly Dictionary<Room, GhostBlockInstance[]> _roomGhosts = [];
    private readonly List<GhostBlockInstance> _visibleGhosts = [];
    private EditorGeometryRenderer?             _editorGeo;
    private EnemyReachRenderer?                 _enemyReach;
    private DirectionMarkRenderer?              _directionMarks;
    private TriggerLinkRenderer?                _triggerLinks;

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

    // The sector of a face that shows no selection.
    private const uint NoSector = 0xFFFFFF00u;

    // Both face bits together: the face only adds light to the one that it repeats.
    private const uint AddedLightBits = TextureFaceBit | InvisibleFaceBit;

    // The blend mode of a face that adds its light without its texture.
    private const uint PlainLight = 15u;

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

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    private struct ViewParams
    {
        // The size of what a picture without fog needs. The shaders read the bulbs only when the head of the block says that there are some.
        public static readonly int SizeWithoutFog = Unsafe.SizeOf<ViewParams>() - Unsafe.SizeOf<SceneFogBlock.BulbTable>();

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
        public float MaxRoomLight;
        public Vector2 Padding;
        public SceneFogBlock Fog;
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
    internal struct RoomVertex
    {
        public Vector3 Position;     // 0..12
        public uint    ColorRgba8;   // 12..16 (R8G8B8A8_UNorm)
        public ushort  UvU;          // 16..18 (R16G16_UNorm, atlas)
        public ushort  UvV;          // 18..20
        public Half    GridUvU;      // 20..22 (R16G16_Float)
        public Half    GridUvV;      // 22..24
        public uint    Layer;        // 24..28 (R32_UInt)

        // Whether the face only adds the light above 1.0 to the face before it (AddLight).
        public readonly bool OnlyAddsLight
            => (Layer & AddedLightBits) == AddedLightBits;

        // The layer of the atlas has the low bits of its byte to itself, below InvisibleFaceBit and TextureFaceBit.
        public void SetTexture(Vector2 uv, int layer)
        {
            UvU = PackUNorm16(uv.X);
            UvV = PackUNorm16(uv.Y);
            Layer = (Layer & ~(InvisibleFaceBit - 1u)) | (uint)layer;
        }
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
    // The faces lie in the order of FacePass, and each End is the vertex after the last one of its pass.
    internal readonly record struct RoomMesh(BufferHandle Vb, int SectorEnd, int SolidEnd, int CutoutEnd, int VertexCount, bool SectorColored);

    // How a face is drawn: in its sector color, with a solid texture, with a texture that has see-through
    // pixels but still writes depth, or blended over everything behind it.
    internal enum FacePass { Sector, Solid, Cutout, Blended }

    private const int FacePassCount = 4;

    private readonly List<(RoomMesh Mesh, int FirstInstance)> _drawnRooms = [];

    /// <summary>
    /// Gets a value indicating whether each frame waits until the light of all objects is made, for a picture that is drawn once. Otherwise <see cref="HasUnfinishedLight"/> tells when
    /// another frame is needed.
    /// </summary>
    public bool FinishesObjectLight { get; init; }

    /// <summary>Gets a value indicating whether an object of the last frame still has the light from before a change, so another frame should follow.</summary>
    public bool HasUnfinishedLight => _objects?.HasUnfinishedLight == true;

    public LevelRenderer(IRhiDevice device, WadSceneGeometry geometry, bool safeMode = false)
    {
        _device = device;
        _safeMode = safeMode;
        _getSectorTexture = _sectorTextures.Get;
        _bindFogFaces = BindFogFaces;
        HiddenModels = new HiddenModels(geometry);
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

        _viewCb = CreateViewBuffer("RoomViewParams");
        _viewCbHidden = CreateViewBuffer("RoomViewParamsHidden");

        _selectionMask = CreateSelectionMask([0u]);

        _objects   = new ObjectRenderer(_device, geometry);
        _services  = new ServiceObjectRenderer(_device);
        _gizmo     = new TombLib.Rendering.Preview.GizmoRenderer(_device);
        _text      = new TextRenderer(_device);
        _crosshair = new CrosshairRenderer(_device);
        _sprites   = new SpriteRenderer(_device);
        _emitters  = new EmitterRenderer(_device);
        _editorGeo = new EditorGeometryRenderer(_device, _sectorTextures.SeamCracks);
        _enemyReach = new EnemyReachRenderer(_device);
        _directionMarks = new DirectionMarkRenderer(_device, geometry);
    }

    private BufferHandle CreateViewBuffer(string name)
        => _device.CreateBuffer(
            new BufferDesc(
                sizeBytes: Unsafe.SizeOf<ViewParams>(),
                usage:     BufferUsage.DynamicUniform,
                bindFlags: BufferBindFlags.Constant,
                debugName: name),
            ReadOnlySpan<byte>.Empty);

    /// <summary>
    /// Gets the time (<see cref="RenderScene.AnimationTime"/>) at which an animated texture, a flame or smoke of the last frame shows another picture, or <see langword="null"/> when nothing of the frame moves.
    /// </summary>
    public TimeSpan? NextAnimationChange { get; private set; }

    /// <summary>Gets the emitters whose model the last frame left out for their effect.</summary>
    internal HiddenModels HiddenModels { get; }

    /// <summary>Draws a frame of the level.</summary>
    /// <param name="cl">The commands of the frame.</param>
    /// <param name="scene">The scene.</param>
    /// <param name="visibleRooms">The rooms that the camera sees, the farthest one first.</param>
    /// <param name="shownRooms">The rooms that the settings of the view show, whether the camera sees them or not. Without them, the particle effects of the visible rooms alone are drawn.</param>
    public void RenderFrame(ICommandList cl, in RenderScene scene, ReadOnlySpan<Room> visibleRooms, ReadOnlySpan<Room> shownRooms = default)
    {
        NextAnimationChange = null;
        _sprites?.ClearDisplayedSprites();
        HiddenModels.StartFrame();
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
            },
            MaxRoomLight = scene.LightingMode ? BrightRoomLight.GetLimitOfShader(scene.Level.Settings.Engine) : 0.0f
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
            PrepareAnimations(scene, visibleRooms);

            // The atlas must have all its pictures before the first face is drawn with it.
            if (scene.ShowParticleEffects)
                _emitters?.Prepare(scene.Level.Settings, _atlas!);

            // The texture views draw the arrows on the faces without a texture too.
            bool keepsSteps = SectorArrowEdit.KeepsSteps(scene.Selection);

            if (_cachedArrow != (scene.SelectionArrow, keepsSteps))
                UpdateArrowTable(scene.SelectionArrow, keepsSteps, _atlas!);

            vp.Arrows = _arrows;
        }

        if (scene.Fog is { } fog)
            vp.Fog = SceneFogBlock.From(fog, scene.Camera.GetPosition());

        // Same params with a reduced RoomAlpha - bound for the hidden-room pass.
        var vpHidden = vp;
        vpHidden.Scene.RoomAlpha = 0.4f;
        int size = scene.Fog is null ? ViewParams.SizeWithoutFog : Unsafe.SizeOf<ViewParams>();
        UpdateView(cl, _viewCb, ref vp, size);
        UpdateView(cl, _viewCbHidden, ref vpHidden, size);
        _bilinear = scene.BilinearFilter;

        if (scene.Fog is not null)
            UpdateFogFaces(cl, vp);

        if (scene.Level != null)
        {
            // Warning tiles are baked into the UVs and depend on the target engine.
            float maxTexCoordSpan = scene.Level.Settings.Engine.Textures.MaxFaceSpan;

            if (_maxTexCoordSpan != maxTexCoordSpan)
            {
                _maxTexCoordSpan = maxTexCoordSpan;
                DropRoomMeshes();
            }

            if (scene.DrawKind == RenderScene.RoomDrawKind.Lighting)
                UpdatePortalLight(scene.Level, visibleRooms);

            UpdateSelectionMask(scene.Selection, scene.SelectedRoom, scene.DrawKind == RenderScene.RoomDrawKind.Geometry ? scene.SelectionArrow : null);

            // Bindings are persistent across pipeline switches in this RHI,
            // so we set them once up front: the room / object / skybox
            // pipelines share the same b0/t0/s0 layout (view-projection cbuf
            // + atlas texture + atlas sampler), and the room pipeline also
            // reads the selection mask.
            cl.SetPipeline(_roomPipeline);
            _scratchCbuf[0] = _viewCb;
            _scratchTex [0] = _atlas!.Texture;
            _scratchStorage[0] = _selectionMask;
            BindRooms(cl, scene.BilinearFilter);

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

            _drawnRooms.Clear();

            foreach (Room room in visibleRooms)
            {
                // Hidden rooms are drawn faded in a dedicated pass below.
                if (scene.HideHiddenRooms && room.Properties.Hidden)
                    continue;

                // The instance index enables sector overlays only in the active room.
                int firstInstance = ReferenceEquals(room, scene.SelectedRoom) ? 1 : 0;
                _drawnRooms.Add((GetOrCreateRoomMesh(room, scene), firstInstance));
                AddAnimatedFaces(cl, room, scene, firstInstance);
            }

            DrawSectorAndSolidFaces(cl, scene.BilinearFilter);

            // The filtered edge of a see-through pixel blends with what is drawn already, and its depth
            // hides what comes later. All solid faces have to be there first, or the horizon shows.
            foreach (var (mesh, firstInstance) in _drawnRooms)
                DrawRoom(cl, mesh, mesh.SolidEnd, mesh.CutoutEnd, firstInstance);

            _emitters?.Find(scene, shownRooms.IsEmpty ? visibleRooms : shownRooms, HiddenModels);

            // Objects must establish depth and color before room faces blend over them.
            _objects?.Render(cl, visibleRooms, scene, _atlas, FinishesObjectLight, scene.Fog is null ? null : _bindFogFaces, HiddenModels);

            if (_drawnRooms.Exists(room => room.Mesh.VertexCount > room.Mesh.CutoutEnd))
                cl.SetPipeline(_roomTransparentPipeline);

            foreach (var (mesh, firstInstance) in _drawnRooms)
                DrawRoom(cl, mesh, mesh.CutoutEnd, mesh.VertexCount, firstInstance);

            // It lies on the floor, and a flame in front of it has to keep its light.
            _enemyReach?.Render(cl, scene, visibleRooms);
            _directionMarks?.Render(cl, scene, visibleRooms);

            // The solid faces hide what is behind them, and the see-through faces in front of a flame get brighter as if it were nearer.
            if (_emitters is not null)
                SetNextAnimationChange(_emitters.Draw(cl, scene, _atlas!));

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
            _editorGeo?.Render(cl, visibleRooms, scene.Level, scene.ViewProjection, scene, ghosts, HiddenModels);

            if (_services is not null && (scene.ShowServiceObjects || scene.ShowVolumeMarkers || (scene.ShowGhostMarkers && !ghosts.IsEmpty)))
                selectedIcons = _services.Render(cl, visibleRooms, scene.Level, scene.ViewProjection,
                                 scene.Camera.GetPosition(),
                                 scene.Highlighted, scene.SelectionTint,
                                 scene.ShowMoveables, scene.ShowStatics, scene.ShowImportedGeometry,
                                 scene.ShowLightMeshes, scene.UseServiceSprites,
                                 scene.ShowVolumeMarkers, scene.VolumeColor, scene.ShowServiceObjects, gameSprites,
                                 scene.ShowGhostMarkers ? ghosts : default, scene.GhostBlockColor, scene.ViewportSize.Height, scene.FlybyPathSequence, _atlas, scene.SelectedVolumeIconSize);

            gameSprites?.DrawThrough(cl, 0.0f);

            // Hidden-room pass - rooms flagged hidden are drawn last and
            // faded (RoomAlpha < 1 via _viewCbHidden) instead of being
            // culled, so the user still sees their outline and contents.
            if (scene.HideHiddenRooms)
            {
                cl.SetPipeline(_roomTransparentPipeline);
                _scratchCbuf[0] = _viewCbHidden;
                _scratchTex [0] = _atlas!.Texture;
                _scratchStorage[0] = _selectionMask;
                BindRooms(cl, scene.BilinearFilter);
                _drawnRooms.Clear();

                foreach (Room room in visibleRooms)
                {
                    if (room.Properties.Hidden)
                        _drawnRooms.Add((GetOrCreateRoomMesh(room, scene), ReferenceEquals(room, scene.SelectedRoom) ? 1 : 0));
                }

                DrawSectorAndSolidFaces(cl, scene.BilinearFilter);

                foreach (var (mesh, firstInstance) in _drawnRooms)
                    DrawRoom(cl, mesh, mesh.SolidEnd, mesh.VertexCount, firstInstance);
            }

            if (scene.TriggerLinks is { Count: > 0 })
                (_triggerLinks ??= new TriggerLinkRenderer(_device)).Render(cl, scene);

            selectedIcons.DrawBelowGizmo(cl);

            // The gizmo starts its own depth layer above the scene.
            if (_gizmo != null && scene.GizmoState.HasValue)
                _gizmo.Render(cl, scene.GizmoState.Value, scene.ViewProjection);

            selectedIcons.Draw(cl);

            // Text overlay - room names, coordinates, selected-object info,
            // cardinal directions, FPS. Drawn after the gizmo so labels read
            // on top of everything else.
            if (_text is not null && labels is { Count: > 0 })
                _text.Render(cl, labels, Matrix4x4.Identity, scene.ViewportSize.Width, scene.ViewportSize.Height);

            if (scene.CrosshairScale > 0.0f)
                _crosshair?.Render(cl, scene.ViewportSize, scene.CrosshairScale);
        }

    }

    private static void UpdateView(ICommandList cl, BufferHandle buffer, ref ViewParams view, int size)
        => cl.UpdateBuffer(buffer, 0, MemoryMarshal.AsBytes(MemoryMarshal.CreateReadOnlySpan(ref view, 1))[..size]);

    // The objects are drawn by the kind of their faces, so each kind has a buffer that names it.
    private void UpdateFogFaces(ICommandList cl, ViewParams view)
    {
        if (!_viewCbAdditive.IsValid)
        {
            _viewCbAdditive = CreateViewBuffer("ObjectViewParamsAdditive");
            _viewCbLight = CreateViewBuffer("ObjectViewParamsLight");
            _viewCbAdditiveLight = CreateViewBuffer("ObjectViewParamsAdditiveLight");
        }

        view.Fog.FaceKind = FogFaceKind.Additive;
        UpdateView(cl, _viewCbAdditive, ref view, Unsafe.SizeOf<ViewParams>());
        view.Fog.FaceKind = FogFaceKind.Light;
        UpdateView(cl, _viewCbLight, ref view, Unsafe.SizeOf<ViewParams>());
        view.Fog.FaceKind = FogFaceKind.AdditiveLight;
        UpdateView(cl, _viewCbAdditiveLight, ref view, Unsafe.SizeOf<ViewParams>());
    }

    private void BindFogFaces(ICommandList cl, FogFaceKind kind)
    {
        _scratchCbuf[0] = kind switch
        {
            FogFaceKind.Additive => _viewCbAdditive,
            FogFaceKind.Light => _viewCbLight,
            FogFaceKind.AdditiveLight => _viewCbAdditiveLight,
            _ => _viewCb
        };

        BindRooms(cl, _bilinear);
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
        // The animations keep places in the atlas too.
        DropRoomMeshes();
        _animations = null;
        _emitters?.ForgetSprites();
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

    private void BindRooms(ICommandList cl, bool filtered)
    {
        _scratchSamp[0] = filtered ? _atlas!.Sampler : _atlas!.PointSampler;
        cl.SetBindings(new Bindings
        {
            ConstantBuffers = _scratchCbuf,
            Textures        = _scratchTex,
            Samplers        = _scratchSamp,
            StorageBuffers  = _scratchStorage,
        });
    }

    // The arrows of the sectors stay smooth when the textures of the level are not filtered.
    private void DrawSectorAndSolidFaces(ICommandList cl, bool filtered)
    {
        if (!filtered)
        {
            BindRooms(cl, true);

            foreach (var (mesh, firstInstance) in _drawnRooms)
                DrawRoom(cl, mesh, 0, mesh.SectorEnd, firstInstance);

            BindRooms(cl, false);
        }

        foreach (var (mesh, firstInstance) in _drawnRooms)
            DrawRoom(cl, mesh, filtered ? 0 : mesh.SectorEnd, mesh.SolidEnd, firstInstance);
    }

    private void DrawRoom(ICommandList cl, in RoomMesh mesh, int start, int end, int firstInstance)
    {
        if (start == end)
            return;

        _scratchVb[0] = new VertexBufferBinding(mesh.Vb, 0);
        cl.SetVertexBuffers(_scratchVb);
        cl.Draw(end - start, 1, start, firstInstance);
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

        DropAnimatedMesh(key);
        var mesh = BuildRoomMesh(room, _getSectorTexture, scene.DrawKind);
        _roomMeshes[key] = mesh;
        return mesh;
    }

    // Finds the animated faces of the rooms while the scene has a time for them. Without one, the rooms get back the meshes that hold all their faces.
    private void PrepareAnimations(in RenderScene scene, ReadOnlySpan<Room> rooms)
    {
        if (_animations is not null && (scene.AnimationTime is null || !_animations.IsUpToDate(scene.Level.Settings)))
            DropAnimations();

        // The geometry view draws no textures.
        if (scene.AnimationTime is null || scene.DrawKind == RenderScene.RoomDrawKind.Geometry)
            return;

        _animations ??= new RoomAnimations(scene.Level.Settings);

        foreach (Room room in _animations.Include(_atlas!, rooms))
            InvalidateTexturedMeshes(room);

        _animationFrustum.Update(scene.ViewProjection);
    }

    private void DropAnimations()
    {
        if (_animations is null)
            return;

        foreach (Room room in _animations.Rooms)
            InvalidateTexturedMeshes(room);

        _animations = null;
        _atlas?.ForgetAnimations();
    }

    // Lists the animated faces of a room with the pictures of the scene's time, unless they are outside of the view.
    private void AddAnimatedFaces(ICommandList cl, Room room, in RenderScene scene, int firstInstance)
    {
        if (scene.AnimationTime is not { } time || !_animatedMeshes.TryGetValue(new RoomMeshKey(room, scene.DrawKind), out var mesh) || !_animationFrustum.Contains(mesh.Bounds))
            return;

        TimeSpan nextChange = mesh.Show(cl, time);
        _drawnRooms.Add((mesh.Mesh, firstInstance));

        // The view of the light alone shows no textures.
        if (!scene.LightingMode || !scene.ShowLightingWhiteTextureOnly)
            SetNextAnimationChange(nextChange);
    }

    private void SetNextAnimationChange(TimeSpan? nextChange)
    {
        if (nextChange is not null && (NextAnimationChange is null || nextChange < NextAnimationChange))
            NextAnimationChange = nextChange;
    }

    private void DropAnimatedMesh(in RoomMeshKey key)
    {
        if (_animatedMeshes.Remove(key, out var mesh))
            mesh.Dispose();
    }

    // The light of a room changes the edges of the rooms beyond its portals, whose meshes were not called old.
    private void UpdatePortalLight(Level level, ReadOnlySpan<Room> visibleRooms)
    {
        if (_portalLight is null || !_portalLight.IsOf(level))
        {
            _portalLight = PortalLight.For(level);

            foreach (var key in _roomMeshes.Keys)
                InvalidateRoomMesh(key.Room, RenderScene.RoomDrawKind.Lighting);
        }

        foreach (Room room in visibleRooms)
        {
            if (_portalLight.Refresh(room))
                InvalidateRoomMesh(room, RenderScene.RoomDrawKind.Lighting);
        }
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

    internal void InvalidateGhostBlocks(Room room)
    {
        _roomGhosts.Remove(room);
        _directionMarks?.InvalidateSpace();
        InvalidateWaterfalls();
    }

    /// <summary>Looks for the floor under the waterfall emitters again after a moveable changed, which can be a bridge. A change of a room or a portal does so by itself.</summary>
    internal void InvalidateWaterfalls() => _emitters?.ForgetFalls();

    private void DropRoomMeshes()
    {
        foreach (var m in _roomMeshes.Values)
            _device.Destroy(m.Vb);
        _roomMeshes.Clear();

        foreach (var mesh in _animatedMeshes.Values)
            mesh.Dispose();

        _animatedMeshes.Clear();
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
        _animations?.Forget(room);
        InvalidateRoomMesh(room);
    }

    /// <summary>Refreshes the textured views after a repaint. The geometry view draws no texture and no back faces, so its mesh stays.</summary>
    internal void InvalidateRoomTextures(Room room)
    {
        _atlas?.InvalidateRoom(room);
        _animations?.Forget(room);
        _portalLight?.Invalidate(room);
        InvalidateTexturedMeshes(room);
    }

    private void InvalidateTexturedMeshes(Room room)
    {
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

        _portalLight?.Invalidate(room);
        InvalidateRoomMesh(room, RenderScene.RoomDrawKind.Geometry);
        InvalidateTexturedMeshes(room);
    }

    /// <summary>Only the lighting mesh stores the baked vertex colors.</summary>
    internal void InvalidateRoomLighting(Room room)
    {
        _portalLight?.InvalidateLight(room);
        InvalidateRoomMesh(room, RenderScene.RoomDrawKind.Lighting);
    }

    /// <summary>Refreshes the light at the portals of a room after one of them changed. The faces of the room stay as they are.</summary>
    internal void InvalidatePortals(Room room)
    {
        _portalLight?.Invalidate(room);
        _directionMarks?.InvalidateSpace();
        InvalidateWaterfalls();
    }

    /// <summary>Refreshes what depends on where the moveables are, after one of them came, went or changed.</summary>
    internal void InvalidateMoveable(MoveableInstance moveable)
    {
        _directionMarks?.InvalidateMoveable(moveable);
        InvalidateWaterfalls();
    }

    private void InvalidateRoomMesh(Room room, RenderScene.RoomDrawKind kind)
    {
        var key = new RoomMeshKey(room, kind);

        if (_roomMeshes.Remove(key, out var mesh))
            _device.Destroy(mesh.Vb);

        DropAnimatedMesh(key);
    }

    /// <summary>Drop all cached room meshes and the atlas (call on LevelChanged).</summary>
    public void InvalidateAllRooms()
    {
        _sprites?.ClearDisplayedSprites();
        HiddenModels.Clear();
        DropRoomMeshes();
        _animations = null;
        _portalLight = null;
        _atlas?.Dispose();
        _atlas = null;
        _atlasLevel = null;
        _selectionMaskRegion = null;
        _selectionMaskRoom = null;
        _objects?.InvalidateAll();
        _enemyReach?.Forget();
        _directionMarks?.Forget();
        InvalidateWaterfalls();
    }

    private RoomMesh BuildRoomMesh(Room room, SectorTextureGetDelegate sectorTextureGet, RenderScene.RoomDrawKind kind)
    {
        RoomFaces faces = room.Drawn;

        if (faces.Faces.Count == 0 || _atlas is null)
            return default;

        bool textured = kind != RenderScene.RoomDrawKind.Geometry;
        IReadOnlyList<Vector3>? light = kind != RenderScene.RoomDrawKind.Lighting ? null : _portalLight?.GetColors(room) ?? faces.Colors;
        var brightLight = new BrightRoomLight(room.Level.Settings);

        // The geometry view shows what collides, which are the faces of the sectors alone.
        AddedRoomFaces? added = textured ? room.Added : null;
        IReadOnlyList<Vector3>? lightOfAdded = added is null || light is null ? null : _portalLight?.GetAddedColors(room) ?? added.Colors;

        // The faces that move come behind all others and go into a buffer of their own.
        var animatedFaces = textured && _animations is not null ? _animations.GetFaces(room) : [];
        var animated = new AnimatedFaceCursor(animatedFaces);

        // Reserve all draw ranges in one upload, preserving triangle order in each.
        Span<int> counts = stackalloc int[FacePassCount * 2];
        counts.Clear();
        bool sectorColored = !textured;

        foreach ((RoomFace face, int firstVertex) in faces.GetTriangles())
        {
            // The mesh names the sector of each face.
            if (!face.Id.TryGetSector(out _) || added?.Covers(face.Id) == true)
                continue;

            TextureArea texture = faces.TextureOfTriangle(face, firstVertex);
            BrightRoomLight.TriangleLight? own = light is null ? null : new(light[firstVertex], light[firstVertex + 1], light[firstVertex + 2]);

            Count(counts, texture, texture, own, animated.Find(firstVertex), _atlas);
        }

        if (added is not null)
        {
            foreach ((AddedRoomTriangle triangle, TextureArea texture, TextureArea inAtlas) in AddedRoomTriangles.Get(added))
                Count(counts, texture, inAtlas, GetLight(triangle, lightOfAdded), animated.Find(triangle.FirstVertex), _atlas);
        }

        int sectorEnd = counts[(int)FacePass.Sector];
        int solidEnd = sectorEnd + counts[(int)FacePass.Solid];
        int cutoutEnd = solidEnd + counts[(int)FacePass.Cutout];
        int vertexCount = cutoutEnd + counts[(int)FacePass.Blended];

        int animatedSolidEnd = counts[FacePassCount + (int)FacePass.Solid];
        int animatedCutoutEnd = animatedSolidEnd + counts[FacePassCount + (int)FacePass.Cutout];
        int allCount = vertexCount + animatedCutoutEnd + counts[FacePassCount + (int)FacePass.Blended];

        if (allCount == 0)
            return default;

        var buffer = ArrayPool<RoomVertex>.Shared.Rent(allCount);

        try
        {
            var vertices = buffer.AsSpan(0, allCount);
            FillRoomVertices(room, sectorTextureGet, kind, light, added, lightOfAdded, _atlas, vertices, animatedFaces,
                [0, sectorEnd, solidEnd, cutoutEnd, vertexCount, vertexCount, vertexCount + animatedSolidEnd, vertexCount + animatedCutoutEnd]);

            if (allCount > vertexCount)
            {
                _animatedMeshes.Add(new RoomMeshKey(room, kind),
                    new AnimatedRoomMesh(_device, animatedFaces, vertices[vertexCount..], animatedSolidEnd, animatedCutoutEnd, room));
            }

            if (vertexCount == 0)
                return default;

            var bytes = MemoryMarshal.AsBytes(vertices[..vertexCount]);
            var vb = _device.CreateBuffer(
                new BufferDesc(
                    sizeBytes: bytes.Length,
                    usage: BufferUsage.Immutable,
                    bindFlags: BufferBindFlags.Vertex,
                    debugName: "Room:" + (room.Name ?? "?")),
                bytes);
            return new RoomMesh(vb, sectorEnd, solidEnd, cutoutEnd, vertexCount, sectorColored);
        }
        finally
        {
            ArrayPool<RoomVertex>.Shared.Return(buffer);
        }

        void Count(Span<int> counts, in TextureArea texture, in TextureArea inAtlas, BrightRoomLight.TriangleLight? own, AnimatedFacePictures? pictures, TextureAtlas atlas)
        {
            int count = DrawsBackFace(texture, textured) ? 6 : 3;

            if (own is { } ownLight && !texture.TextureIsInvisible && GetAddedLight(brightLight, ref ownLight, inAtlas, atlas, pictures) is not null)
                count += count;

            sectorColored |= texture.Texture is null;

            counts[GetRange(inAtlas, textured, atlas, pictures)] += count;
        }
    }

    private static BrightRoomLight.TriangleLight? GetLight(in AddedRoomTriangle triangle, IReadOnlyList<Vector3>? light)
        => light is null ? null : new(light[triangle.Corner1], light[triangle.Corner2], light[triangle.Corner3]);

    // The draw range of a triangle: one for each pass, and as many again for the faces that move.
    private static int GetRange(in TextureArea texture, bool textured, TextureAtlas atlas, AnimatedFacePictures? pictures)
        => pictures is not null ? FacePassCount + (int)pictures.Pass : (int)GetPass(texture, textured, atlas);

    // Gives the light that a second face adds to a triangle, and leaves its own light to the triangle.
    private static BrightRoomLight.AddedLight? GetAddedLight(BrightRoomLight brightLight, ref BrightRoomLight.TriangleLight own, in TextureArea texture, TextureAtlas atlas,
        AnimatedFacePictures? pictures)
    {
        if (!own.IsAboveOne)
            return null;

        // One frame with holes counts for all of them.
        bool isSeeThrough = pictures?.Pass == FacePass.Cutout || atlas.HasTransparency(texture);
        return brightLight.SplitForRoom(ref own, texture.BlendMode, isSeeThrough);
    }

    // A part of a texture without an area, such as the one of an upright side of added faces, can lie on the edge of the whole texture. One with an area that only touches it lies outside.
    private static bool IsOutsideOfParentArea(in TextureArea texture)
    {
        if (texture.ParentArea.IsZero)
            return false;

        // The corners of a part that a group tool cut out are rounded, so they can be a little outside, and a line can be a little slanted.
        const float margin = 0.01f;

        Rectangle2 area = texture.GetRect();
        bool isLine = area.Width < margin || area.Height < margin;

        return !texture.ParentArea.Intersects(area) && !(isLine && texture.ParentArea.Inflate(margin).Contains(area));
    }

    // Double-sided is a texture attribute, so the untextured geometry view shows only the front of every face.
    private static bool DrawsBackFace(in TextureArea texture, bool textured)
        => textured && texture.DoubleSided;

    // Faces without a texture write depth for their grid outline.
    private static FacePass GetPass(in TextureArea texture, bool textured, TextureAtlas atlas)
    {
        if (!textured || texture.TextureIsInvisible)
            return FacePass.Sector;

        if (texture.BlendMode >= BlendMode.Additive)
            return FacePass.Blended;

        return atlas.HasTransparency(texture) ? FacePass.Cutout : FacePass.Solid;
    }

    private void FillRoomVertices(Room room, SectorTextureGetDelegate sectorTextureGet, RenderScene.RoomDrawKind kind,
        IReadOnlyList<Vector3>? light, AddedRoomFaces? added, IReadOnlyList<Vector3>? lightOfAdded, TextureAtlas atlas, Span<RoomVertex> verts, (AnimatedRoomFace, AnimatedFacePictures)[] animatedFaces, Span<int> nextOfRange)
    {
        var animated = new AnimatedFaceCursor(animatedFaces);
        RoomFaces faces = room.Drawn;
        bool textured = kind != RenderScene.RoomDrawKind.Geometry;
        bool lighting = light is not null;

        // Preserve the extended lighting range in the same packed vertex format.
        float colorScale = lighting ? 128.0f : 255.0f;
        var brightLight = new BrightRoomLight(room.Level.Settings);

        SectorTextureResult faceTexture = default;
        Vector3 wp = room.WorldPos;

        foreach ((RoomFace face, int firstVertex) in faces.GetTriangles())
        {
            if (!face.Id.TryGetSector(out SectorFaceIdentity faceId) || added?.Covers(face.Id) == true)
                continue;

            TextureArea texture = faces.TextureOfTriangle(face, firstVertex);
            BrightRoomLight.TriangleLight? own = light is null ? null : new(light[firstVertex], light[firstVertex + 1], light[firstVertex + 2]);

            // All triangles of a face have the same sector attributes.
            if (firstVertex == face.FirstVertex && (!textured || texture.TextureIsInvisible))
                faceTexture = sectorTextureGet(room, faceId.Position.X, faceId.Position.Y, faceId.Face);

            Write(verts, nextOfRange, faceId, texture, texture, own, animated.Find(firstVertex),
                (faces.Positions[firstVertex], faces.Positions[firstVertex + 1], faces.Positions[firstVertex + 2]),
                (faces.EditorCoordinates[firstVertex], faces.EditorCoordinates[firstVertex + 1], faces.EditorCoordinates[firstVertex + 2]));
        }

        if (added is not null)
        {
            foreach ((AddedRoomTriangle triangle, TextureArea texture, TextureArea inAtlas) in AddedRoomTriangles.Get(added))
            {
                if (!triangle.Face.Plain.TryGetSector(out SectorFaceIdentity faceId))
                    continue;

                if (triangle.IsFirstOfFace && texture.TextureIsInvisible)
                    faceTexture = sectorTextureGet(room, faceId.Position.X, faceId.Position.Y, faceId.Face);

                Write(verts, nextOfRange, faceId, texture, inAtlas, GetLight(triangle, lightOfAdded), animated.Find(triangle.FirstVertex),
                    (added.Corners[triangle.Corner1].Position, added.Corners[triangle.Corner2].Position, added.Corners[triangle.Corner3].Position),
                    (added.EditorCoordinateOf(triangle.Corner1), added.EditorCoordinateOf(triangle.Corner2), added.EditorCoordinateOf(triangle.Corner3)));
            }
        }

        Debug.Assert(nextOfRange[^1] == verts.Length);

        void Write(Span<RoomVertex> verts, Span<int> nextOfRange, in SectorFaceIdentity faceId, in TextureArea ta, in TextureArea inAtlas, BrightRoomLight.TriangleLight? ownLight,
            AnimatedFacePictures? pictures, (Vector3 P0, Vector3 P1, Vector3 P2) positions, (Vector2 E0, Vector2 E1, Vector2 E2) editorCoordinates)
        {
            (Vector2 eu0, Vector2 eu1, Vector2 eu2) = editorCoordinates;

            Vector3 c0, c1, c2;
            Vector2 uv0, uv1, uv2;
            uint    layer = (uint)atlas.WhitePixelLayer;
            uint alphaByte;
            float scale = colorScale;
            BrightRoomLight.AddedLight? addedLight = null;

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
                else if (ta.AreTriangleCoordsOutOfBounds(_maxTexCoordSpan) || IsOutsideOfParentArea(inAtlas))
                {
                    // A part of a face is asked for as the whole face, since the edge of a skewed texture can lie outside where the face does not.
                    (int ol, Vector2 o0) = atlas.GetOutOfBoundsUv(eu0);
                    (_,     Vector2 o1) = atlas.GetOutOfBoundsUv(eu1);
                    (_,     Vector2 o2) = atlas.GetOutOfBoundsUv(eu2);
                    uv0 = o0; uv1 = o1; uv2 = o2;
                    layer = (uint)ol;
                }
                else
                {
                    var mapper = atlas.MapFace(inAtlas.Texture, inAtlas.TexCoord0, inAtlas.TexCoord1, inAtlas.TexCoord2);
                    uv0 = mapper.Map(ta.TexCoord0);
                    uv1 = mapper.Map(ta.TexCoord1);
                    uv2 = mapper.Map(ta.TexCoord2);
                    layer = (uint)mapper.Layer;
                }

                if (ownLight is { } own)
                {
                    addedLight = GetAddedLight(brightLight, ref own, inAtlas, atlas, pictures);
                    (c0, c1, c2) = own;
                }
                else
                {
                    c0 = c1 = c2 = Vector3.One;
                }
            }
            else
            {
                var res = faceTexture;
                alphaByte = ((uint)ArrowIndex(room.Sectors[faceId.Position.X, faceId.Position.Y], faceId.Face) << 2) | (res.Dimmed ? 2u : 0u);
                scale = 255.0f;

                var color = res.SectorTexture == SectorTexture.None ? res.Color : res.Overlay;
                c0 = c1 = c2 = new Vector3(color.X, color.Y, color.Z) * (res.Dimmed ? 0.7f : 1.0f);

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
                layer |= TextureFaceBit;
            else if (textured && ta.Texture is not null)
                layer |= InvisibleFaceBit;

            ref int next = ref nextOfRange[GetRange(inAtlas, textured, atlas, pictures)];
            int first = next;

            verts[next++] = new RoomVertex
            {
                Position   = positions.P0 + wp,
                ColorRgba8 = PackColor(c0, alphaByte, scale),
                UvU        = PackUNorm16(uv0.X),
                UvV        = PackUNorm16(uv0.Y),
                GridUvU    = (Half)eu0.X,
                GridUvV    = (Half)eu0.Y,
                Layer      = layer,
            };
            verts[next++] = new RoomVertex
            {
                Position   = positions.P1 + wp,
                ColorRgba8 = PackColor(c1, alphaByte, scale),
                UvU        = PackUNorm16(uv1.X),
                UvV        = PackUNorm16(uv1.Y),
                GridUvU    = (Half)eu1.X,
                GridUvV    = (Half)eu1.Y,
                Layer      = layer,
            };
            verts[next++] = new RoomVertex
            {
                Position   = positions.P2 + wp,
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

            if (addedLight is { } repeated)
            {
                AddLight(verts, first, next, repeated);
                next += next - first;
            }
        }
    }

    // Repeats the front of a face, and its back when it has one, right behind them with the light that is to be added. The repeated face keeps its texture and its sector also for plain light, because
    // the shader leaves out of the light what would cover the color of a selection.
    private static void AddLight(Span<RoomVertex> verts, int first, int end, in BrightRoomLight.AddedLight added)
    {
        uint faceFlags = verts[first].ColorRgba8 >> 24;
        uint blendMode = faceFlags & 15u;

        // A face that is blended itself takes no color of the selection. Its high bits name no half then, and tell the fog whether the face adds its texture.
        bool isBlended = blendMode >= (uint)BlendMode.Additive;
        uint highBits = !isBlended ? faceFlags & 0xF0u : blendMode == (uint)BlendMode.AlphaBlend ? 0u : 0x10u;
        uint flags = highBits | (added.IsPlain ? PlainLight : (uint)BlendMode.Additive);
        uint layerBits = isBlended ? AddedLightBits | NoSector : AddedLightBits;

        (Vector3 c0, Vector3 c1, Vector3 c2) = added.Light;
        ReadOnlySpan<uint> colors =
        [
            PackColor(c0, flags, 128.0f),
            PackColor(c1, flags, 128.0f),
            PackColor(c2, flags, 128.0f)
        ];

        for (int i = first; i < end; i++)
        {
            int corner = i - first;
            RoomVertex vertex = verts[i];

            // The back has the corners of the front in reverse.
            vertex.ColorRgba8 = colors[corner < 3 ? corner : 5 - corner];
            vertex.Layer |= layerBits;
            verts[end + corner] = vertex;
        }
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
        _crosshair?.Dispose();
        _sprites?.Dispose();
        _emitters?.Dispose();
        _editorGeo?.Dispose();
        _enemyReach?.Dispose();
        _directionMarks?.Dispose();
        _triggerLinks?.Dispose();
        if (_viewCb.IsValid)                   _device.Destroy(_viewCb);
        if (_viewCbHidden.IsValid)             _device.Destroy(_viewCbHidden);
        if (_viewCbAdditive.IsValid)           _device.Destroy(_viewCbAdditive);
        if (_viewCbLight.IsValid)              _device.Destroy(_viewCbLight);
        if (_viewCbAdditiveLight.IsValid)      _device.Destroy(_viewCbAdditiveLight);
        if (_selectionMask.IsValid)            _device.Destroy(_selectionMask);
        if (_roomPipeline.IsValid)             _device.Destroy(_roomPipeline);
        if (_roomTransparentPipeline.IsValid)  _device.Destroy(_roomTransparentPipeline);
    }
}
