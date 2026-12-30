#nullable enable

using Nickelony.Toolkit.AsyncCoordination.Threading;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using TombEditor.Extensions;
using TombEditor.Lighting;
using TombEditor.Selection;
using TombEditor.Sessions;
using TombEditor.Viewport;
using TombLib;
using TombLib.Extensions;
using TombLib.Graphics;
using TombLib.LevelData;
using TombLib.Workbench.Threading;
using Size = System.Drawing.Size;

namespace TombEditor.ExtensionHosting;

/// <summary>
/// Gives the extensions the 3D view of the main window, which attaches itself. Without a view there is no camera, and nothing is shown.
/// </summary>
/// <param name="sessions">Gives the open level.</param>
/// <param name="current">The selection in the open level.</param>
/// <param name="selection">Selects what is shown.</param>
/// <param name="ids">Numbers the rooms and the objects.</param>
/// <param name="requests">Shows whole rooms.</param>
/// <param name="lighting">Lights the rooms of the open level.</param>
/// <param name="user">Tells whether a window is open that has to be closed first.</param>
/// <param name="dispatcher">The dispatcher of the UI thread, or <see langword="null"/> to work on the thread of the caller.</param>
internal sealed class LevelView(
    ILevelSessionHost sessions, ICurrent<ISelectionService> current, ILevelSelection selection, LevelIds ids, ICameraRequests requests, ICurrent<ILevelLighting> lighting, IUserActivity user,
    IUiDispatcher? dispatcher = null)
{
    private const int MinPictureEdge = 16;
    private const int MaxPictureEdge = 4096;
    private const ViewContents AllContents = ViewContents.Moveables | ViewContents.Statics | ViewContents.ImportedGeometry | ViewContents.GhostBlocks
        | ViewContents.Volumes | ViewContents.OtherObjects | ViewContents.Sky | ViewContents.RoomNames;

    private readonly RequestTarget<IShownView> _view = new();

    /// <inheritdoc cref="ILevelView.Camera" />
    public ViewCamera? Camera
        => Read(view => view.Camera is { } camera ? Describe(camera) with { Room = current.Value.Room is { } room ? ids.GetId(room) : null } : null);

    /// <inheritdoc cref="ILevelView.State" />
    public ViewState? State => Read(static view => view.Camera is null ? null : view.State);

    /// <summary>Makes a 3D view the one that the extensions use.</summary>
    /// <param name="view">The view.</param>
    /// <returns>What detaches the view.</returns>
    public IDisposable Attach(IShownView view)
        => _view.Attach(view);

    /// <inheritdoc cref="ILevelView.SetCamera" />
    public bool SetCamera(ViewCamera camera)
    {
        Check(camera);

        return Move(view =>
        {
            if (camera.Room is { } room)
                SelectRoom(room);

            view.PlaceCamera(camera.Target, GetRotation(camera), camera.Distance);
        });
    }

    /// <inheritdoc cref="ILevelView.ShowRoom" />
    public bool ShowRoom(RoomId room)
        => Move(_ =>
        {
            SelectRoom(room);
            requests.ResetCamera(room: current.Value.Room);
        });

    /// <inheritdoc cref="ILevelView.ShowSectors" />
    public bool ShowSectors(RoomId room, SectorArea sectors)
        => Move(view =>
        {
            Room instance = FindRoom(room);

            // Before anything is selected, as the selection looks at the sectors only after the room.
            if (sectors.X < 0 || sectors.Z < 0 || sectors.Width < 1 || sectors.Length < 1
                || sectors.X > instance.NumXSectors - sectors.Width || sectors.Z > instance.NumZSectors - sectors.Length)
            {
                throw new ArgumentException("Some of the sectors are outside of the room.", nameof(sectors));
            }

            SelectRoom(room);
            selection.SelectSectors([sectors]);
            view.AimCamera(GetMiddle(instance, new Vector2(sectors.X + (sectors.Width / 2.0f), sectors.Z + (sectors.Length / 2.0f))));
        });

    /// <inheritdoc cref="ILevelView.ShowObject" />
    public bool ShowObject(ObjectId instance)
        => Move(view =>
        {
            selection.SelectObjects([instance]);

            if (current.Value.GetSingleObjects() is not [var shown, ..])
                return;

            view.AimCamera(shown switch
            {
                PositionBasedObjectInstance placed => placed.WorldPosition,
                SectorBasedObjectInstance { Area: var area } => GetMiddle(shown.Room, new Vector2(area.X0 + area.X1 + 1, area.Y0 + area.Y1 + 1) / 2.0f),
                _ => shown.Room.WorldPos + shown.Room.GetLocalCenter()
            });
        });

    /// <summary>Tells what is at a point of the view.</summary>
    /// <param name="point">The point, from 0 to 1.</param>
    /// <param name="targets">What is looked for.</param>
    /// <param name="extension">The id of the extension that asks.</param>
    /// <returns>What is there, or <see langword="null"/>.</returns>
    public ToolPoint? FindAt(Vector2 point, ToolTargets targets, string extension)
        => point is { X: >= 0.0f and <= 1.0f, Y: >= 0.0f and <= 1.0f } ? Read(view => view.FindAt(point, targets, extension)) : null;

    /// <summary>Tells what rays hit, all in one visit to the UI thread.</summary>
    /// <param name="rays">The rays.</param>
    /// <param name="room">The only room to look in, or <see langword="null"/> for those that the view shows.</param>
    /// <param name="targets">What is looked for.</param>
    /// <param name="extension">The id of the extension that asks.</param>
    /// <returns>What each ray hits, or <see langword="null"/> for nothing.</returns>
    /// <exception cref="ArgumentException">A ray has no direction, a number is not finite, or the level does not have the room.</exception>
    public IReadOnlyList<ToolPoint?> FindAll(IReadOnlyList<ViewRay> rays, RoomId? room, ToolTargets targets, string extension)
    {
        Ray[] checkedRays = [.. rays.Select(CreateRay)];

        return Read(view => view.Find(checkedRays, room is { } id ? FindRoom(id) : null, targets, extension)) ?? new ToolPoint?[checkedRays.Length];
    }

    /// <summary>Gives an extension the view.</summary>
    /// <param name="extension">The id of the extension, by which it knows its own added faces.</param>
    /// <returns>The view.</returns>
    public ILevelView For(string extension)
        => new OwnView(this, extension);

    private static Ray CreateRay(ViewRay ray)
    {
        Vector3 direction = ray.Direction;

        // The length of a very long or a very short direction is no number any more.
        Vector3 way = direction / MathF.Max(MathF.Abs(direction.X), MathF.Max(MathF.Abs(direction.Y), MathF.Abs(direction.Z)));

        if (!IsFinite(ray.Position) || !IsFinite(way))
            throw new ArgumentException("The ray has no direction, or a number that is not finite.", nameof(ray));

        return new Ray(ray.Position, Vector3.Normalize(way));
    }

    /// <inheritdoc cref="ILevelView.DrawAsync" />
    public Task<ExtensionPicture?> DrawAsync(ViewPicture picture, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(picture);

        if (picture is not { Width: >= MinPictureEdge and <= MaxPictureEdge, Height: >= MinPictureEdge and <= MaxPictureEdge })
            throw new ArgumentException($"A picture is {MinPictureEdge} to {MaxPictureEdge} pixels wide and high.", nameof(picture));

        if (picture.Camera is { } given)
            Check(given);

        if (picture.FieldOfView is not (null or (>= 1.0f and <= 179.0f)))
            throw new ArgumentException("The field of view is from 1 to 179 degrees.", nameof(picture));

        if (picture.PortalDepth < 0)
            throw new ArgumentException("The portal depth is 0 or more.", nameof(picture));

        if ((picture.Contents & ~AllContents) is not (null or ViewContents.None))
            throw new ArgumentException($"There are no contents '{picture.Contents}'.", nameof(picture));

        EditorMode? mode = picture.Mode switch
        {
            null => null,
            LevelModeKind.Geometry => EditorMode.Geometry,
            LevelModeKind.FaceTexturing => EditorMode.FaceEdit,
            LevelModeKind.Lighting => EditorMode.Lighting,
            LevelModeKind.ObjectPlacement => EditorMode.ObjectPlacement,
            _ => throw new ArgumentException($"The mode '{picture.Mode}' has no picture.", nameof(picture))
        };

        return dispatcher.RunOnUiThreadAsync(
            () => sessions.Current is not null && _view.Current is { } view ? view.Draw(CreateOrder()) : null,
            cancellationToken);

        PictureOrder CreateOrder() => new(
            new Size(picture.Width, picture.Height), picture.Camera is { } camera ? (camera.Target, GetRotation(camera), camera.Distance) : null, picture.Rooms?.Distinct().Select(FindRoom).ToArray(), mode, picture.WithHelpers)
        {
            FieldOfView = picture.FieldOfView is { } angle ? float.DegreesToRadians(angle) : null,
            PortalDepth = picture.PortalDepth,
            Contents = picture.Contents
        };
    }

    /// <inheritdoc cref="ILevelView.LightAsync" />
    public Task<bool> LightAsync(IReadOnlyCollection<RoomId> rooms, bool inBestQuality = false, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(rooms);

        return dispatcher.RunOnUiThreadAsync(Light, cancellationToken);

        bool Light()
        {
            if (sessions.Current is null || user.IsWindowOpen)
                return false;

            lighting.Value.LightRooms([.. rooms.Select(FindRoom)], inBestQuality);

            return true;
        }
    }

    private static void Check(ViewCamera camera)
    {
        if (!IsFinite(camera.Target) || !float.IsFinite(camera.RotationY) || !float.IsFinite(camera.Distance) || !(MathF.Abs(camera.RotationX) <= 90.0f))
            throw new ArgumentException("The camera has a number that no camera can have.", nameof(camera));
    }

    // The camera of the view is told by the way from its target to itself.
    private static Vector2 GetRotation(ViewCamera camera)
        => new(-float.DegreesToRadians(camera.RotationX), float.DegreesToRadians(camera.RotationY) + MathF.PI);

    private static ViewCamera Describe(Camera camera)
    {
        Vector3 position = camera.GetPosition();

        // The camera of a flight has a direction and turns around nothing. After the flight, the view goes on from one sector before it.
        Vector3 way = camera is FreeCamera ? camera.GetDirection() * Level.SectorSizeUnit : camera.GetTarget() - position;
        float distance = way.Length();

        return new ViewCamera(
            position + way,
            float.RadiansToDegrees(MathF.IEEERemainder(camera.RotationY + (camera is FreeCamera ? 0.0f : MathF.PI), MathF.Tau)),
            Math.Clamp(-float.RadiansToDegrees(camera.RotationX), -90.0f, 90.0f),
            distance);
    }

    private static bool IsFinite(Vector3 value)
        => float.IsFinite(value.X) && float.IsFinite(value.Y) && float.IsFinite(value.Z);

    // The place in the level over a place in sectors, at the height that the editor aims at to show a sector.
    private static Vector3 GetMiddle(Room room, Vector2 sectors)
        => room.WorldPos + new Vector3(sectors.X * Level.SectorSizeUnit, room.GetLocalCenter().Y, sectors.Y * Level.SectorSizeUnit);

    private void SelectRoom(RoomId room)
    {
        if (current.Value.Room != FindRoom(room))
            selection.SelectRooms([room]);
    }

    private Room FindRoom(RoomId room)
        => sessions.Current?.Level.ExistingRooms.FirstOrDefault(instance => ids.GetId(instance) == room) ?? throw new ArgumentException($"The level does not have {room}.", nameof(room));

    private T? Read<T>(Func<IShownView, T?> read) where T : class
    {
        T? value = null;

        dispatcher.RunOnUiThread(() =>
        {
            if (sessions.Current is not null && _view.Current is { } view)
                value = read(view);
        });

        return value;
    }

    private bool Move(Action<IShownView> move)
    {
        bool isMoved = false;

        dispatcher.RunOnUiThread(() =>
        {
            if (sessions.Current is null)
                throw new InvalidOperationException("No level is open.");

            if (_view.Current is not { CanMoveCamera: true } view)
                return;

            move(view);
            isMoved = true;
        });

        return isMoved;
    }

    private sealed class OwnView(LevelView view, string extension) : ILevelView
    {
        public ViewCamera? Camera => view.Camera;

        public ViewState? State => view.State;

        public bool SetCamera(ViewCamera camera)
            => view.SetCamera(camera);

        public bool ShowRoom(RoomId room)
            => view.ShowRoom(room);

        public bool ShowSectors(RoomId room, SectorArea sectors)
            => view.ShowSectors(room, sectors);

        public bool ShowObject(ObjectId instance)
            => view.ShowObject(instance);

        public ToolPoint? FindAt(Vector2 point, ToolTargets targets)
            => view.FindAt(point, targets, extension);

        public ToolPoint? Find(Vector3 origin, Vector3 direction, RoomId? room, ToolTargets targets)
            => view.FindAll([new ViewRay(origin, direction)], room, targets, extension)[0];

        public IReadOnlyList<ToolPoint?> FindAll(IReadOnlyList<ViewRay> rays, RoomId? room, ToolTargets targets)
            => view.FindAll(rays, room, targets, extension);

        public Task<bool> LightAsync(IReadOnlyCollection<RoomId> rooms, bool inBestQuality, CancellationToken cancellationToken)
            => view.LightAsync(rooms, inBestQuality, cancellationToken);

        public Task<ExtensionPicture?> DrawAsync(ViewPicture picture, CancellationToken cancellationToken)
            => view.DrawAsync(picture, cancellationToken);
    }
}
