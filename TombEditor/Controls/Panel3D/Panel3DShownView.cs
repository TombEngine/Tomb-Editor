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
using TombLib.Rendering.Graphics.Text;

namespace TombEditor.Controls.Panel3D;

// What the extensions ask of the view.
internal partial class Panel3D : IShownView
{
    private const float MinCameraDistance = 100.0f;
    private const float MaxCameraDistance = 1000000.0f;

    Camera? IShownView.Camera => Camera;

    ViewState IShownView.State => new(ClientSize.Width, ClientSize.Height)
    {
        Pointer = GetPointer(),
        FieldOfView = float.RadiansToDegrees(ShownFieldOfView),
        Contents = ShownContents,
        CameraKind = _viewport.CameraPreview != CameraPreviewType.None || _flybyPreview is not null ? ViewCameraKind.Preview : _viewport.FlyMode ? ViewCameraKind.Flight : ViewCameraKind.Orbit
    };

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

        float angle = order.FieldOfView ?? (order.Camera is null ? ShownFieldOfView : float.DegreesToRadians(_settings.Get(ViewportSettings.FieldOfView)));
        Camera camera = order.Camera is { } given
            ? new ArcBallCamera(given.Target, given.Rotation.X, given.Rotation.Y, -MathF.PI / 2.0f, MathF.PI / 2.0f, Math.Clamp(given.Distance, MinCameraDistance, MaxCameraDistance),
                MinCameraDistance, MaxCameraDistance, angle)
            : Camera;
        Matrix4x4 viewProjection = order.Camera is null ? GetViewProjection(order.Size) : camera.GetViewProjectionMatrix(order.Size.Width, order.Size.Height);

        // The view of the user can be that of a flyby, which has no camera here, so its picture is stretched.
        if (order.Camera is null && order.FieldOfView is not null)
        {
            float stretch = MathF.Tan(ShownFieldOfView / 2.0f) / MathF.Tan(angle / 2.0f);

            viewProjection *= Matrix4x4.CreateScale(stretch, stretch, 1.0f);
        }

        // The rooms of the view itself are the ones that the pointer picks in, so they stay.
        var visibility = new RoomVisibility();
        Vector3 position = camera.GetPosition();

        if (order.PortalDepth is { } depth)
            visibility.Show([.. (order.Rooms ?? [selected]).SelectMany(start => visibility.Collect(_document.Value.Level, start, all: false, throughPortals: true, depth, position - camera.Target).ToArray()).Distinct()]);
        else if (order.Rooms is { } rooms)
            visibility.Show(rooms);
        else
            visibility.Collect(_document.Value.Level, selected, ShowAllRooms, ShowPortals, View.DrawRoomsMaxDepth, position - camera.Target);

        var frame = new SceneFrame(camera, order.Size, viewProjection, order.Mode ?? _modes.Mode)
        {
            IsPicture = true,
            HasHelpers = order.WithHelpers,
            Contents = order.Contents ?? (order.WithHelpers ? ShownContents : ShownContents & ~ViewContents.Volumes),
            ShownRooms = visibility.ShownRooms,
            IsFlipped = order.Rooms?.Any(static room => room.IsAlternate) ?? selected.IsAlternate,
            IsGameView = order.Camera is null && IsGameView
        };

        Room[] seen = [.. visibility.CullAndSort(viewProjection, position)];
        List<TextLabel>? names = null;

        if (order.Contents?.HasFlag(ViewContents.RoomNames) == true)
            AddRoomNames(names = [], seen, visibility, View.DrawFontOverlays);

        RenderScene scene = BuildScene(frame, names, heightLine: null, animationTime: null);

        return LevelPictureRenderer.Draw(SharedGraphicsDevice, scene, seen, ClearColor, _settings.Get(ViewportSettings.SafeMode), Antialias);
    }

    private Vector2? GetPointer()
    {
        if (!_isPointerOver || !((IShownView)this).CanMoveCamera || ClientSize is not { Width: > 0, Height: > 0 })
            return null;

        Vector2 place = new Vector2(_lastMousePosition.X, _lastMousePosition.Y) / new Vector2(ClientSize.Width, ClientSize.Height);

        // A drag goes on outside of the view.
        return place is { X: >= 0.0f and <= 1.0f, Y: >= 0.0f and <= 1.0f } ? place : null;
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
