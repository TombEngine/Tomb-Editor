using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using TombEditor.SectorEditing;
using TombLib;
using TombLib.Graphics;
using TombLib.LevelData;
using TombLib.LevelData.Analysis.Seams;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorEnums.Extensions;
using TombLib.LevelData.SectorStructs;
using TombLib.Rendering;
using TombLib.Rendering.Graphics.Rhi;
using TombLib.Utils;

namespace TombEditor.Rendering;

/// <summary>
/// Draws editor overlays in world space. Lines mark bounds and handles, while triangles
/// fill sector split ribbons, ghost blocks, flyby paths and camera markers.
/// </summary>
internal sealed class EditorGeometryRenderer : IDisposable
{
    private readonly IRhiDevice     _device;
    private readonly SeamCache      _seamCracks;
    private readonly PipelineHandle _pipeline;     // LineList - wireframe overlays
    private readonly PipelineHandle _triPipeline;
    private readonly BufferHandle   _viewCb;

    private BufferHandle _vb;
    private int          _vbCapacity;
    private byte[] _vbCpu = [];

    private BufferHandle _triVb;
    private int          _triCapacity;
    private byte[] _triCpu = [];

    private readonly record struct PathCamera(Vector3 Position, ushort Number, ushort Flags, short Timer);

    private readonly List<PathCamera> _pathCameras = [];
    private readonly List<FlybyCameraInstance> _sequenceCameras = [];
    private readonly List<Vector3> _pathPositions = [];
    private readonly List<Vector3> _pathPoints = [];
    private int _pathSequence = -1;
    private BufferHandle _pathBuffer;
    private int _pathCapacity;
    private int _pathVertexCount;

    private readonly BufferHandle[]        _scratchCbuf = new BufferHandle[1];
    private readonly VertexBufferBinding[] _scratchVbs  = new VertexBufferBinding[1];

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    private struct LineVertex
    {
        public Vector3 Position;
        public uint    Color;   // RGBA8
    }
    private const int Stride = 16;

    [StructLayout(LayoutKind.Sequential, Pack = 1, Size = 256)]
    private struct ViewParams
    {
        public Matrix4x4 ViewProjection;
    }

    // Colour palette (RGBA8). Matches the legacy renderer's at-a-glance hues.
    private const uint RoomBoundsColor = 0xFF_FF_FF_FFu; // white
    private const uint BBoxColor       = 0xFF_00_FF_00u;  // green
    private const uint HeightColor     = 0xFF_FF_FF_FFu;  // white
    private const uint PointedModelColor = 0xA0_FF_FF_FFu; // white like the outline of a pointed volume, but fainter

    // Volume state colours derived from the editor's configured ColorTrigger,
    // matching the legacy DrawVolumes formula:
    //   normal   = rgb x 0.6,   0.55
    //   selected = rgb,          0.70
    //   disabled = luma of the equivalent tone,   0.55
    [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
    internal static uint VolumeFillColor(in Vector4 baseColor, bool enabled, bool selected)
    {
        var rgb = new Vector3(baseColor.X, baseColor.Y, baseColor.Z);
        if (!enabled)
        {
            var tone = selected ? rgb : rgb * 0.6f;
            float l = tone.GetLuma();
            return PackRgba(new Vector4(l, l, l, 0.55f));
        }
        return selected
            ? PackRgba(new Vector4(rgb,        0.70f))
            : PackRgba(new Vector4(rgb * 0.6f, 0.55f));
    }

    // Wireframe outline overlaid on the solid volume - half-bright, half-alpha
    // (legacy d=1 pass: new Vector4(color.To3() * 0.5f, 0.5f)).
    [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
    internal static uint VolumeWireColor(in Vector4 baseColor, bool enabled, bool selected)
    {
        uint fill = VolumeFillColor(baseColor, enabled, selected);
        byte r = (byte)(((fill >> 0)  & 0xFF) >> 1);
        byte g = (byte)(((fill >> 8)  & 0xFF) >> 1);
        byte b = (byte)(((fill >> 16) & 0xFF) >> 1);
        return r | ((uint)g << 8) | ((uint)b << 16) | (0x80u << 24);
    }

    // Flyby path - solid Catmull-Rom tube (legacy values).
    private const float FlybyPathThickness  = 32f;
    private const int   FlybyPathSmoothness = 7;

    public EditorGeometryRenderer(IRhiDevice device, SeamCache seamCracks)
    {
        _device = device;
        _seamCracks = seamCracks;

        // Reuse the gizmo shader: world-space Position + RGBA8 Color.
        // Lines are depth-tested but write no depth, so the service icons drawn after them are not cut by them.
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
            VertexBufferLayouts    = new[] { new VertexBufferLayout(strideBytes: Stride) },
            Topology               = PrimitiveTopology.LineList,
            Rasterizer             = new RasterizerState(CullMode.None),
            DepthStencil           = DepthStencilState.DepthReadOnly,
            BlendStates            = new[] { BlendState.AlphaBlend },
            ColorAttachmentFormats = new[] { Format.B8G8R8A8_UNorm },
            DepthAttachmentFormat  = Format.D24_UNorm_S8_UInt,
            DebugName              = "EditorGeometryPipeline",
        });

        // Triangle pipeline - same shader, TriangleList, depth-tested but
        // depth-read-only (overlay), alpha-blended for translucent markers and volumes.
        _triPipeline = device.CreatePipeline(new PipelineDesc
        {
            VertexShader   = vs,
            FragmentShader = ps,
            VertexAttributes = new[]
            {
                new VertexAttribute("POSITION", 0, Format.R32G32B32_Float, bufferSlot: 0, offset: 0),
                new VertexAttribute("COLOR",    0, Format.R8G8B8A8_UNorm,  bufferSlot: 0, offset: 12),
            },
            VertexBufferLayouts    = new[] { new VertexBufferLayout(strideBytes: Stride) },
            Topology               = PrimitiveTopology.TriangleList,
            Rasterizer             = new RasterizerState(CullMode.None),
            DepthStencil           = DepthStencilState.DepthReadOnly,
            BlendStates            = new[] { BlendState.AlphaBlend },
            ColorAttachmentFormats = new[] { Format.B8G8R8A8_UNorm },
            DepthAttachmentFormat  = Format.D24_UNorm_S8_UInt,
            DebugName              = "EditorGeometryTriPipeline",
        });

        _viewCb = device.CreateBuffer(
            new BufferDesc(
                sizeBytes: Unsafe.SizeOf<ViewParams>(),
                usage:     BufferUsage.DynamicUniform,
                bindFlags: BufferBindFlags.Constant,
                debugName: "EditorGeometryViewParams"),
            ReadOnlySpan<byte>.Empty);

        AllocVb(8192);
        AllocTriVb(8192);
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
                debugName: "EditorGeometryVertices"),
            ReadOnlySpan<byte>.Empty);
    }

    private void AllocTriVb(int vertexCapacity)
    {
        if (_triVb.IsValid) _device.Destroy(_triVb);
        _triCapacity = vertexCapacity;
        if (_triCpu.Length < vertexCapacity * Stride)
            _triCpu = new byte[vertexCapacity * Stride];

        _triVb = _device.CreateBuffer(
            new BufferDesc(
                sizeBytes: vertexCapacity * Stride,
                usage:     BufferUsage.DynamicVertex,
                bindFlags: BufferBindFlags.Vertex,
                debugName: "EditorGeometryTriVertices"),
            ReadOnlySpan<byte>.Empty);
    }

    public void Render(ICommandList cl, ReadOnlySpan<Room> rooms, Level level,
                       Matrix4x4 viewProjection, in RenderScene scene, ReadOnlySpan<GhostBlockInstance> ghosts = default, HiddenModels? hiddenModels = null)
    {
        // Without a room in the picture there can still be lines that reach into it.
        if (level is null || (rooms.IsEmpty && scene.MarkLines is null))
            return;

        int pathCount = scene.ShowServiceObjects && scene.FlybyPathSequence >= 0
            ? PrepareFlybyPath(cl, level, scene.FlybyPathSequence)
            : 0;

        int n;
        int tn;

        for (;;)
        {
            var lines = MemoryMarshal.Cast<byte, LineVertex>(_vbCpu.AsSpan());
            var triangles = MemoryMarshal.Cast<byte, LineVertex>(_triCpu.AsSpan());
            (n, tn) = Build(lines, triangles, rooms, level, scene, ghosts, hiddenModels);

            if (n <= _vbCapacity && tn <= _triCapacity)
                break;

            if (n > _vbCapacity)
                AllocVb(Math.Max(n, _vbCapacity * 2));

            if (tn > _triCapacity)
                AllocTriVb(Math.Max(tn, _triCapacity * 2));
        }

        if (n == 0 && tn == 0 && pathCount == 0)
            return;

        var vp = new ViewParams { ViewProjection = viewProjection };
        unsafe
        {
            var s = new ReadOnlySpan<byte>(&vp, sizeof(ViewParams));
            cl.UpdateBuffer(_viewCb, 0, s);
        }
        _scratchCbuf[0] = _viewCb;

        // Solid pass first, then the wireframe over it, as the classic renderer drew volumes and flyby pyramids.
        if (tn > 0 || pathCount > 0)
        {
            cl.SetPipeline(_triPipeline);
            cl.SetBindings(new Bindings { ConstantBuffers = _scratchCbuf });

            if (tn > 0)
            {
                cl.UpdateBuffer(_triVb, 0, new ReadOnlySpan<byte>(_triCpu, 0, tn * Stride));
                _scratchVbs[0] = new VertexBufferBinding(_triVb, 0);
                cl.SetVertexBuffers(_scratchVbs);
                cl.Draw(tn);
            }

            if (pathCount > 0)
            {
                _scratchVbs[0] = new VertexBufferBinding(_pathBuffer, 0);
                cl.SetVertexBuffers(_scratchVbs);
                cl.Draw(pathCount);
            }
        }

        if (n > 0)
        {
            cl.UpdateBuffer(_vb, 0, new ReadOnlySpan<byte>(_vbCpu, 0, n * Stride));
            cl.SetPipeline(_pipeline);
            cl.SetBindings(new Bindings { ConstantBuffers = _scratchCbuf });
            _scratchVbs[0] = new VertexBufferBinding(_vb, 0);
            cl.SetVertexBuffers(_scratchVbs);
            cl.Draw(n);
        }
    }

    public void Dispose()
    {
        if (_vb.IsValid)          _device.Destroy(_vb);
        if (_triVb.IsValid)       _device.Destroy(_triVb);
        if (_pathBuffer.IsValid)  _device.Destroy(_pathBuffer);
        if (_viewCb.IsValid)      _device.Destroy(_viewCb);
        if (_pipeline.IsValid)    _device.Destroy(_pipeline);
        if (_triPipeline.IsValid) _device.Destroy(_triPipeline);
    }

    // ============================================================ build

    private (int Lines, int Triangles) Build(Span<LineVertex> v, Span<LineVertex> triangles,
        ReadOnlySpan<Room> rooms, Level level, in RenderScene scene, ReadOnlySpan<GhostBlockInstance> ghosts, HiddenModels? hiddenModels)
    {
        int n = 0;
        int tn = 0;
        var highlighted = scene.Highlighted;

        if (scene.ShowRoomBounds)
        {
            if (scene.SelectedRooms is { Count: > 0 } selectedRooms)
            {
                for (int i = 0; i < selectedRooms.Count; i++)
                    EmitRoomBox(v, ref n, selectedRooms[i], RoomBoundsColor);
            }
            else if (scene.SelectedRoom is { } room)
            {
                EmitRoomBox(v, ref n, room, RoomBoundsColor);
            }
        }

        // ---- Object height line (selected object   floor) ----
        if (scene.ObjectHeightLine is var hl && hl.HasValue)
            Line(v, ref n, hl.Value.From, hl.Value.To, HeightColor);

        if (scene.ShowServiceObjects || scene.ShowVolumeGeometry || scene.ShowBoundingBoxes || hiddenModels is { Count: > 0 })
            EmitRoomObjects(v, ref n, triangles, ref tn, rooms, level, scene, hiddenModels);

        foreach (var ghost in ghosts)
        {
            bool selected = highlighted?.Contains(ghost) == true;

            if (selected)
            {
                if (ghost.SelectedCorner is { } corner)
                {
                    var center = ghost.GetHandlePosition(ghost.SelectedFloor, corner, ghost.SelectedHalf);
                    var radius = new Vector3(GhostHandleRadius);
                    EmitBoxMinMax(v, ref n, center - radius, center + radius, GhostHandleColor(scene.GhostBlockColor));
                }

                EmitGhostHandles(triangles, ref tn, ghost, scene.GhostBlockColor, scene.GhostBlockUnfold);
            }

            EmitGhostBlockBody(triangles, ref tn, ghost, scene.GhostBlockColor, selected);
        }

        EmitSectorSplits(triangles, ref tn, scene);
        EmitHalfMarkers(v, ref n, scene);

        if (scene.MarkLines is { } marks)
            EmitMarkLines(v, ref n, scene, marks);

        if (scene.ShowSeamCracks && scene.DrawKind == RenderScene.RoomDrawKind.Geometry)
            EmitSeamCracks(triangles, ref tn, rooms, scene);

        // Last, so that no other volume tints it.
        if (scene.ShowVolumeGeometry && scene.PointedObject is VolumeInstance { Room: not null } pointed)
            EmitPointedVolume(triangles, ref tn, pointed, scene);

        return (n, tn);
    }

    private static void EmitMarkLines(Span<LineVertex> v, ref int n, in RenderScene scene, IReadOnlyDictionary<Room, MarkLine[]> marks)
    {
        IReadOnlyList<Room> rooms = scene.MarkRooms;

        for (int i = 0; i < rooms.Count; i++)
        {
            Room room = rooms[i];

            if (!marks.TryGetValue(room, out MarkLine[]? lines))
                continue;

            foreach (MarkLine line in lines)
            {
                // The others have a renderer of their own, because they are drawn over the rooms (DrawnLineRenderer).
                if (line.Style is null && scene.Shows(line) && line.TryGetEnds(room, out Vector3 from, out Vector3 to))
                    Line(v, ref n, from, to, PackRgba(line.Color));
            }
        }
    }

    private static void EmitRoomObjects(Span<LineVertex> lines, ref int n, Span<LineVertex> triangles, ref int tn,
        ReadOnlySpan<Room> rooms, Level level, in RenderScene scene, HiddenModels? hiddenModels)
    {
        var highlighted = scene.Highlighted;
        uint selectionColor = PackRgba(scene.SelectionTint);

        // Volumes show only the faces that look at the camera, so a box tints what is behind it once.
        var eye = scene.Camera.GetPosition();

        foreach (var room in rooms)
        {
            if (room is null)
                continue;

            var objects = room.Objects;

            for (int i = 0, count = objects.Count; i < count; i++)
            {
                var obj = objects[i];

                switch (obj)
                {
                    case FlybyCameraInstance camera when scene.ShowServiceObjects:
                        EmitFlybyPyramid(lines, ref n, triangles, ref tn, camera, scene);
                        break;

                    case BoxVolumeInstance box when scene.ShowVolumeGeometry:
                    {
                        bool selected = highlighted?.Contains(box) == true;
                        var transform = box.RotationPositionMatrix;
                        var halfSize = box.Size * 0.5f;

                        // The thick lines of the outline take the place of the thin ones, which would be drawn over them.
                        if (scene.PointedObject != box)
                            EmitWireBox(lines, ref n, transform, halfSize, VolumeWireColor(scene.VolumeColor, box.Enabled, selected));

                        EmitSolidBox(triangles, ref tn, transform, halfSize, VolumeFillColor(scene.VolumeColor, box.Enabled, selected), eye, isShaded: true);
                        break;
                    }

                    case SphereVolumeInstance sphere when scene.ShowVolumeGeometry:
                    {
                        bool selected = highlighted?.Contains(sphere) == true;
                        var center = room.WorldPos + sphere.Position;
                        float radius = sphere.Size * 0.5f;
                        // The classic renderer drew the sphere as the wireframe of its triangles: every edge twice at half opacity.
                        uint wire = VolumeWireColor(scene.VolumeColor, sphere.Enabled, selected);
                        EmitWireSphere(lines, ref n, center, radius, (wire & 0x00FFFFFFu) | 0xBF000000u);
                        EmitSolidSphere(triangles, ref tn, center, radius, VolumeFillColor(scene.VolumeColor, sphere.Enabled, selected), eye);
                        break;
                    }

                    // One box, with all bounding boxes too.
                    case MoveableInstance moveable when hiddenModels?.Contains(moveable) == true:
                        if (GetHiddenModelColor(moveable, scene, selectionColor) is { } color && hiddenModels.TryGetBox(moveable, level.Settings, out Matrix4x4 modelTransform, out Vector3 modelHalfSize))
                            EmitWireBox(lines, ref n, modelTransform, modelHalfSize, color);

                        break;

                    case MoveableInstance or StaticInstance when scene.ShowBoundingBoxes && ObjectBox.TryGet(obj, level.Settings, out Matrix4x4 boxTransform, out Vector3 boxHalfSize):
                        EmitWireBox(lines, ref n, boxTransform, boxHalfSize, highlighted?.Contains(obj) == true ? selectionColor : BBoxColor);
                        break;
                }
            }
        }
    }

    // The box of a model that is left out takes the place of its tint while it is selected, and shows what a click would take while the pointer is over it. Nothing else shows it.
    private static uint? GetHiddenModelColor(MoveableInstance moveable, in RenderScene scene, uint selectionColor)
    {
        if (scene.Highlighted?.Contains(moveable) == true && (scene.ShowBoundingBoxes || !scene.HideObjectSelection))
            return selectionColor;

        if (scene.PointedObject == moveable)
            return PointedModelColor;

        return scene.ShowBoundingBoxes ? BBoxColor : null;
    }

    // ---- Diagonal half markers ----------------------------------------------
    // While an edge, corner or diagonal arrow is selected in the geometry mode, the split floors and ceilings of the selection show which points the keys move: a larger box for the
    // raise keys (Q/A, W/S) and a smaller one for the keys for the other diagonal half (Y/H, U/J), each at the height of its half, and an outline of each step half at its own heights.

    private const uint RaiseKeysMarkerColor      = 0xFF_FF_FF_00u; // cyan
    private const uint OtherHalfKeysMarkerColor  = 0xFF_FF_60_00u; // blue
    private const uint StepHalfOutlineColor      = 0xFF_FF_60_00u; // blue
    private const float RaiseKeysMarkerRadius    = 40f;
    private const float OtherHalfKeysMarkerRadius = 24f;
    private const float MarkerInset              = HalfMarkers.Inset * Level.SectorSizeUnit;

    private static void EmitHalfMarkers(Span<LineVertex> v, ref int n, in RenderScene scene)
    {
        Room? room = scene.SelectedRoom;

        if (scene.Mode != EditorMode.Geometry || scene.SelectionArrow == ArrowType.EntireFace || room?.Sectors == null || scene.Selection.IsEmpty)
            return;

        foreach (HalfMarker marker in HalfMarkers.Of(room, scene.Selection, scene.SelectionArrow))
        {
            float radius = marker.Keys == HalfMarkerKeys.Raise ? RaiseKeysMarkerRadius : OtherHalfKeysMarkerRadius;
            uint color = marker.Keys == HalfMarkerKeys.Raise ? RaiseKeysMarkerColor : OtherHalfKeysMarkerColor;
            Vector3 centre = CornerPosition(room, marker.X, marker.Z, marker.Corner, marker.Height, MarkerInset);
            EmitBoxMinMax(v, ref n, centre - new Vector3(radius), centre + new Vector3(radius), color);
        }

        foreach (SectorCell cell in scene.Selection.Resolve(room).Cells)
        {
            int x = cell.Position.X, z = cell.Position.Y;

            if (x < 0 || z < 0 || x >= room.NumXSectors || z >= room.NumZSectors)
                continue;

            Sector sector = room.Sectors[x, z];

            if (!cell.Part.IsHalf || cell.Part.Surface == SectorVerticalPart.QA)
                EmitStepHalfOutline(v, ref n, room, x, z, sector.Floor);

            if (!cell.Part.IsHalf || cell.Part.Surface == SectorVerticalPart.WS)
                EmitStepHalfOutline(v, ref n, room, x, z, sector.Ceiling);
        }
    }

    private static void EmitStepHalfOutline(Span<LineVertex> v, ref int n, Room room, int x, int z, in SectorSurface surface)
    {
        DiagonalSplit split = surface.DiagonalSplit;

        if (split == DiagonalSplit.None)
            return;

        SectorEdge own = split.GetApex();
        (SectorEdge first, SectorEdge second) = split.GetDiagonalCorners();
        Vector3 a = CornerPosition(room, x, z, own, surface.GetHeight(own, SurfaceHalf.Step), 0f);
        Vector3 b = CornerPosition(room, x, z, first, surface.GetHeight(first, SurfaceHalf.Step), 0f);
        Vector3 c = CornerPosition(room, x, z, second, surface.GetHeight(second, SurfaceHalf.Step), 0f);

        Line(v, ref n, a, b, StepHalfOutlineColor);
        Line(v, ref n, b, c, StepHalfOutlineColor);
        Line(v, ref n, c, a, StepHalfOutlineColor);
    }

    // The world position of a corner of a sector at a height, moved toward the middle of the sector by an inset.
    private static Vector3 CornerPosition(Room room, int x, int z, SectorEdge corner, int height, float inset)
    {
        const float U = Level.SectorSizeUnit;
        (int dx, int dz) = corner switch
        {
            SectorEdge.XnZp => (0, 1),
            SectorEdge.XpZp => (1, 1),
            SectorEdge.XpZn => (1, 0),
            _ => (0, 0)
        };

        Vector3 wp = room.WorldPos;
        float px = (x + dx) * U + (dx == 0 ? inset : -inset);
        float pz = (z + dz) * U + (dz == 0 ? inset : -inset);
        return new Vector3(wp.X + px, wp.Y + height, wp.Z + pz);
    }

    private const float SplitRibbonHalfHeight = 12.0f;
    private const float SplitEdgeOffset = 8.0f;

    private static void EmitSectorSplits(Span<LineVertex> v, ref int n, in RenderScene scene)
    {
        if (!scene.ShowOtherObjects || scene.HighlightedSplit == 0 || scene.SelectedRoom is not { } room)
            return;

        SectorRegion selection = scene.Selection;
        RectangleInt2 area = selection.Bounds;

        if (area.X0 < 0 || area.Y0 < 0)
            return;

        int splitIndex = scene.HighlightedSplit - 2;
        int x1 = Math.Min(room.NumXSectors - 1, area.X1);
        int z1 = Math.Min(room.NumZSectors - 1, area.Y1);
        var camera = scene.Camera.GetPosition();

        for (int x = area.X0; x <= x1; x++)
        {
            for (int z = area.Y0; z <= z1; z++)
            {
                if (!selection.Contains(x, z))
                    continue;

                var sector = room.Sectors[x, z];
                int offset = 0;

                // Portal walls use the adjoining heights but the selected room owns the faces.
                if (sector.WallPortal is not null)
                {
                    var pair = room.GetSectorTryThroughPortal(x, z);

                    if (pair.Sector is not null)
                    {
                        sector = pair.Sector;
                        offset = pair.Room.Position.Y - room.Position.Y;
                    }
                }

                EmitSplitSurface(v, ref n, room, x, z, sector, offset, splitIndex, camera, floor: true);
                EmitSplitSurface(v, ref n, room, x, z, sector, offset, splitIndex, camera, floor: false);
            }
        }
    }

    private static void EmitSplitSurface(Span<LineVertex> v, ref int n, Room room, int x, int z,
        Sector sector, int offset, int splitIndex, Vector3 camera, bool floor)
    {
        var surface = floor ? sector.Floor : sector.Ceiling;
        var diag = surface.DiagonalSplit;
        bool extra = splitIndex is >= 0 and <= 7;

        if (extra)
        {
            var splits = floor ? sector.ExtraFloorSplits : sector.ExtraCeilingSplits;

            if (splitIndex >= splits.Count)
                return;

            var split = splits[splitIndex];
            surface.XnZn = split.XnZn;
            surface.XnZp = split.XnZp;
            surface.XpZn = split.XpZn;
            surface.XpZp = split.XpZp;
        }

        bool HasFace(Direction direction)
        {
            SectorFace face = (extra, floor) switch
            {
                (true, true) => SectorFaceExtensions.GetExtraFloorSplitFace(direction, splitIndex),
                (true, false) => SectorFaceExtensions.GetExtraCeilingSplitFace(direction, splitIndex),
                (false, true) => SectorFaceExtensions.GetQaFace(direction),
                _ => SectorFaceExtensions.GetWsFace(direction)
            };

            return room.IsFaceDefined(x, z, face);
        }

        int xnzn = surface.XnZn + offset;
        int xnzp = surface.XnZp + offset;
        int xpzn = surface.XpZn + offset;
        int xpzp = surface.XpZp + offset;

        if (diag is not (DiagonalSplit.XpZn or DiagonalSplit.XnZn) && HasFace(Direction.PositiveZ))
            EmitRibbon(v, ref n, room, camera, x + 1, xpzp, z + 1, x, xnzp, z + 1, 0.0f, SplitEdgeOffset);

        if (diag is not (DiagonalSplit.XnZp or DiagonalSplit.XnZn) && HasFace(Direction.PositiveX))
            EmitRibbon(v, ref n, room, camera, x + 1, xpzn, z, x + 1, xpzp, z + 1, SplitEdgeOffset, 0.0f);

        if (diag is not (DiagonalSplit.XpZp or DiagonalSplit.XnZp) && HasFace(Direction.NegativeZ))
            EmitRibbon(v, ref n, room, camera, x, xnzn, z, x + 1, xpzn, z, 0.0f, -SplitEdgeOffset);

        if (diag is not (DiagonalSplit.XpZn or DiagonalSplit.XpZp) && HasFace(Direction.NegativeX))
            EmitRibbon(v, ref n, room, camera, x, xnzp, z + 1, x, xnzn, z, -SplitEdgeOffset, 0.0f);

        if (diag == DiagonalSplit.None || !HasFace(Direction.Diagonal))
            return;

        switch (diag)
        {
            case DiagonalSplit.XnZp:
                EmitRibbon(v, ref n, room, camera, x, xnzn, z, x + 1, xpzp, z + 1, SplitEdgeOffset, -SplitEdgeOffset);
                break;
            case DiagonalSplit.XpZp:
                EmitRibbon(v, ref n, room, camera, x, xnzp, z + 1, x + 1, xpzn, z, -SplitEdgeOffset, -SplitEdgeOffset);
                break;
            case DiagonalSplit.XnZn:
                EmitRibbon(v, ref n, room, camera, x + 1, xpzn, z, x, xnzp, z + 1, SplitEdgeOffset, SplitEdgeOffset);
                break;
            case DiagonalSplit.XpZn:
                EmitRibbon(v, ref n, room, camera, x + 1, xpzp, z + 1, x, xnzn, z, -SplitEdgeOffset, SplitEdgeOffset);
                break;
        }
    }

    // The shared triangle pass is two-sided. Reject the back of each wall before emitting its ribbon.
    [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
    private static void EmitRibbon(Span<LineVertex> v, ref int n, Room room, Vector3 camera,
                                   int ax, int ay, int az, int bx, int by, int bz,
                                   float xOff, float zOff)
    {
        Vector3 wp = room.WorldPos;
        const float U = Level.SectorSizeUnit;
        const float h = SplitRibbonHalfHeight;

        var topA = new Vector3(wp.X + ax * U + xOff, wp.Y + ay + h, wp.Z + az * U + zOff);
        var botA = new Vector3(wp.X + ax * U + xOff, wp.Y + ay - h, wp.Z + az * U + zOff);
        var topB = new Vector3(wp.X + bx * U + xOff, wp.Y + by + h, wp.Z + bz * U + zOff);
        var botB = new Vector3(wp.X + bx * U + xOff, wp.Y + by - h, wp.Z + bz * U + zOff);

        if ((camera.X - topA.X) * xOff + (camera.Z - topA.Z) * zOff <= 0.0f)
            return;

        EmitTri(v, ref n, topA, topB, botA, uint.MaxValue);
        EmitTri(v, ref n, botA, topB, botB, uint.MaxValue);
    }

    // ---- Room bounding box ---------------------------------------------------

    [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
    private static void EmitRoomBox(Span<LineVertex> v, ref int n, Room room, uint color)
    {
        Vector3 wp = room.WorldPos;
        var min = new Vector3(wp.X, wp.Y + room.GetLowestCorner(),  wp.Z);
        var max = new Vector3(wp.X + room.NumXSectors * Level.SectorSizeUnit,
                              wp.Y + room.GetHighestCorner(),
                              wp.Z + room.NumZSectors * Level.SectorSizeUnit);
        EmitBoxMinMax(v, ref n, min, max, color);
    }

    // ---- Volumes ------------------------------------------------------------

    [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
    private static void EmitWireBox(Span<LineVertex> v, ref int n, Matrix4x4 m,
                                    Vector3 halfExtents, uint color)
    {
        Vector3 C(float sx, float sy, float sz) =>
            Vector3.Transform(new Vector3(sx * halfExtents.X, sy * halfExtents.Y, sz * halfExtents.Z), m);

        Vector3 c000 = C(-1, -1, -1), c100 = C(1, -1, -1), c110 = C(1, 1, -1), c010 = C(-1, 1, -1);
        Vector3 c001 = C(-1, -1, 1),  c101 = C(1, -1, 1),  c111 = C(1, 1, 1),  c011 = C(-1, 1, 1);
        EmitBoxEdges(v, ref n, c000, c100, c110, c010, c001, c101, c111, c011, color);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
    private static void EmitBoxMinMax(Span<LineVertex> v, ref int n, Vector3 lo, Vector3 hi, uint color)
    {
        var c000 = new Vector3(lo.X, lo.Y, lo.Z); var c100 = new Vector3(hi.X, lo.Y, lo.Z);
        var c110 = new Vector3(hi.X, hi.Y, lo.Z); var c010 = new Vector3(lo.X, hi.Y, lo.Z);
        var c001 = new Vector3(lo.X, lo.Y, hi.Z); var c101 = new Vector3(hi.X, lo.Y, hi.Z);
        var c111 = new Vector3(hi.X, hi.Y, hi.Z); var c011 = new Vector3(lo.X, hi.Y, hi.Z);
        EmitBoxEdges(v, ref n, c000, c100, c110, c010, c001, c101, c111, c011, color);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
    private static void EmitBoxEdges(Span<LineVertex> v, ref int n,
                                     Vector3 c000, Vector3 c100, Vector3 c110, Vector3 c010,
                                     Vector3 c001, Vector3 c101, Vector3 c111, Vector3 c011,
                                     uint color)
    {
        // 12 edges of the box.
        Line(v, ref n, c000, c100, color); Line(v, ref n, c100, c110, color);
        Line(v, ref n, c110, c010, color); Line(v, ref n, c010, c000, color);
        Line(v, ref n, c001, c101, color); Line(v, ref n, c101, c111, color);
        Line(v, ref n, c111, c011, color); Line(v, ref n, c011, c001, color);
        Line(v, ref n, c000, c001, color); Line(v, ref n, c100, c101, color);
        Line(v, ref n, c110, c111, color); Line(v, ref n, c010, c011, color);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
    private static void EmitWireSphere(Span<LineVertex> v, ref int n, Vector3 centre,
                                       float radius, uint color)
    {
        var edges = UnitSphere.Range.Edges;

        for (int i = 0; i < edges.Length; i += 2)
            Line(v, ref n, centre + edges[i] * radius, centre + edges[i + 1] * radius, color);
    }

    // The outline of the volume that a click would select.
    private static void EmitPointedVolume(Span<LineVertex> v, ref int n, VolumeInstance volume, in RenderScene scene)
    {
        Vector3 eye = scene.Camera.GetPosition();

        if (volume is BoxVolumeInstance box)
        {
            Matrix4x4 transform = box.RotationPositionMatrix;

            for (int i = 0; i < VolumeOutline.EdgeCount; i++)
            {
                (Vector3 from, Vector3 to) = VolumeOutline.GetEdge(box, transform, i);
                EmitThickLine(v, ref n, from, to, eye, scene, PointedVolumeLine(scene));
            }
        }
        else if (volume is SphereVolumeInstance sphere && VolumeOutline.TryGetRim(sphere, eye, out VolumeOutline.Rim rim))
        {
            for (int i = 0; i < VolumeOutline.RimSegments; i++)
                EmitThickLine(v, ref n, rim.GetPoint(i), rim.GetPoint(i + 1), eye, scene, PointedVolumeLine(scene));
        }
    }

    private static ThickLine PointedVolumeLine(in RenderScene scene)
        => new(0xFF_FF_FF_FFu, scene.PointedVolumeLineWidth, float.MaxValue);

    // The color of a line, its width on the screen in pixels, and the width in the level that it does not go beyond, so that the lines far away do not hide what they mark.
    private readonly record struct ThickLine(uint Color, float Pixels, float MaxWidth)
    {
        public float HalfWidthAt(Vector3 position, PixelSize pixels)
            => MathF.Min(pixels.At(position) * Pixels, MaxWidth) * 0.5f;
    }

    // A line with the same thickness on the screen everywhere.
    private static void EmitThickLine(Span<LineVertex> v, ref int n, Vector3 from, Vector3 to, Vector3 eye, in RenderScene scene, ThickLine line)
    {
        const float minDepth = 1.0f;

        float GetDepth(Vector3 position, in Matrix4x4 matrix) => Vector4.Transform(position, matrix).W;

        float start = GetDepth(from, scene.ViewProjection);
        float end = GetDepth(to, scene.ViewProjection);

        if (start < minDepth && end < minDepth)
            return;

        // A thickness behind the viewer has no meaning, so the line starts in front.
        if (start < minDepth)
            from = Vector3.Lerp(from, to, (minDepth - start) / (end - start));
        else if (end < minDepth)
            to = Vector3.Lerp(from, to, (minDepth - start) / (end - start));

        Vector3 along = to - from;
        Vector3 across = Vector3.Cross(along, eye - from);

        if (along == Vector3.Zero || across == Vector3.Zero)
            return;

        var pixels = new PixelSize(scene.ViewProjection, scene.ViewportSize.Height);
        float startHalf = line.HalfWidthAt(from, pixels);
        float endHalf = line.HalfWidthAt(to, pixels);

        along = Vector3.Normalize(along);
        across = Vector3.Normalize(across);

        // The lines meet at the corners, and stand a little before the faces that they lie on.
        from -= along * startHalf;
        to += along * endHalf;
        from += (eye - from) * 0.004f;
        to += (eye - to) * 0.004f;

        Quad(v, ref n, from - (across * startHalf), from + (across * startHalf), to + (across * endHalf), to - (across * endHalf), line.Color);
    }

    // The width of the line of a seam crack and of the dot on it, in pixels of a display without scaling, and the most that they are in the level.
    private const float SeamCrackLineWidth = 4.0f;
    private const float SeamCrackLineMaxWidth = 48.0f;
    private const float SeamCrackDotWidth = 12.0f;
    private const float SeamCrackDotMaxWidth = 144.0f;

    // The edges that T-junctions split, with a dot at each height where the corner of another face lies.
    private void EmitSeamCracks(Span<LineVertex> v, ref int n, ReadOnlySpan<Room> rooms, in RenderScene scene)
    {
        Vector3 eye = scene.Camera.GetPosition();
        uint color = PackRgba(scene.ColoringInfo.SectorColorScheme.ColorSeamCrack);
        var line = new ThickLine(color, SeamCrackLineWidth * scene.DisplayScale, SeamCrackLineMaxWidth);
        var dot = new ThickLine(color, SeamCrackDotWidth * scene.DisplayScale, SeamCrackDotMaxWidth);
        var pixels = new PixelSize(scene.ViewProjection, scene.ViewportSize.Height);

        foreach (Room room in rooms)
        {
            // By index, because this is run for each frame and the enumerator of a list interface is an object.
            IReadOnlyList<SeamFinding> cracks = _seamCracks.Get(room);

            for (int i = 0; i < cracks.Count; i++)
            {
                SeamFinding crack = cracks[i];
                EmitThickLine(v, ref n, PositionAt(crack.Bottom), PositionAt(crack.Top), eye, scene, line);

                for (int j = 0; j < crack.Heights.Count; j++)
                {
                    Vector3 position = PositionAt(crack.Heights[j]);
                    EmitDot(v, ref n, position, eye, dot.HalfWidthAt(position, pixels), color);
                }

                Vector3 PositionAt(int height)
                    => CornerPosition(room, crack.Sector.X, crack.Sector.Y, crack.Corner, height, 0.0f);
            }
        }
    }

    private static readonly Vector2[] s_dotCorners = [.. Enumerable.Range(0, 12).Select(static i => new Vector2(MathF.Cos(MathF.Tau * i / 12), MathF.Sin(MathF.Tau * i / 12)))];

    // A disc that looks at the viewer, before the faces that meet at its middle.
    private static void EmitDot(Span<LineVertex> v, ref int n, Vector3 center, Vector3 eye, float radius, uint color)
    {
        Vector3 toEye = eye - center;

        if (radius <= 0.0f || toEye.Length() <= radius)
            return;

        toEye = Vector3.Normalize(toEye);
        center += toEye * radius;

        // Any direction that is not the way to the viewer does for the first axis.
        Vector3 right = Vector3.Normalize(Vector3.Cross(MathF.Abs(toEye.Y) < 0.9f ? Vector3.UnitY : Vector3.UnitX, toEye));
        Vector3 up = Vector3.Cross(toEye, right);

        Vector3 previous = CornerAt(s_dotCorners.Length - 1);

        for (int i = 0; i < s_dotCorners.Length; i++)
        {
            Vector3 corner = CornerAt(i);
            EmitTri(v, ref n, center, previous, corner, color);
            previous = corner;
        }

        Vector3 CornerAt(int index)
            => center + (((right * s_dotCorners[index].X) + (up * s_dotCorners[index].Y)) * radius);
    }

    private const float GhostHandleRadius = 128.0f;

    private static uint GhostHandleColor(Vector4 color) =>
        PackRgba(new Vector4(color.X * 0.5f, color.Y * 0.5f, color.Z * 0.5f, 1.0f));

    private static void EmitGhostHandles(Span<LineVertex> vertices, ref int count, GhostBlockInstance ghost, Vector4 color, float unfold)
    {
        uint tint = GhostHandleColor(color);
        bool opening = unfold < 1.0f && ghost.SelectedCorner is null;
        var origin = opening ? ghost.Center(true) : default;

        for (int face = 0; face < 2; face++)
        {
            bool floor = face == 0;

            foreach ((SectorEdge corner, SurfaceHalf half) in ghost.GetHandles(floor))
            {
                if (ghost.SelectedFloor == floor && ghost.SelectedCorner == corner && ghost.SelectedHalf == half)
                    continue;

                Vector3 position = ghost.GetHandlePosition(floor, corner, half);
                var center = opening ? Vector3.Lerp(origin, position, unfold) : position;
                EmitSolidBox(vertices, ref count, Matrix4x4.CreateTranslation(center), new Vector3(GhostHandleRadius), tint);
            }
        }
    }

    // Solid translucent body for a ghost block - ported from the legacy
    // DrawGhostBlockBodies. Emits the four wall faces (with diagonal-split
    // height shifts) plus the two split triangles and the diagonal pair, both
    // for the floor and ceiling halves.
    private static void EmitGhostBlockBody(Span<LineVertex> v, ref int n, GhostBlockInstance ghost,
                                           in Vector4 baseColor, bool selected)
    {
        if (!ghost.Valid) return;

        // Same colour formula as the legacy: p1c is the "front" tone, p2c the
        // dimmer "back" tone; both share the alpha.
        Vector3 rgb = new(baseColor.X, baseColor.Y, baseColor.Z);
        uint p1c = PackRgba(new Vector4(rgb * (selected ? 0.8f : 0.4f), selected ? 0.7f : 0.5f));
        uint p2c = PackRgba(new Vector4(rgb * (selected ? 0.5f : 0.2f), selected ? 0.7f : 0.5f));

        if (ghost.ActsAsWallHalf)
            EmitGhostBlockWall(v, ref n, ghost, p1c, p2c);

        for (int f = 0; f < 2; f++)
        {
            bool floor = f == 0;
            if ((floor && !ghost.ValidFloor) || (!floor && !ghost.ValidCeiling)) continue;

            if (ghost.HasActingDiagonal(floor))
            {
                if (!ghost.ActsAsWallHalf)
                    EmitGhostBlockHalf(v, ref n, ghost, floor, SurfaceHalf.Main, p1c, p2c);

                EmitGhostBlockHalf(v, ref n, ghost, floor, SurfaceHalf.Step, p1c, p2c);
                continue;
            }

            if (ghost.Sector.IsDiagonalWall)
            {
                EmitGhostBlockOpenHalf(v, ref n, ghost, floor, p1c, p2c);
                continue;
            }

            var split   = floor ? ghost.Sector.Floor.DiagonalSplit : ghost.Sector.Ceiling.DiagonalSplit;
            bool tog    = floor ? ghost.FloorSplitToggled          : ghost.CeilingSplitToggled;
            var vPos    = ghost.ControlPositions(floor, false);
            var vOrg    = ghost.ControlPositions(floor, true);

            bool s0 = split == DiagonalSplit.XpZp || split == DiagonalSplit.XpZn;
            bool s1 = split == DiagonalSplit.XpZp || split == DiagonalSplit.XnZp;
            bool s2 = split == DiagonalSplit.XnZn || split == DiagonalSplit.XnZp;
            bool s3 = split == DiagonalSplit.XnZn || split == DiagonalSplit.XpZn;

            // Four side walls (Xn, Zn, Xp, Zp).
            for (int i = 0; i < 4; i++)
            {
                Vector3 fp0, fp1, fp2, fp3;
                bool sh = i == 0 ? s0 : i == 1 ? s1 : i == 2 ? s2 : s3;
                switch (i)
                {
                    case 0: // Xn
                        fp0 = vOrg[0]; fp1 = vOrg[3]; fp2 = vPos[3]; fp3 = vPos[0];
                        if (sh)
                        {
                            if (split == DiagonalSplit.XpZp)
                            {
                                fp0.Y = vOrg[3].Y;
                                fp3.Y = (vOrg[3] + (vPos[0] - vOrg[0])).Y;
                            }
                            else
                            {
                                fp1.Y = vOrg[0].Y;
                                fp2.Y = (vOrg[0] + (vPos[3] - vOrg[3])).Y;
                            }
                        }
                        break;
                    case 1: // Zn
                        fp0 = vOrg[3]; fp1 = vOrg[2]; fp2 = vPos[2]; fp3 = vPos[3];
                        if (sh)
                        {
                            if (split == DiagonalSplit.XnZp)
                            {
                                fp0.Y = vOrg[2].Y;
                                fp3.Y = (vOrg[2] + (vPos[3] - vOrg[3])).Y;
                            }
                            else
                            {
                                fp1.Y = vOrg[3].Y;
                                fp2.Y = (vOrg[3] + (vPos[2] - vOrg[2])).Y;
                            }
                        }
                        break;
                    case 2: // Xp
                        fp0 = vOrg[2]; fp1 = vOrg[1]; fp2 = vPos[1]; fp3 = vPos[2];
                        if (sh)
                        {
                            if (split == DiagonalSplit.XnZn)
                            {
                                fp0.Y = vOrg[1].Y;
                                fp3.Y = (vOrg[1] + (vPos[2] - vOrg[2])).Y;
                            }
                            else
                            {
                                fp1.Y = vOrg[2].Y;
                                fp2.Y = (vOrg[2] + (vPos[1] - vOrg[1])).Y;
                            }
                        }
                        break;
                    default: // Zp
                        fp0 = vOrg[1]; fp1 = vOrg[0]; fp2 = vPos[0]; fp3 = vPos[1];
                        if (sh)
                        {
                            if (split == DiagonalSplit.XpZn)
                            {
                                fp0.Y = vOrg[0].Y;
                                fp3.Y = (vOrg[0] + (vPos[1] - vOrg[1])).Y;
                            }
                            else
                            {
                                fp1.Y = vOrg[1].Y;
                                fp2.Y = (vOrg[1] + (vPos[0] - vOrg[0])).Y;
                            }
                        }
                        break;
                }
                EmitTriRgba(v, ref n, fp0, fp1, fp3, p1c, p1c, p2c);
                EmitTriRgba(v, ref n, fp1, fp2, fp3, p1c, p1c, p2c);
            }

            // Two split triangles capping the top / bottom - hidden when the
            // sector edge equals the original height (the shift height matches
            // the corner reference for the active split).
            int r = split switch
            {
                DiagonalSplit.XpZn => 0,
                DiagonalSplit.XnZn => 1,
                DiagonalSplit.XnZp => 2,
                DiagonalSplit.XpZp => 3,
                _                  => 0,
            };

            for (int i = 0; i < 2; i++)
            {
                bool triShift = (i == 0 && (split == DiagonalSplit.XpZn || split == DiagonalSplit.XnZn)) ||
                                (i != 0 && (split == DiagonalSplit.XpZp || split == DiagonalSplit.XnZp));
                int ch0 = i == 0 ? (tog ? 3 : 0) : (tog ? 1 : 2);
                int ch1 = i == 0 ? (tog ? 0 : 1) : (tog ? 2 : 3);
                int ch2 = i == 0 ? (tog ? 1 : 2) : (tog ? 3 : 0);

                Vector3 t0 = vPos[ch0];
                if (triShift) t0.Y = vOrg[r].Y + (vPos[ch0] - vOrg[ch0]).Y;
                Vector3 t1 = vPos[ch1];
                Vector3 t2 = vPos[ch2];
                if (triShift) t2.Y = vOrg[r].Y + (vPos[ch2] - vOrg[ch2]).Y;

                bool degenerate = vPos[ch0] == vOrg[ch0]
                               && vPos[ch1] == vOrg[ch1]
                               && vPos[ch2] == vOrg[ch2];
                uint tc = degenerate ? 0u : (i == 1 ? p1c : p2c);
                EmitTriRgba(v, ref n, t0, t1, t2, tc, tc, tc);
            }

            // Diagonal (skipped when the floor / ceiling is a flat quad).
            bool flip = split == DiagonalSplit.XnZp || split == DiagonalSplit.XpZn;
            bool draw = split != DiagonalSplit.None && !(floor ? ghost.FloorIsQuad : ghost.CeilingIsQuad);
            uint dc1 = draw ? p1c : 0u;
            uint dc2 = draw ? p2c : 0u;
            Vector3 d0 = flip ? vOrg[1] : vOrg[0];
            Vector3 d1 = flip ? vOrg[3] : vOrg[2];
            Vector3 d2 = flip ? vPos[3] : vPos[2];
            Vector3 d3 = flip ? vPos[1] : vPos[0];
            EmitTriRgba(v, ref n, d0, d1, d2, dc1, dc2, dc1);
            EmitTriRgba(v, ref n, d2, d3, d0, dc1, dc2, dc1);
        }
    }

    // The body over the open half of a diagonal wall: its triangle and the three sides below or above it.
    private static void EmitGhostBlockOpenHalf(Span<LineVertex> v, ref int n, GhostBlockInstance ghost, bool floor, uint front, uint back)
    {
        DiagonalSplit split = ghost.Sector.Floor.DiagonalSplit;
        (SectorEdge first, SectorEdge second) = split.GetDiagonalCorners();
        int[] corners = [(int)first, (int)second, (int)split.GetApex()];
        Vector3[] moved = ghost.ControlPositions(floor);
        Vector3[] drawn = ghost.ControlPositions(floor, original: true);

        EmitGhostPrism(v, ref n, Array.ConvertAll(corners, corner => drawn[corner]), Array.ConvertAll(corners, corner => moved[corner]), front, back);
    }

    // The body over one half of the diagonal of a ghost block, from the drawn surface to the one of the collision. A half that is where the drawn surface is has none.
    private static void EmitGhostBlockHalf(Span<LineVertex> v, ref int n, GhostBlockInstance ghost, bool floor, SurfaceHalf half, uint front, uint back)
    {
        Vector3[] drawn = GetHalfCorners(ghost, floor, half, original: true);
        Vector3[] moved = GetHalfCorners(ghost, floor, half, original: false);

        if (!drawn.AsSpan().SequenceEqual(moved))
            EmitGhostPrism(v, ref n, drawn, moved, front, back);
    }

    // The wall half of a ghost block, from the drawn floor to the drawn ceiling.
    private static void EmitGhostBlockWall(Span<LineVertex> v, ref int n, GhostBlockInstance ghost, uint front, uint back)
        => EmitGhostPrism(v, ref n, GetHalfCorners(ghost, floor: true, SurfaceHalf.Main, original: true), GetHalfCorners(ghost, floor: false, SurfaceHalf.Main, original: true), front, back);

    // The two corners on the diagonal of a ghost block and the one that only the half has.
    private static Vector3[] GetHalfCorners(GhostBlockInstance ghost, bool floor, SurfaceHalf half, bool original)
    {
        DiagonalSplit split = floor ? ghost.Floor.DiagonalSplit : ghost.Ceiling.DiagonalSplit;
        (SectorEdge first, SectorEdge second) = split.GetDiagonalCorners();
        SectorEdge[] corners = [first, second, split.GetOwnCorner(half)];

        return Array.ConvertAll(corners, corner => ghost.GetHandlePosition(floor, corner, half, original, apart: false));
    }

    // The three sides and the end of a body over one half of a sector. The first two points of each end are those on the diagonal: the side between them stands as far beside the diagonal as the
    // other sides stand inside the sector.
    private static void EmitGhostPrism(Span<LineVertex> v, ref int n, Vector3[] start, Vector3[] end, uint front, uint back)
    {
        Vector3 inward = start[2] - ((start[0] + start[1]) / 2.0f);
        inward = Vector3.Normalize(inward with { Y = 0.0f }) * 16.0f;

        for (int i = 0; i < 2; i++)
        {
            start[i] += inward;
            end[i] += inward;
        }

        for (int i = 0; i < 3; i++)
        {
            int next = (i + 1) % 3;

            EmitTriRgba(v, ref n, start[i], start[next], end[i], front, front, back);
            EmitTriRgba(v, ref n, start[next], end[next], end[i], front, front, back);
        }

        EmitTriRgba(v, ref n, end[0], end[1], end[2], back, back, back);
    }

    // Triangle emitter with per-vertex colours - same fast-path as EmitTri,
    // just with three independent colours.
    [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
    private static void EmitTriRgba(Span<LineVertex> v, ref int n,
                                    Vector3 a, Vector3 b, Vector3 c, uint ca, uint cb, uint cc)
    {
        int i = n;
        if ((uint)(i + 3) <= (uint)v.Length)
        {
            ref var v0 = ref Unsafe.Add(ref MemoryMarshal.GetReference(v), i);
            v0.Position = a; v0.Color = ca;
            ref var v1 = ref Unsafe.Add(ref v0, 1);
            v1.Position = b; v1.Color = cb;
            ref var v2 = ref Unsafe.Add(ref v0, 2);
            v2.Position = c; v2.Color = cc;
        }
        n = i + 3;
    }

    // ============================================ triangle (solid) geometry

    // Solid translucent box (12 triangles) - winding is irrelevant, the
    // triangle pass is CullNone. With a viewer, only the faces that look at
    // it are emitted, as back-face culling would keep them. Shaded, neighboring
    // sides differ in brightness, so the box shows its shape; the shades
    // belong to its own sides and turn with it.
    [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
    private static void EmitSolidBox(Span<LineVertex> v, ref int n, Matrix4x4 m,
                                     Vector3 he, uint color, Vector3? viewer = null, bool isShaded = false)
    {
        Vector3 C(float x, float y, float z) =>
            Vector3.Transform(new Vector3(x * he.X, y * he.Y, z * he.Z), m);

        Vector3 c000 = C(-1, -1, -1), c100 = C(1, -1, -1), c110 = C(1, 1, -1), c010 = C(-1, 1, -1);
        Vector3 c001 = C(-1, -1, 1),  c101 = C(1, -1, 1),  c111 = C(1, 1, 1),  c011 = C(-1, 1, 1);
        var centre = m.Translation;

        void Face(Span<LineVertex> v, ref int n, Vector3 a, Vector3 b, Vector3 c, Vector3 d, float shade)
        {
            var faceCentre = (a + b + c + d) * 0.25f;

            if (viewer is { } eye && Vector3.Dot(faceCentre - centre, faceCentre - eye) >= 0.0f)
                return;

            Quad(v, ref n, a, b, c, d, isShaded ? Darken(color, shade) : color);
        }

        Face(v, ref n, c000, c100, c110, c010, 0.83f);  // -Z
        Face(v, ref n, c101, c001, c011, c111, 0.83f);  // +Z
        Face(v, ref n, c001, c000, c010, c011, 0.9f);  // -X
        Face(v, ref n, c100, c101, c111, c110, 0.9f);  // +X
        Face(v, ref n, c000, c001, c101, c100, 0.78f);  // -Y
        Face(v, ref n, c010, c110, c111, c011, 1.0f);  // +Y
    }

    // Keeps the opacity.
    private static uint Darken(uint color, float factor)
    {
        uint r = (uint)((color & 0xFF) * factor);
        uint g = (uint)(((color >> 8) & 0xFF) * factor);
        uint b = (uint)(((color >> 16) & 0xFF) * factor);
        return r | (g << 8) | (b << 16) | (color & 0xFF000000u);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
    private static void Quad(Span<LineVertex> v, ref int n,
                             Vector3 a, Vector3 b, Vector3 c, Vector3 d, uint color)
    {
        EmitTri(v, ref n, a, b, c, color);
        EmitTri(v, ref n, a, c, d, color);
    }

    // Only the triangles that look at the viewer, as back-face culling would keep them.
    private static void EmitSolidSphere(Span<LineVertex> v, ref int n, Vector3 centre, float radius, uint color, Vector3 viewer)
    {
        var triangles = UnitSphere.Range.Triangles;

        for (int i = 0; i < triangles.Length; i += 3)
        {
            var a = centre + triangles[i] * radius;
            var b = centre + triangles[i + 1] * radius;
            var c = centre + triangles[i + 2] * radius;
            var triangleCentre = (a + b + c) * (1.0f / 3.0f);

            if (Vector3.Dot(triangleCentre - centre, triangleCentre - viewer) >= 0.0f)
                continue;

            EmitTri(v, ref n, a, b, c, color);
        }
    }
    // Include cameras outside the visible rooms. Room traversal order breaks ties for duplicate numbers.
    private bool PathChanged(Level level, int sequence)
    {
        int count = 0;
        bool changed = sequence != _pathSequence;

        foreach (var room in level.Rooms)
        {
            if (room is null)
                continue;

            var objects = room.Objects;

            for (int i = 0; i < objects.Count; i++)
            {
                if (objects[i] is not FlybyCameraInstance camera || camera.Sequence != sequence)
                    continue;

                _sequenceCameras.Add(camera);
                var state = new PathCamera(camera.WorldPosition, camera.Number, camera.Flags, camera.Timer);

                if (count == _pathCameras.Count)
                {
                    _pathCameras.Add(state);
                    changed = true;
                }
                else if (_pathCameras[count] != state)
                {
                    _pathCameras[count] = state;
                    changed = true;
                }

                count++;
            }
        }

        if (count < _pathCameras.Count)
        {
            _pathCameras.RemoveRange(count, _pathCameras.Count - count);
            changed = true;
        }

        return changed;
    }

    private int PrepareFlybyPath(ICommandList commands, Level level, int sequence)
    {
        try
        {
            return UpdateFlybyPath(commands, level, sequence);
        }
        finally
        {
            _sequenceCameras.Clear();
        }
    }

    private int UpdateFlybyPath(ICommandList commands, Level level, int sequence)
    {
        if (!PathChanged(level, sequence))
            return _pathVertexCount;

        _pathSequence = -1;
        _pathVertexCount = 0;

        if (_pathCameras.Count >= 2)
        {
            var cameras = _sequenceCameras;

            // Stable insertion sort keeps equal camera numbers in room order.
            for (int i = 1; i < cameras.Count; i++)
            {
                var camera = cameras[i];
                int j = i;

                while (j > 0 && cameras[j - 1].Number > camera.Number)
                {
                    cameras[j] = cameras[j - 1];
                    j--;
                }

                cameras[j] = camera;
            }

            // Reuse triangle scratch space before the other overlays populate it.
            int maxVertices = checked((cameras.Count - 1) * FlybyPathSmoothness * 18);
            int bytes = checked(maxVertices * Stride);

            if (_triCpu.Length < bytes)
                _triCpu = new byte[bytes];

            var vertices = MemoryMarshal.Cast<byte, LineVertex>(_triCpu.AsSpan());
            _pathVertexCount = BuildFlybyPath(vertices, cameras, sequence);

            if (_pathVertexCount > _pathCapacity)
            {
                var buffer = _device.CreateBuffer(new BufferDesc(sizeBytes: bytes, usage: BufferUsage.DynamicVertex,
                    bindFlags: BufferBindFlags.Vertex, debugName: "FlybyPath"), ReadOnlySpan<byte>.Empty);

                if (_pathBuffer.IsValid)
                    _device.Destroy(_pathBuffer);

                _pathBuffer = buffer;
                _pathCapacity = maxVertices;
            }

            if (_pathVertexCount > 0)
                commands.UpdateBuffer(_pathBuffer, 0, _triCpu.AsSpan(0, _pathVertexCount * Stride));
        }

        _pathSequence = sequence;
        return _pathVertexCount;
    }

    private int BuildFlybyPath(Span<LineVertex> vertices, IReadOnlyList<FlybyCameraInstance> cameras, int sequence)
    {
        var startColor = MathC.GetRandomColorByIndex(sequence, 32, 0.7f);
        var endColor = MathC.GetRandomColorByIndex(sequence, 32, 0.3f);
        var positions = _pathPositions;
        positions.Clear();
        int count = 0;

        for (int i = 0; i < cameras.Count; i++)
        {
            positions.Add(cameras[i].WorldPosition);
            bool cut = FlybyPath.TryResolveCutTargetIndex(cameras, i, out int target);

            if (!cut && i < cameras.Count - 1)
                continue;

            if (positions.Count > 1)
            {
                var points = CatmullRomSpline.EvaluatePositions(positions, FlybyPathSmoothness, _pathPoints);

                for (int j = 0; j < points.Count - 1; j++)
                {
                    uint color = PackRgba(Vector4.Lerp(startColor, endColor, j / (float)points.Count));
                    EmitPrismSegment(vertices, ref count, points[j], points[j + 1], FlybyPathThickness, color);
                }
            }

            positions.Clear();

            if (cut)
                i = target - 1;
        }

        return count;
    }
    // One spline segment as a triangular prism (6 triangles). The cross-section
    // is the legacy triangle: the spline point plus two points offset up-and-out.
    [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
    private static void EmitPrismSegment(Span<LineVertex> v, ref int n, Vector3 p0, Vector3 p1,
                                         float th, uint color)
    {
        Vector3 a0 = p0, a1 = p0 + new Vector3(th, th, th), a2 = p0 + new Vector3(-th, th, th);
        Vector3 b0 = p1, b1 = p1 + new Vector3(th, th, th), b2 = p1 + new Vector3(-th, th, th);

        EmitTri(v, ref n, a0, a1, b1, color);  EmitTri(v, ref n, b1, b0, a0, color);
        EmitTri(v, ref n, a2, a1, b1, color);  EmitTri(v, ref n, b1, b2, a2, color);
        EmitTri(v, ref n, a0, a2, b2, color);  EmitTri(v, ref n, b2, b0, a0, color);
    }

    private static void EmitFlybyPyramid(Span<LineVertex> v, ref int n, Span<LineVertex> triangles, ref int tn,
        FlybyCameraInstance camera, in RenderScene scene)
    {
        bool selected = scene.Highlighted?.SingleSelection == camera;
        bool highlighted = scene.Highlighted?.Contains(camera) == true;
        var tint = highlighted ? scene.SelectionTint : MathC.GetRandomColorByIndex(camera.Sequence, 32, 0.7f);
        tint.W *= Math.Min(1.0f, Vector3.Distance(camera.WorldPosition, scene.Camera.GetPosition()) / 512.0f);

        if (tint.W <= 0.0f)
            return;

        uint color = PackRgba(tint);
        var transform = camera.RotationPositionMatrix;
        float length = selected ? 1536.0f : 300.0f;
        float halfWidth = 100.0f;
        float halfHeight = 100.0f;

        if (selected)
        {
            halfWidth = MathF.Tan(Math.Clamp(camera.Fov, 1.0f, 179.0f) * (MathF.PI / 360.0f)) * length * 0.5f;
            halfHeight = MathF.Tan(80.0f * (MathF.PI / 360.0f)) * length * 0.5f;
        }
        else
        {
            float offset = scene.UseServiceSprites ? 1.7f : 1.2f;
            transform = Matrix4x4.CreateTranslation(0.0f, 0.0f, -offset * length) * Matrix4x4.CreateRotationY(MathF.PI) * transform;
        }

        var apex = transform.Translation;
        Span<Vector3> corners =
        [
            Vector3.Transform(new Vector3(-halfWidth, halfHeight, length), transform),
            Vector3.Transform(new Vector3(halfWidth, halfHeight, length), transform),
            Vector3.Transform(new Vector3(halfWidth, -halfHeight, length), transform),
            Vector3.Transform(new Vector3(-halfWidth, -halfHeight, length), transform)
        ];

        if (!selected)
        {
            for (int i = 0; i < corners.Length; i++)
                EmitTri(triangles, ref tn, apex, corners[i], corners[(i + 1) % corners.Length], color);

            EmitTri(triangles, ref tn, corners[0], corners[1], corners[2], color);
            EmitTri(triangles, ref tn, corners[0], corners[2], corners[3], color);
        }

        for (int i = 0; i < corners.Length; i++)
        {
            var start = corners[i];
            var end = corners[(i + 1) % corners.Length];

            for (int j = 0; j < 5; j++)
                Line(v, ref n, apex, Vector3.Lerp(start, end, j / 5.0f), color);

            if (selected)
                Line(v, ref n, start, end, color);
        }

        // The stripe marks the top edge even when the camera rolls.
        for (int i = 0; i < 8; i++)
        {
            float depth = 0.95f + 0.05f * (i / 7.0f);
            Line(v, ref n, Vector3.Lerp(apex, corners[0], depth), Vector3.Lerp(apex, corners[1], depth), color);
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
    private static void EmitTri(Span<LineVertex> v, ref int n, Vector3 a, Vector3 b, Vector3 c, uint color)
    {
        int i = n;
        if ((uint)(i + 3) <= (uint)v.Length)
        {
            // Skip span bounds checks - the range fits.
            ref var v0 = ref System.Runtime.CompilerServices.Unsafe.Add(
                ref System.Runtime.InteropServices.MemoryMarshal.GetReference(v), i);
            v0.Position = a; v0.Color = color;
            ref var v1 = ref System.Runtime.CompilerServices.Unsafe.Add(ref v0, 1);
            v1.Position = b; v1.Color = color;
            ref var v2 = ref System.Runtime.CompilerServices.Unsafe.Add(ref v0, 2);
            v2.Position = c; v2.Color = color;
        }
        n = i + 3;
    }

    // ---- primitives ---------------------------------------------------------

    [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
    private static void Line(Span<LineVertex> v, ref int n, Vector3 a, Vector3 b, uint color)
    {
        int i = n;
        if ((uint)(i + 2) <= (uint)v.Length)
        {
            ref var v0 = ref System.Runtime.CompilerServices.Unsafe.Add(
                ref System.Runtime.InteropServices.MemoryMarshal.GetReference(v), i);
            v0.Position = a; v0.Color = color;
            ref var v1 = ref System.Runtime.CompilerServices.Unsafe.Add(ref v0, 1);
            v1.Position = b; v1.Color = color;
        }
        n = i + 2;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
    private static uint Rgb(float r, float g, float b)
    {
        uint ri = (uint)Math.Clamp((int)(r * 255f + 0.5f), 0, 255);
        uint gi = (uint)Math.Clamp((int)(g * 255f + 0.5f), 0, 255);
        uint bi = (uint)Math.Clamp((int)(b * 255f + 0.5f), 0, 255);
        return ri | (gi << 8) | (bi << 16) | (0xFFu << 24);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
    internal static uint PackRgba(Vector4 c)
    {
        uint r = (uint)Math.Clamp((int)(c.X * 255f + 0.5f), 0, 255);
        uint g = (uint)Math.Clamp((int)(c.Y * 255f + 0.5f), 0, 255);
        uint b = (uint)Math.Clamp((int)(c.Z * 255f + 0.5f), 0, 255);
        uint a = (uint)Math.Clamp((int)(c.W * 255f + 0.5f), 0, 255);
        return r | (g << 8) | (b << 16) | (a << 24);
    }
}
