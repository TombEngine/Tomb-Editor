#nullable enable

using System;
using System.Numerics;
using TombEditor.ExtensionHosting;
using TombEditor.Extensions;
using TombEditor.Settings;
using TombEditor.Viewport;
using TombLib;
using TombLib.Graphics;
using TombLib.LevelData;

namespace TombEditor.Controls.Panel3D;

// What the extensions ask of the view.
internal partial class Panel3D : IShownView
{
    Camera? IShownView.Camera => Camera;

    bool IShownView.CanMoveCamera => Camera is not null && !_viewport.FlyMode && _viewport.CameraPreview == CameraPreviewType.None && _flybyPreview is null;

    void IShownView.PlaceCamera(Vector3 target, Vector2 rotation, float distance)
    {
        // Otherwise the view would glide on to where it was going.
        _movementTimer.Stop(force: true);

        Camera.Target = target;
        Camera.RotationX = Math.Clamp(rotation.X, Camera.MinRotationX, Camera.MaxRotationX);
        Camera.RotationY = rotation.Y;
        Camera.Distance = Math.Clamp(distance, Camera.MinDistance, Camera.MaxDistance);
        Invalidate();
    }

    void IShownView.AimCamera(Vector3 target)
        => MoveCameraTo(target);

    ToolPoint? IShownView.FindAt(Vector2 point)
        => FindPoint(point.X * ClientSize.Width, point.Y * ClientSize.Height);

    private int DropForExtensions(string[] files, System.Drawing.Point location)
        => _extensionDrops.Drop(files, () => FindPoint(location.X, location.Y));

    private ToolPoint? FindPoint(float x, float y)
    {
        if (!PrepareSearch())
            return null;

        // The frame of a camera that was just moved is not drawn yet.
        CollectVisibleRooms();

        Ray ray = GetRay(x, y);

        return DoPicking(ray, pickAnyRoom: true, onlyLooks: true) is { } picking ? DescribePoint(ray, picking) : null;
    }

    ToolPoint? IShownView.Find(Ray ray, Room? room)
    {
        if (!PrepareSearch())
            return null;

        Room[] rooms = room is not null ? [room] : [.. CollectShownRooms()];

        return DoPicking(ray, pickAnyRoom: true, onlyLooks: true, rooms: rooms) is { } picking ? DescribePoint(ray, picking) : null;
    }

    private bool PrepareSearch()
    {
        if (Camera is null || _selection.Value.Room is null || ClientSize is not { Width: > 0, Height: > 0 })
            return false;

        UpdateDisplayedCamera();

        return true;
    }
}
