#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using TombEditor.ExtensionHosting;
using TombEditor.Extensions;
using TombEditor.Rendering;
using TombEditor.Settings;
using TombEditor.Viewport;
using TombLib;
using TombLib.Extensions;
using TombLib.Graphics;
using TombLib.LevelData;

namespace TombEditor.Controls.Panel3D;

// What the extensions ask of the view.
internal partial class Panel3D : IShownView
{
    private const float MinCameraDistance = 100.0f;
    private const float MaxCameraDistance = 1000000.0f;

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
        => FindPoint(point.X * ClientSize.Width, point.Y * ClientSize.Height, targets, extension);

    ExtensionPicture? IShownView.Draw(PictureOrder order)
    {
        // The view could not start the graphics, or lost them. Then it keeps its renderer, which cannot draw any more.
        if (_levelRenderer is null || RenderingError is not null || Camera is null || _selection.Value.Room is not { } selected)
            return null;

        Camera camera = order.Camera is { } given
            ? new ArcBallCamera(given.Target, given.Rotation.X, given.Rotation.Y, -MathF.PI / 2.0f, MathF.PI / 2.0f, Math.Clamp(given.Distance, MinCameraDistance, MaxCameraDistance),
                MinCameraDistance, MaxCameraDistance, float.DegreesToRadians(_settings.Get(ViewportSettings.FieldOfView)))
            : Camera;
        Matrix4x4 viewProjection = order.Camera is null ? GetViewProjection(order.Size) : camera.GetViewProjectionMatrix(order.Size.Width, order.Size.Height);

        // The rooms of the view itself are the ones that the pointer picks in, so they stay.
        var visibility = new RoomVisibility();
        Vector3 position = camera.GetPosition();

        if (order.Rooms is { } rooms)
            visibility.Show(rooms);
        else
            visibility.Collect(_document.Value.Level, selected, ShowAllRooms, ShowPortals, View.DrawRoomsMaxDepth, position - camera.Target);

        var frame = new SceneFrame(camera, order.Size, viewProjection, order.Mode ?? _modes.Mode)
        {
            IsPicture = true,
            HasHelpers = order.WithHelpers,
            ShownRooms = visibility.ShownRooms,
            IsFlipped = order.Rooms?.Any(static room => room.IsAlternate) ?? selected.IsAlternate,
            IsGameView = order.Camera is null && IsGameView
        };

        RenderScene scene = BuildScene(frame, labels: null, heightLine: null, animationTime: null);

        return LevelPictureRenderer.Draw(SharedGraphicsDevice, scene, [.. visibility.CullAndSort(viewProjection, position)], ClearColor, _settings.Get(ViewportSettings.SafeMode), Antialias);
    }

    private int DropForExtensions(string[] files, System.Drawing.Point location)
        => _extensionDrops.Drop(files, extension => FindPoint(location.X, location.Y, ToolTargets.Sectors | ToolTargets.Objects, extension));

    private ToolPoint? FindPoint(float x, float y, ToolTargets targets, string extension)
    {
        if (!PrepareSearch())
            return null;

        // The frame of a camera that was just moved is not drawn yet.
        CollectVisibleRooms();

        return Find(GetRay(x, y), targets, extension, rooms: null);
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
