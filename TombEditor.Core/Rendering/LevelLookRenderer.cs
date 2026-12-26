using System;
using System.Collections.Generic;
using System.Drawing;
using System.Numerics;
using TombEditor.Navigation;
using TombLib.Graphics;
using TombLib.LevelData;
using TombLib.Rendering;
using TombLib.Rendering.Graphics.Rhi;
using TombLib.Rendering.Graphics.Text;
using TombLib.Utils;
using TombLib.Wad;

namespace TombEditor.Rendering;

/// <summary>The picture of a look and the rooms that it shows.</summary>
/// <param name="Image">The picture, opaque, with the pixels in the order of <see cref="ImageC"/>.</param>
/// <param name="Rooms">The rooms that were drawn, those inside the view, from the farthest to the nearest.</param>
public sealed record LookPicture(ImageC Image, IReadOnlyList<Room> Rooms);

/// <summary>
/// Draws a look at the level on a surface of its own and reads the picture back: a camera, a renderer and a target that belong to the look alone, so a look never moves or redraws a view of
/// the user, and two looks never share a camera.
/// </summary>
/// <remarks>
/// <para>
/// Each look builds its own level renderer and drops it when the picture is read: the renderer of a view keeps its meshes and its texture atlas while the editor tells it what changed, and a
/// look has nobody to tell it, so it always draws the level as it is. The surface and the renderer are made on the device that is given, which must be the device of the thread that calls,
/// so a look shares the graphics queue with the views of the editor and never runs while one of them records a frame.
/// </para>
/// <para>
/// The rooms are chosen as the 3D view of the editor chooses them (<see cref="RoomVisibility"/>): from the start room through its portals, or every room, and then only those inside the view.
/// </para>
/// </remarks>
/// <param name="device">The graphics device of the thread that draws.</param>
public sealed class LevelLookRenderer(IRhiDevice device)
{
    /// <summary>The longest edge of a picture, in pixels.</summary>
    public const int MaxEdge = 1024;

    /// <summary>The shortest edge of a picture, in pixels.</summary>
    public const int MinEdge = 64;

    // A width that leaves no line of the grid at any distance.
    private const float NoGridLines = -1000000.0f;

    private static readonly Vector4 s_labelColor = new(1.0f, 1.0f, 1.0f, 1.0f);
    private static readonly Vector2 s_center = new(0.5f, 0.5f);

    /// <summary>Draws a look.</summary>
    /// <param name="request">What to draw.</param>
    /// <returns>The picture and the rooms in it.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The width or the height is not from <see cref="MinEdge"/> to <see cref="MaxEdge"/> pixels.</exception>
    public LookPicture Render(LookRequest request)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(request.Width, MinEdge);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(request.Width, MaxEdge);
        ArgumentOutOfRangeException.ThrowIfLessThan(request.Height, MinEdge);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(request.Height, MaxEdge);

        ArcBallCamera camera = request.Camera.ToCamera();
        Matrix4x4 viewProjection = camera.GetViewProjectionMatrix(request.Width, request.Height);
        Room[] rooms = CollectRooms(request, camera, viewProjection);
        RenderScene scene = CreateScene(request, camera, viewProjection, rooms);
        return new LookPicture(Render(scene, rooms, request.Background, request.SafeMode, request.Antialias), rooms);
    }

    /// <summary>Draws a scene on a surface of its own, in the size of its viewport.</summary>
    /// <param name="scene">The scene.</param>
    /// <param name="rooms">The rooms to draw, from the farthest to the nearest.</param>
    /// <param name="background">The color behind the rooms.</param>
    /// <param name="safeMode">Whether the textures of the level are packed into a small atlas.</param>
    /// <param name="antialias">Whether the edges are smoothed.</param>
    /// <returns>The picture, opaque.</returns>
    internal ImageC Render(RenderScene scene, Room[] rooms, Vector4 background, bool safeMode, bool antialias)
    {
        ImageC image = ImageC.CreateNew(scene.ViewportSize.Width, scene.ViewportSize.Height);

        using var renderer = new LevelRenderer(device, new WadSceneGeometry(), safeMode) { FinishesObjectLight = true };
        using var surface = new OffscreenSurface(device, image.Width, image.Height, antialias);

        surface.Draw(background, commands => renderer.RenderFrame(commands, scene, rooms), image.ToByteArray());

        MakeOpaque(image.ToByteArray());

        return image;
    }

    private static Room[] CollectRooms(LookRequest request, Camera camera, Matrix4x4 viewProjection)
    {
        Room? start = request.Room ?? FirstRoom(request.Level);

        if (start is null)
            return [];

        bool all = request.Room is null || request.Options.Rooms == LookRoomScope.All;
        bool portals = request.Options.Rooms == LookRoomScope.Portals;
        Vector3 position = camera.GetPosition();
        Vector3 direction = portals && !all ? position - camera.Target : Vector3.Zero;
        var visibility = new RoomVisibility();

        visibility.Collect(request.Level, start, all, portals, request.PortalDepth, direction);

        return [.. visibility.CullAndSort(viewProjection, position)];
    }

    private static Room? FirstRoom(Level level)
    {
        foreach (Room? room in level.Rooms)
        {
            if (room is not null && !room.IsAlternate)
                return room;
        }

        return null;
    }

    private static RenderScene CreateScene(LookRequest request, Camera camera, Matrix4x4 viewProjection, Room[] rooms)
    {
        LookOptions options = request.Options;
        ColorScheme scheme = request.Coloring.SectorColorScheme;

        EditorMode mode = options.Shading switch
        {
            LookShading.Geometry => EditorMode.Geometry,
            LookShading.Lit => EditorMode.Lighting,
            _ => EditorMode.FaceEdit
        };

        return new RenderScene(
            level: request.Level,
            camera: camera,
            viewportSize: new Size(request.Width, request.Height),
            viewProjection: viewProjection,
            selectedRoom: request.Room,
            selection: request.MarkedArea ?? SectorSelection.None.Bounds,
            highlightArea: SectorSelection.None.Bounds,
            selectionArrow: SectorSelection.None.Arrow,
            coloringInfo: request.Coloring,
            showIllegalSlopes: false,
            showSlideDirections: false,
            probeAttributesThroughPortals: false,
            hideHiddenRooms: false,
            showMoveables: options.Moveables,
            showStatics: options.Statics,
            showImportedGeometry: options.ImportedGeometry,
            showOtherObjects: options.Markers,
            showLightMeshes: false,
            showLightingWhiteTextureOnly: false,
            showHorizon: options.Horizon,
            mode: mode,
            gridLineWidth: options.Markers || options.Shading == LookShading.Geometry ? request.GridLineWidth : NoGridLines,
            highlighted: request.MarkedObject is { } marked ? HighlightedObjects.Create(marked) : null,
            selectionTint: scheme.ColorSelection,
            labels: options.RoomLabels ? CreateRoomLabels(request.Level, rooms) : null,
            labelFont: new OverlayFont(null, request.LabelPixelSize, false),
            objectQuality: request.ObjectQuality,
            showGhostBlocks: options.GhostBlocks,
            showVolumes: options.Volumes,
            volumeColor: scheme.ColorTrigger,
            ghostBlockColor: scheme.ColorFloor,
            useServiceSprites: request.UseServiceSprites,
            showRealTintForObjects: options.Shading == LookShading.Lit,
            scaleFigure: CreateScaleFigure(request));
    }

    private static (WadMoveable Moveable, Matrix4x4 Transform)? CreateScaleFigure(LookRequest request)
    {
        if (request.Lara is not { } lara || LookLara.FindStanding(request.Level.Settings) is not { } moveable)
            return null;

        return (moveable, Matrix4x4.CreateRotationY(lara.HeadingDegrees * (MathF.PI / 180.0f)) * Matrix4x4.CreateTranslation(lara.Position));
    }

    private static List<TextLabel> CreateRoomLabels(Level level, Room[] rooms)
    {
        var labels = new List<TextLabel>(rooms.Length);

        foreach (Room room in rooms)
        {
            int slot = Array.IndexOf(level.Rooms, room);

            labels.Add(TextLabel.World($"{slot}: {room.Name}", room.WorldPos + room.GetLocalCenter(), s_labelColor, true, s_center));
        }

        return labels;
    }

    // The clear color and blended faces leave alpha that means nothing in a picture.
    private static void MakeOpaque(Span<byte> pixels)
    {
        for (int i = 3; i < pixels.Length; i += 4)
            pixels[i] = 255;
    }
}
