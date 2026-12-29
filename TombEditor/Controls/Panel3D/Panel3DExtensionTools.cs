#nullable enable

using System;
using System.Drawing;
using System.Numerics;
using TombEditor.Controls.Panel3D.Gestures;
using TombEditor.ExtensionHosting;
using TombEditor.Extensions;
using TombEditor.Features.Panel3D.ObjectBrush;
using TombEditor.Rendering;
using TombEditor.Selection;
using TombEditor.Settings;
using TombLib;
using TombLib.Extensions;
using TombLib.Graphics;
using TombLib.Input;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums.Extensions;

namespace TombEditor.Controls.Panel3D;

// The tools of the extensions, which take the left button as the ones of the editor do.
internal partial class Panel3D
{
    // How strongly the brush of a tool covers the floor.
    private const float ToolBrushDensity = 0.25f;

    // The shape at the last move of the pointer without a button.
    private ToolShape? _shownToolShape;

    // What comes before a tool: the gizmo, which is drawn over everything, and an object that waits for its place.
    private bool IsPressForTool(Point location)
        => _modes.Action is null && (!CanUseGizmo() || _gizmo?.DoPicking(GetRay(location.X, location.Y)) is null);

    private void PressExtensionTool(ExtensionTool tool, Point location)
    {
        bool allRooms = tool.Tool.AllRooms;
        ToolShape? shape = tool.Shape;

        // The tool can have lost its patch since the last move of the pointer.
        if (shape is not SectorPatch)
            HighlightPatch(SectorSelection.None);

        Ray ray = GetRay(location.X, location.Y);
        PickingResult? picking = PickTargets(tool.Tool.Targets, ray, allRooms || _settings.Get(ViewportSettings.SelectObjectsInAnyRoom));

        if (picking is null)
        {
            // As with every tool, a click beside the rooms deselects.
            _noSelectionConfirm = true;
            _startMousePosition = location;
            return;
        }

        if (CreateToolPoint(tool, shape, ray, picking) is not { } point)
            return;

        Room room = GetRoom(picking);

        if (!allRooms && room != _selection.Value.Room)
        {
            if (!_settings.Get(ViewportSettings.AutoswitchCurrentRoom))
                return;

            SelectRoom(room);
        }

        ToolPoint? FindPoint(Point next)
        {
            Ray way = GetRay(next.X, next.Y);

            if (tool.Tool.KeepsPress)
                return point with { Ray = new ViewRay(way.Position, way.Direction), HeldKeys = GetHeldKeys() };

            return PickTargets(tool.Tool.Targets, way, allRooms) is { } pointed ? CreateToolPoint(tool, shape, way, pointed) : null;
        }

        bool IsChosen()
            => _modes.Tool.ExtensionTool == tool && (allRooms || _selection.Value.Room == room);

        BeginGesture(shape is SectorPatch patch
            ? new SectorPatchGesture(_strokes, tool, patch, point, FindPoint, IsChosen, _selection, room)
            : new ExtensionToolGesture(_strokes, tool, shape, point, FindPoint, IsChosen));
    }

    // Shows the shape of the tool under the pointer before the press. When the tool has lost its shape, the one that was shown goes away.
    private void HoverExtensionTool(ExtensionTool tool, Point location)
    {
        ToolShape? shape = tool.Shape;
        bool isChanged = shape != _shownToolShape;

        _shownToolShape = shape;

        Ray ray = shape is null ? default : GetRay(location.X, location.Y);
        var sector = shape is null ? null : PickTargets(tool.Tool.Targets, ray, tool.Tool.AllRooms) as PickingResultSector;

        HighlightPatch(shape is SectorPatch patch && sector is not null ? SectorPatchGesture.GetBlock(patch, sector.Pos, sector.Pos) : SectorSelection.None);

        bool isPlaced = shape is FloorBrush && sector is not null && PlaceToolBrush(ray, sector) is not null;

        if (isChanged || isPlaced)
            Invalidate();
    }

    private void HighlightPatch(SectorSelection sectors)
    {
        ISelectionService selection = _selection.Value;

        if (selection.HighlightedSectors != sectors)
            selection.HighlightSectors(sectors);
    }

    // The brush of the stroke that runs, or of the chosen tool.
    private (int Shape, Vector4 Center, Vector4 Color, float Rotation)? BuildToolBrushOverlay(ExtensionTool tool)
    {
        ToolShape? current = _gesture is ExtensionToolGesture stroke ? stroke.Shape : tool.Shape;

        if (current is not FloorBrush brush || _viewport.CameraPreview != CameraPreviewType.None || _brushCursorPosition is not { } cursor)
            return null;

        ObjectBrushShape shape = brush.IsSquare ? ObjectBrushShape.Square : ObjectBrushShape.Circle;

        return ((int)shape + 1, new Vector4(cursor, brush.Radius), new Vector4(Vector3.One, ToolBrushDensity), -1.0f);
    }

    // What a ray hits first of what a tool or a search does not work through.
    private PickingResult? PickTargets(ToolTargets targets, Ray ray, bool anyRoom, Room[]? rooms = null)
    {
        AddedFacePicking addedFaces = RenderScene.GetDrawKind(_modes.Mode, View.Brush.ShowTextures) == RenderScene.RoomDrawKind.Geometry
            ? AddedFacePicking.None
            : targets.HasFlag(ToolTargets.AddedFaces) ? AddedFacePicking.All : AddedFacePicking.Covering;

        return DoPicking(ray, anyRoom, skipObjects: !targets.HasFlag(ToolTargets.Objects), onlyLooks: true, rooms, addedFaces);
    }

    private static bool IsTarget(ToolTargets targets, PickingResult picking) => picking switch
    {
        PickingResultAddedFace { Added.Group.CoversFace: false } => targets.HasFlag(ToolTargets.AddedFaces),
        PickingResultSector => targets.HasFlag(ToolTargets.Sectors),
        _ => targets.HasFlag(ToolTargets.Objects)
    };

    private ToolPoint? CreateToolPoint(ExtensionTool tool, ToolShape? shape, Ray ray, PickingResult picking)
    {
        if (!IsTarget(tool.Tool.Targets, picking))
            return null;

        ToolPoint? point = shape is not FloorBrush
            ? DescribePoint(ray, picking, tool.ExtensionId)
            : picking is PickingResultSector sector && PlaceToolBrush(ray, sector) is { } position ? DescribeBrushPoint(ray, sector, position, tool.ExtensionId) : null;

        return point is null ? null : point with { HeldKeys = GetHeldKeys() };
    }

    private ToolPoint DescribePoint(Ray ray, PickingResult picking, string extension)
    {
        Room room = GetRoom(picking);
        Vector3 position = ray.Position + (ray.Direction * picking.Distance);
        Vector3 inRoom = position - room.WorldPos;
        var sector = picking as PickingResultSector;

        var point = new ToolPoint
        {
            Room = _ids.GetId(room),
            Position = position,
            PositionInRoom = inRoom,
            SectorX = sector?.Pos.X ?? (int)MathF.Floor(inRoom.X / Level.SectorSizeUnit),
            SectorZ = sector?.Pos.Y ?? (int)MathF.Floor(inRoom.Z / Level.SectorSizeUnit),
            Face = sector is null ? null : GetFaceName(sector),
            Object = picking is PickingResultObject { ObjectInstance: { } instance } ? _ids.GetId(instance) : null,
            Normal = picking is PickingResultObject { ObjectInstance: { } model } ? GetModelNormal(model, ray) : null,
            Ray = new ViewRay(ray.Position, ray.Direction)
        };

        return sector is null ? point : DescribeFace(point, sector, ray, extension);
    }

    private ToolPoint DescribeBrushPoint(Ray ray, PickingResultSector sector, Vector3 position, string extension)
    {
        Vector3 inRoom = position - sector.Room.WorldPos;
        bool isOnFloor = sector.Face.IsFloor();

        var point = new ToolPoint
        {
            Room = _ids.GetId(sector.Room),
            Position = position,
            PositionInRoom = inRoom,
            SectorX = isOnFloor ? sector.Pos.X : (int)MathF.Floor(inRoom.X / Level.SectorSizeUnit),
            SectorZ = isOnFloor ? sector.Pos.Y : (int)MathF.Floor(inRoom.Z / Level.SectorSizeUnit),
            Face = LevelFace.Floor,
            Ray = new ViewRay(ray.Position, ray.Direction)
        };

        return isOnFloor ? DescribeFace(point, sector, ray, extension) : point;
    }

    private static ToolPoint DescribeFace(ToolPoint point, PickingResultSector sector, Ray ray, string extension)
        => PointedFace.Describe(point, sector.Room, new FaceId(sector.Pos.X, sector.Pos.Y, sector.Face), (sector as PickingResultAddedFace)?.Added, ray.Direction, extension);

    // Lays the brush of a tool on the floor, as the one for objects: also from the side of a step. Gives its middle in the level.
    private Vector3? PlaceToolBrush(Ray ray, PickingResultSector sector)
    {
        if (!sector.BelongsToFloor)
            return null;

        Room room = sector.Room;
        Vector3 position = ray.Position + (ray.Direction * sector.Distance);

        if (!sector.Face.IsFloor())
        {
            if (BrushFloor.GetHeight(room, new Vector2(position.X - room.WorldPos.X, position.Z - room.WorldPos.Z)) is not { } height)
                return null;

            position.Y = height + room.WorldPos.Y;
        }

        _brushCursorPosition = position;
        _brushCursorRoom = room;

        return position;
    }

    // Only for the object that was found, because the search needs just the distances.
    private Vector3? GetModelNormal(ObjectInstance instance, Ray ray)
    {
        LevelSettings settings = _document.Value.Level.Settings;
        float nearest = float.PositiveInfinity;

        return instance switch
        {
            StaticInstance model when settings.WadTryGetStatic(model.WadObjectId) is { } wadStatic
                && _wadGeometry.Picker.TryPick(wadStatic.Mesh, model.ObjectMatrix, ray, ref nearest, out Vector3 normal, HideTransparentFaces, BilinearFilter) => normal,
            ImportedGeometryInstance { Hidden: false, Model.LoadedModel: { } geometry } placed
                when geometry.TryPick(placed.ObjectMatrix, ray, ref nearest, out Vector3 normal, UsesAlphaTest(placed), BilinearFilter, HideTransparentFaces) => normal,
            _ => null
        };
    }

    private static HeldKeys GetHeldKeys()
    {
        EditorKey keys = ModifierKeys;

        return (keys.HasFlag(EditorKey.Shift) ? HeldKeys.Shift : HeldKeys.None)
            | (keys.HasFlag(EditorKey.Control) ? HeldKeys.Control : HeldKeys.None)
            | (keys.HasFlag(EditorKey.Alt) ? HeldKeys.Alt : HeldKeys.None);
    }

    private static LevelFace? GetFaceName(PickingResultSector picking)
    {
        RoomFaces faces = picking.Room.Drawn;

        return faces.TryGet(new FaceId(picking.Pos.X, picking.Pos.Y, picking.Face), out RoomFace drawn) ? SectorFaces.GetName(faces, drawn, picking.Face) : null;
    }

    private static Room GetRoom(PickingResult picking)
        => picking is PickingResultSector sector ? sector.Room : ((PickingResultObject)picking).ObjectInstance.Room;
}
