#nullable enable

using Keys = TombLib.Input.EditorKey;
using MouseButtons = TombLib.Input.PointerButtons;
using System;
using System.Collections.Generic;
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

// Volumes under the pointer: the selection tool takes one also by its outline, and the outline shows it before the click. The box of an emitter that shows without its model does the same.
internal partial class Panel3D
{
    // In pixels at a display scaling of 100%.
    private const float SelectedVolumeIconSize = 24.0f;
    private const float PointedVolumeLineWidth = 2.0f;
    private const float OutlineTolerance = 5.0f;

    // Where the pointer is while no button is held, or null while it is elsewhere or busy.
    private Point? _pointer;

    // The volume whose outline is lit, or the emitter whose box is shown.
    private PositionBasedObjectInstance? _pointedObject;

    // Whether the view changed since the last frame, so that the next one has to look for the pointed object.
    private bool _isPointedObjectOld = true;

    // What the pointer could take when the pointed object was looked for.
    private (bool Outlines, bool HiddenModels) _takenAtPointer;

    // The places of outlines at the pointer, only filled while one is picked.
    private readonly List<OutlinePlace> _outlinePlaces = [];

    // The volume that the last press took. The second press of a double click still means it, although its icon is smaller now and the handles of the gizmo can be there.
    private VolumeInstance? _pressedVolume;

    // How often a ray went through all visible rooms, which is slow in a large level.
    internal int LevelPickCount { get; private set; }

    // Whether the volumes have an outline that the pointer can take. With Shift and Alt the selection tool turns and splits sectors.
    private bool CanTakeOutlines
        => _modes.Tool is { Tool: EditorToolType.Selection, ExtensionTool: null } && _modes.Action is null && !_viewport.FlyMode && _viewport.CameraPreview == CameraPreviewType.None &&
            ShowVolumes && _document.Value.Level.Settings.Engine.Objects.HasVolumes && (ModifierKeys & (Keys.Shift | Keys.Alt)) == Keys.None;

    // Whether the object brushes go on past the objects, which are not picked then. With Alt a press picks the kind of an object for them.
    private bool PaintsPastObjects
        => _modes.Mode == EditorMode.ObjectPlacement && _modes.Tool.Tool != EditorToolType.Selection && !ModifierKeys.HasFlag(Keys.Alt);

    // Whether a click selects an emitter by its box.
    private bool CanTakeHiddenModels
        => _levelRenderer is { HiddenModels.Count: > 0 } && ShowMoveables && !_viewport.FlyMode && _viewport.CameraPreview == CameraPreviewType.None &&
            _modes.Tool.ExtensionTool is null && !PaintsPastObjects && !ModifierKeys.HasFlag(Keys.Alt);

    private (bool Outlines, bool HiddenModels) TakenAtPointer
        => (CanTakeOutlines, CanTakeHiddenModels);

    /// <inheritdoc/>
    public override void Invalidate()
    {
        // Something changed, maybe the camera, the level or the selection, so the next frame looks for the object again.
        _isPointedObjectOld = true;
        base.Invalidate();
    }

    // What a click takes: as DoPicking, and the volumes by their outline too. An outline follows the setting that keeps a click in the present room, also where an icon does not.
    private PickingResult? PickForClick(Point location, bool pickAnyRoom, bool skipObjects = false)
    {
        Ray ray = GetRay(location.X, location.Y);
        PickingResult? result = DoPicking(ray, pickAnyRoom, skipObjects);

        if (skipObjects || !CanTakeOutlines)
            return result;

        CollectOutlinePlaces(ray, location, pickAnyRoom && _settings.Get(ViewportSettings.SelectObjectsInAnyRoom));

        return AddOutline(ray, result);
    }

    // Finds the places of all outlines at the pointer, whether something hides them or not.
    private void CollectOutlinePlaces(Ray ray, Point location, bool pickAnyRoom)
    {
        _outlinePlaces.Clear();

        var pointer = new Vector2(location.X, location.Y);
        float tolerance = OutlineTolerance * RenderingDpi.GetScale(this);
        var outline = new VolumeOutline(_viewProjection, _displayedCameraPosition, new Vector2(ClientSize.Width, ClientSize.Height));
        Room? selectedRoom = _selection.Value.Room;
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
                    _outlinePlaces.Add(new OutlinePlace(volume, place, Vector3.Distance(_displayedCameraPosition, place), _outlinePlaces.Count));
            }
        }
    }

    // Takes the nearest of the collected places that is in sight, unless something comes before it: a handle of the gizmo, an icon, or a nearer object.
    private PickingResult? AddOutline(Ray ray, PickingResult? result)
    {
        if (result is not (PickingResultGizmo or PickingResultObject { IsMarker: true }))
        {
            // The ray starts in front of the viewer.
            float limit = result is PickingResultObject ? result.Distance + Vector3.Distance(_displayedCameraPosition, ray.Position) : float.PositiveInfinity;
            Room? hiding = null;

            // Two edges at the same place stay in the order of the level.
            _outlinePlaces.Sort(static (a, b) => a.Distance != b.Distance ? a.Distance.CompareTo(b.Distance) : a.Order.CompareTo(b.Order));

            foreach (OutlinePlace place in _outlinePlaces)
            {
                if (place.Distance >= limit)
                    break;

                if (!IsInSight(place.Position, place.Distance, ref hiding))
                    continue;

                result = new PickingResultObject(place.Distance, place.Volume);
                break;
            }
        }

        // The volumes would keep a closed level in memory.
        _outlinePlaces.Clear();

        return result;
    }

    // Whether no face of a room and no model stands before a place. An edge often lies on a floor or a wall, which does not hide it.
    // What hid the last place mostly hides the next one too, so that room is asked first.
    private bool IsInSight(Vector3 place, float distance, ref Room? hiding)
    {
        var ray = new Ray(_displayedCameraPosition, (place - _displayedCameraPosition) / distance);
        float limit = distance - 8.0f - (distance * 0.001f);

        if (limit <= 0.0f)
            return true;

        if (hiding is not null && Hides(hiding, ray, limit))
            return false;

        LevelPickCount++;

        foreach (Room room in _visibility.VisibleRooms)
        {
            if (room == hiding || !Hides(room, ray, limit))
                continue;

            hiding = room;
            return false;
        }

        return true;
    }

    private bool Hides(Room room, Ray ray, float limit)
    {
        // Hidden rooms are drawn faded, so what is behind them is seen.
        bool isFaded = DisablePickingForHiddenRooms && room.Properties.Hidden;

        if (!isFaded && room.RoomPicker.RayIntersectsGeometry(new Ray(ray.Position - room.WorldPos, ray.Direction), limit) is not null)
            return true;

        LevelSettings settings = _document.Value.Level.Settings;

        for (int i = 0; i < room.Objects.Count; i++)
        {
            float nearest = limit;

            // The box of an emitter is only a mark, and what is behind it is seen.
            if (room.Objects[i] is MoveableInstance moveable && _levelRenderer?.HiddenModels.Contains(moveable) == true)
                continue;

            if (TryPickModel(room.Objects[i], settings, ray, ref nearest, out _) == ModelPick.Hit)
                return true;
        }

        return false;
    }

    // The volume, or the emitter without its model, that a click would select now. One that is selected already has the gizmo.
    private PositionBasedObjectInstance? FindPointedObject()
    {
        _takenAtPointer = TakenAtPointer;

        if (_pointer is not { } location || PressedButtons != MouseButtons.None)
            return null;

        (bool takesOutlines, bool takesHiddenModels) = _takenAtPointer;

        if (!takesOutlines && !takesHiddenModels)
            return null;

        bool pickAnyRoom = _settings.Get(ViewportSettings.SelectObjectsInAnyRoom);
        Ray ray = GetRay(location.X, location.Y);

        if (takesOutlines)
            CollectOutlinePlaces(ray, location, pickAnyRoom);

        // Most of the time nothing is near, and then the rest of the level is not asked.
        bool isNear = (takesOutlines && (_outlinePlaces.Count > 0 || IsVolumeIconNear(ray, pickAnyRoom))) ||
            (takesHiddenModels && _levelRenderer!.HiddenModels.IsAnyHit(_document.Value.Level.Settings, ray));

        if (!isNear)
            return null;

        bool isHandle = (CanUseGizmo() && _gizmo?.DoPicking(ray) is not null) ||
            (ShowGhostBlocks && _selection.Value.Object is GhostBlockInstance { Editable: true } ghost && PickGhostBlockHandle(ghost, ray, float.PositiveInfinity, selects: false) is not null);

        if (isHandle)
        {
            _outlinePlaces.Clear();
            return null;
        }

        PositionBasedObjectInstance? pointed = AddOutline(ray, DoPicking(ray, pickAnyRoom, onlyLooks: true)) is not PickingResultObject picked ? null : picked.ObjectInstance switch
        {
            VolumeInstance volume when takesOutlines => volume,
            MoveableInstance moveable when takesHiddenModels && _levelRenderer!.HiddenModels.Contains(moveable) => moveable,
            _ => null
        };

        return pointed is not null && !_highlightedObjects.Contains(pointed) ? pointed : null;
    }

    private bool IsVolumeIconNear(Ray ray, bool pickAnyRoom)
    {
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
        PositionBasedObjectInstance? shown = _pointedObject;

        _pointer = location;
        _pointedObject = FindPointedObject();

        return _pointedObject != shown;
    }

    // Whether a press is the second one of a double click on the volume that the first one selected.
    private bool IsSecondPress(int clicks)
        => clicks > 1 && ModifierKeys == Keys.None && _pressedVolume is { Room: not null } volume && _selection.Value.Object == volume;

    // A place of an outline near the pointer. The order decides between equal distances.
    private readonly record struct OutlinePlace(VolumeInstance Volume, Vector3 Position, float Distance, int Order);
}
