#nullable enable

using System;
using System.Collections.Generic;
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

    ToolPoint? IShownView.FindAt(Vector2 point, ToolTargets targets, string extension)
    {
        if (!PrepareSearch())
            return null;

        // The frame of a camera that was just moved is not drawn yet.
        CollectVisibleRooms();

        return Find(GetRay(point.X * ClientSize.Width, point.Y * ClientSize.Height), targets, extension, rooms: null);
    }

    ToolPoint?[] IShownView.Find(IReadOnlyList<Ray> rays, Room? room, ToolTargets targets, string extension)
    {
        var points = new ToolPoint?[rays.Count];

        if (!PrepareSearch())
            return points;

        Room[] rooms = room is not null ? [room] : [.. CollectShownRooms()];

        for (int i = 0; i < points.Length; i++)
            points[i] = Find(rays[i], targets, extension, rooms);

        return points;
    }

    private ToolPoint? Find(Ray ray, ToolTargets targets, string extension, Room[]? rooms)
        => PickTargets(targets, ray, anyRoom: true, rooms) is { } picking && IsTarget(targets, picking) ? DescribePoint(ray, picking, extension) : null;

    private bool PrepareSearch()
    {
        if (Camera is null || _selection.Value.Room is null || ClientSize is not { Width: > 0, Height: > 0 })
            return false;

        UpdateDisplayedCamera();

        return true;
    }
}
