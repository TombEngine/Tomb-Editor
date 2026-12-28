#nullable enable

using Keys = TombLib.Input.EditorKey;
using MouseButtons = TombLib.Input.PointerButtons;
using System;
using System.Drawing;
using System.Numerics;
using TombEditor.Rendering;
using TombEditor.Selection;
using TombEditor.Settings;
using TombLib;
using TombLib.Graphics;
using TombLib.LevelData;
using TombLib.Utils;
using TombLib.WPF.Controls.Rendering;

namespace TombEditor.Controls.Panel3D;

// Volumes under the pointer: the selection tool takes one also by its outline, and the outline shows it before the click.
internal partial class Panel3D
{
    // In pixels at a display scaling of 100%.
    private const float SelectedVolumeIconSize = 24.0f;
    private const float PointedVolumeLineWidth = 2.0f;
    private const float OutlineTolerance = 5.0f;

    // Where the pointer is while no button is held, or null while it is elsewhere or busy.
    private Point? _pointer;

    // The volume whose outline is lit.
    private VolumeInstance? _pointedVolume;

    // The volume that the last press took. The second press of a double click still means it, although its icon is smaller now and the handles of the gizmo can be there.
    private VolumeInstance? _pressedVolume;

    // Whether the volumes have an outline that the pointer can take. With Shift and Alt the selection tool turns and splits sectors.
    private bool CanTakeOutlines
        => _modes.Tool is { Tool: EditorToolType.Selection, ExtensionTool: null } && _modes.Action is null && !_viewport.FlyMode && _viewport.CameraPreview == CameraPreviewType.None &&
            ShowVolumes && _document.Value.Level.Settings.Engine.Objects.HasVolumes && (ModifierKeys & (Keys.Shift | Keys.Alt)) == Keys.None;

    // What a click takes: as DoPicking, and the volumes by their outline too. A handle of the gizmo and an icon come before an outline.
    private PickingResult? PickForClick(Point location, bool pickAnyRoom, bool skipObjects = false, bool onlyLooks = false)
    {
        Ray ray = GetRay(location.X, location.Y);
        PickingResult? result = DoPicking(ray, pickAnyRoom, skipObjects, onlyLooks);

        if (skipObjects || !CanTakeOutlines || result is PickingResultGizmo or PickingResultObject { IsMarker: true })
            return result;

        // The ray starts in front of the viewer.
        float nearest = result is PickingResultObject ? result.Distance + Vector3.Distance(_displayedCameraPosition, ray.Position) : float.PositiveInfinity;

        return PickOutline(ray, location, pickAnyRoom, nearest, checksSight: true) ?? result;
    }

    // The volume with the nearest place of an outline at the pointer that nothing solid hides.
    private PickingResultObject? PickOutline(Ray ray, Point location, bool pickAnyRoom, float nearest, bool checksSight)
    {
        var pointer = new Vector2(location.X, location.Y);
        float tolerance = OutlineTolerance * RenderingDpi.GetScale(this);
        var outline = new VolumeOutline(_viewProjection, _displayedCameraPosition, new Vector2(ClientSize.Width, ClientSize.Height));
        Room? selectedRoom = _selection.Value.Room;
        VolumeInstance? found = null;
        Span<Vector3> places = stackalloc Vector3[VolumeOutline.EdgeCount];

        foreach (Room room in _visibility.VisibleRooms)
        {
            if (!pickAnyRoom && room != selectedRoom)
                continue;

            for (int i = 0; i < room.Objects.Count; i++)
            {
                if (room.Objects[i] is not VolumeInstance volume)
                    continue;

                foreach (Vector3 place in places[..outline.FindPlaces(volume, ray, pointer, tolerance, places)])
                {
                    float distance = Vector3.Distance(_displayedCameraPosition, place);

                    // Two edges at the same place stay in the order of the room.
                    if (distance >= nearest || (checksSight && !IsInSight(place, distance)))
                        continue;

                    nearest = distance;
                    found = volume;
                }
            }
        }

        return found is null ? null : new PickingResultObject(nearest, found);
    }

    // Whether no face of a room and no model stands before a place. An edge often lies on a floor or a wall, which does not hide it.
    private bool IsInSight(Vector3 place, float distance)
    {
        var ray = new Ray(_displayedCameraPosition, (place - _displayedCameraPosition) / distance);
        float limit = distance - 8.0f - (distance * 0.001f);

        if (limit <= 0.0f)
            return true;

        LevelSettings settings = _document.Value.Level.Settings;

        foreach (Room room in _visibility.VisibleRooms)
        {
            // Hidden rooms are drawn faded, so what is behind them is seen.
            bool isFaded = DisablePickingForHiddenRooms && room.Properties.Hidden;

            if (!isFaded && room.RoomPicker.RayIntersectsGeometry(new Ray(ray.Position - room.WorldPos, ray.Direction), limit) is not null)
                return false;

            for (int i = 0; i < room.Objects.Count; i++)
            {
                float nearest = limit;

                if (TryPickModel(room.Objects[i], settings, ray, ref nearest) == ModelPick.Hit)
                    return false;
            }
        }

        return true;
    }

    // The volume that a click would select now. One that is selected already has the gizmo.
    private VolumeInstance? FindPointedVolume()
    {
        if (_pointer is not { } location || PressedButtons != MouseButtons.None || !CanTakeOutlines)
            return null;

        bool pickAnyRoom = _settings.Get(ViewportSettings.SelectObjectsInAnyRoom);
        Ray ray = GetRay(location.X, location.Y);

        // Most of the time no volume is near, and then the rest of the level is not asked.
        if (!IsVolumeNear(ray, location, pickAnyRoom))
            return null;

        if (CanUseGizmo() && _gizmo?.DoPicking(ray) is not null)
            return null;

        if (ShowGhostBlocks && _selection.Value.Object is GhostBlockInstance { Editable: true } ghost && PickGhostBlockHandle(ghost, ray, float.PositiveInfinity, selects: false) is not null)
            return null;

        return PickForClick(location, pickAnyRoom, onlyLooks: true) is PickingResultObject { ObjectInstance: VolumeInstance volume } && !_highlightedObjects.Contains(volume) ? volume : null;
    }

    private bool IsVolumeNear(Ray ray, Point location, bool pickAnyRoom)
    {
        if (PickOutline(ray, location, pickAnyRoom, float.PositiveInfinity, checksSight: false) is not null)
            return true;

        var projection = new BillboardProjection(_viewProjection);
        Level level = _document.Value.Level;
        Room? selectedRoom = _selection.Value.Room;

        foreach (Room room in _visibility.VisibleRooms)
        {
            if (!pickAnyRoom && room != selectedRoom)
                continue;

            for (int i = 0; i < room.Objects.Count; i++)
            {
                if (room.Objects[i] is VolumeInstance && TryPickServiceObject(room.Objects[i], level, ray, null, projection) is not null)
                    return true;
            }
        }

        return false;
    }

    // Returns whether the view has to be drawn again.
    private bool MovePointer(Point? location)
    {
        VolumeInstance? shown = _pointedVolume;

        _pointer = location;
        _pointedVolume = FindPointedVolume();

        return _pointedVolume != shown;
    }

    // Whether a press is the second one of a double click on the volume that the first one selected.
    private bool IsSecondPress(int clicks)
        => clicks > 1 && ModifierKeys == Keys.None && _pressedVolume is { Room: not null } volume && _selection.Value.Object == volume;
}
