#nullable enable

using System;
using System.Drawing;
using System.Numerics;
using TombEditor.Controls.Panel3D.Gestures;
using TombEditor.ExtensionHosting;
using TombEditor.Extensions;
using TombEditor.Selection;
using TombEditor.Settings;
using TombLib;
using TombLib.Graphics;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums.Extensions;
using TombLib.Utils;

namespace TombEditor.Controls.Panel3D;

// The tools of the extensions, which take the left button as the ones of the editor do.
internal partial class Panel3D
{
    // What comes before a tool: the gizmo, which is drawn over everything, and an object that waits for its place.
    private bool IsPressForTool(Point location)
        => _modes.Action is null && (!CanUseGizmo() || _gizmo?.DoPicking(GetRay(location.X, location.Y)) is null);

    private void PressExtensionTool(ExtensionTool tool, Point location)
    {
        bool allRooms = tool.Tool.AllRooms;
        Ray ray = GetRay(location.X, location.Y);
        PickingResult? picking = PickForTool(tool.Tool, ray, allRooms || _settings.Get(ViewportSettings.SelectObjectsInAnyRoom));

        if (picking is null)
        {
            // As with every tool, a click beside the rooms deselects.
            _noSelectionConfirm = true;
            _startMousePosition = location;
            return;
        }

        if (CreateToolPoint(tool.Tool, ray, picking) is not { } point)
            return;

        Room room = GetRoom(picking);

        if (!allRooms && room != _selection.Value.Room)
        {
            if (!_settings.Get(ViewportSettings.AutoswitchCurrentRoom))
                return;

            SelectRoom(room);
        }

        BeginGesture(new ExtensionToolGesture(
            _strokes,
            tool,
            point,
            next => PickToolPoint(tool.Tool, next),
            () => _modes.Tool.ExtensionTool == tool && (allRooms || _selection.Value.Room == room)));
    }

    private ToolPoint? PickToolPoint(LevelTool tool, Point location)
    {
        Ray ray = GetRay(location.X, location.Y);

        return PickForTool(tool, ray, tool.AllRooms) is { } picking ? CreateToolPoint(tool, ray, picking) : null;
    }

    private PickingResult? PickForTool(LevelTool tool, Ray ray, bool anyRoom)
        => DoPicking(ray, anyRoom, skipObjects: !tool.Targets.HasFlag(ToolTargets.Objects), onlyLooks: true);

    private ToolPoint? CreateToolPoint(LevelTool tool, Ray ray, PickingResult picking)
    {
        if (picking is PickingResultSector && !tool.Targets.HasFlag(ToolTargets.Sectors))
            return null;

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
            Surface = sector is null ? null : sector.Face.IsFloor() ? ToolSurface.Floor : sector.Face.IsCeiling() ? ToolSurface.Ceiling : ToolSurface.Wall,
            Object = picking is PickingResultObject { ObjectInstance: { } instance } ? _ids.GetId(instance) : null
        };
    }

    private static Room GetRoom(PickingResult picking)
        => picking is PickingResultSector sector ? sector.Room : ((PickingResultObject)picking).ObjectInstance.Room;
}
