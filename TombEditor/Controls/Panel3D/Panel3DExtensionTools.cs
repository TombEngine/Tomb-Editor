#nullable enable

using System;
using System.Drawing;
using System.Numerics;
using TombEditor.Controls.Panel3D.Gestures;
using TombEditor.ExtensionHosting;
using TombEditor.Extensions;
using TombEditor.Features.Panel3D.ObjectBrush;
using TombEditor.Selection;
using TombEditor.Settings;
using TombLib;
using TombLib.Graphics;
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
        PickingResult? picking = PickForTool(tool.Tool, ray, allRooms || _settings.Get(ViewportSettings.SelectObjectsInAnyRoom));

        if (picking is null)
        {
            // As with every tool, a click beside the rooms deselects.
            _noSelectionConfirm = true;
            _startMousePosition = location;
            return;
        }

        if (CreateToolPoint(tool.Tool, shape, ray, picking) is not { } point)
            return;

        Room room = GetRoom(picking);

        if (!allRooms && room != _selection.Value.Room)
        {
            if (!_settings.Get(ViewportSettings.AutoswitchCurrentRoom))
                return;

            SelectRoom(room);
        }

        ToolPoint? FindPoint(Point next)
            => PickToolPoint(tool.Tool, shape, next);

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

        ToolPoint? point = shape is null ? null : PickToolPoint(tool.Tool, shape, location);

        HighlightPatch(shape is SectorPatch patch && point is not null ? SectorPatchGesture.GetBlock(patch, point, point) : SectorSelection.None);

        if (isChanged || (shape is FloorBrush && point is not null))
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

    private ToolPoint? PickToolPoint(LevelTool tool, ToolShape? shape, Point location)
    {
        Ray ray = GetRay(location.X, location.Y);

        return PickForTool(tool, ray, tool.AllRooms) is { } picking ? CreateToolPoint(tool, shape, ray, picking) : null;
    }

    private PickingResult? PickForTool(LevelTool tool, Ray ray, bool anyRoom)
        => DoPicking(ray, anyRoom, skipObjects: !tool.Targets.HasFlag(ToolTargets.Objects), onlyLooks: true);

    private ToolPoint? CreateToolPoint(LevelTool tool, ToolShape? shape, Ray ray, PickingResult picking)
    {
        if (picking is PickingResultSector && !tool.Targets.HasFlag(ToolTargets.Sectors))
            return null;

        if (shape is FloorBrush)
            return PlaceToolBrush(ray, picking);

        return DescribePoint(ray, picking);
    }

    private ToolPoint DescribePoint(Ray ray, PickingResult picking)
    {
        Room room = GetRoom(picking);
        Vector3 position = ray.Position + (ray.Direction * picking.Distance);
        Vector3 inRoom = position - room.WorldPos;
        var sector = picking as PickingResultSector;

        return new ToolPoint
        {
            Room = _ids.GetId(room),
            Position = position,
            PositionInRoom = inRoom,
            SectorX = sector?.Pos.X ?? (int)MathF.Floor(inRoom.X / Level.SectorSizeUnit),
            SectorZ = sector?.Pos.Y ?? (int)MathF.Floor(inRoom.Z / Level.SectorSizeUnit),
            Face = sector is null ? null : GetFaceName(sector),
            Object = picking is PickingResultObject { ObjectInstance: { } instance } ? _ids.GetId(instance) : null
        };
    }

    // Lays the brush of a tool on the floor, as the one for objects: also from the side of a step.
    private ToolPoint? PlaceToolBrush(Ray ray, PickingResult picking)
    {
        if (picking is not PickingResultSector { BelongsToFloor: true } sector)
            return null;

        Room room = sector.Room;
        Vector3 inRoom = ray.Position + (ray.Direction * picking.Distance) - room.WorldPos;

        if (!sector.Face.IsFloor())
        {
            if (BrushFloor.GetHeight(room, new Vector2(inRoom.X, inRoom.Z)) is not { } height)
                return null;

            inRoom.Y = height;
        }

        SetBrushCursor(inRoom + room.WorldPos, room);

        return new ToolPoint
        {
            Room = _ids.GetId(room),
            Position = inRoom + room.WorldPos,
            PositionInRoom = inRoom,
            SectorX = (int)MathF.Floor(inRoom.X / Level.SectorSizeUnit),
            SectorZ = (int)MathF.Floor(inRoom.Z / Level.SectorSizeUnit),
            Face = LevelFace.Floor
        };
    }

    private static LevelFace? GetFaceName(PickingResultSector picking)
    {
        RoomFaces faces = picking.Room.Drawn;

        return faces.TryGet(new FaceId(picking.Pos.X, picking.Pos.Y, picking.Face), out RoomFace drawn) ? SectorFaces.GetName(faces, drawn, picking.Face) : null;
    }

    private static Room GetRoom(PickingResult picking)
        => picking is PickingResultSector sector ? sector.Room : ((PickingResultObject)picking).ObjectInstance.Room;
}
