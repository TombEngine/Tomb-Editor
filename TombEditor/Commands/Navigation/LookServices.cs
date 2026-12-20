#nullable enable

using Nickelony.Toolkit.Commands;
using NLog;
using System;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Security.Cryptography;
using TombEditor.Commands.Objects;
using TombEditor.Composition;
using TombEditor.Navigation;
using TombEditor.Rendering;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.Analysis.Spatial;
using TombLib.Rendering.Graphics.Rhi;
using TombLib.Utils;

namespace TombEditor.Commands.Navigation;

/// <summary>
/// The core of <c>view.look</c> over the editor. The camera is framed without the renderer (<see cref="LookCamera"/>, from the same <see cref="ViewFocus"/> as <c>view.focus</c>), and the
/// picture is drawn by a <see cref="LevelLookRenderer"/> on the device of the views of the editor, on the UI thread that runs the command.
/// </summary>
/// <remarks>
/// A look reads the level, the color scheme and the rendering options of the user (portal depth, grid lines, object texture quality, safe mode, sprites for service objects, antialiasing), and nothing else of the
/// editor: not the selection, not the mode, not the camera of the 3D view. It changes nothing and makes no undo step.
/// </remarks>
/// <param name="editor">Gives the editor whose level is shown.</param>
/// <param name="objects">Resolves the address of an object.</param>
/// <param name="devices">Gives the graphics device of the calling thread.</param>
public sealed class LookServices(EditorAccessor editor, IObjectServices objects, IGraphicsDeviceSource devices) : ILookServices
{
    /// <summary>The most rooms that an answer lists.</summary>
    public const int MaxListedRooms = 64;

    private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

    /// <inheritdoc />
    public LookAnswer Look(LookArguments arguments)
    {
        Editor current = editor.Current;
        Level level = current.Level;
        Configuration configuration = current.Configuration;

        CheckEdge("width", arguments.Width);
        CheckEdge("height", arguments.Height);

        Framing framing = Frame(level, arguments);

        var options = new LookOptions(
            arguments.Shading,
            arguments.Rooms,
            arguments.Moveables,
            arguments.Statics,
            arguments.ImportedGeometry,
            arguments.Markers,
            arguments.GhostBlocks,
            arguments.Volumes,
            arguments.Horizon,
            arguments.RoomLabels);

        var request = new LookRequest(level, framing.Camera, arguments.Width, arguments.Height, options)
        {
            Room = framing.Room,
            MarkedArea = arguments.MarkTarget ? framing.Area : null,
            MarkedObject = arguments.MarkTarget ? framing.Object : null,
            Coloring = current.SectorColoringManager.ColoringInfo,
            PortalDepth = configuration.Rendering3D_DrawRoomsMaxDepth,
            GridLineWidth = configuration.Rendering3D_LineWidth,
            ObjectQuality = (ObjectTextureQuality)configuration.Rendering3D_ObjectQuality,
            SafeMode = configuration.Rendering3D_SafeMode,
            UseServiceSprites = configuration.Rendering3D_UseSpritesForServiceObjects,
            Antialias = configuration.Rendering3D_Antialias
        };

        LookPicture picture = new LevelLookRenderer(GetDevice()).Render(request);
        byte[] pixels = picture.Image.ToByteArray();
        string fingerprint = Convert.ToHexString(SHA256.HashData(pixels).AsSpan(0, 8)).ToLowerInvariant();
        int[] drawn = [.. picture.Rooms.Select(room => RoomLookup.GetSlot(level, room)).Order()];
        LookCamera camera = framing.Camera;
        Vector3 position = camera.Position;

        var result = new LookResult(
            framing.Room is { } start ? RoomLookup.GetSlot(level, start) : null,
            framing.Room?.Name,
            [.. drawn.Take(MaxListedRooms)],
            drawn.Length,
            new WorldPoint(position.X, position.Y, position.Z),
            new WorldPoint(camera.Target.X, camera.Target.Y, camera.Target.Z),
            camera.HeadingDegrees,
            camera.PitchDegrees,
            camera.Distance,
            camera.FieldOfViewDegrees,
            arguments.Width,
            arguments.Height,
            arguments.Shading,
            $"look-{fingerprint}.png",
            fingerprint);

        return new LookAnswer(result, ToPng(picture.Image));
    }

    private Framing Frame(Level level, LookArguments arguments)
    {
        bool framesRoom = arguments.Room is not null || arguments.Area is not null;
        bool framesObject = arguments.Object is not null;
        bool givesPoints = arguments.Position is not null || arguments.Target is not null;

        if ((framesRoom ? 1 : 0) + (framesObject ? 1 : 0) + (givesPoints ? 1 : 0) != 1)
            throw new CommandInvalidArgumentsException("Give one of: room (with an optional area), object, or target (with an optional position).");

        try
        {
            if (arguments.Object is { } target)
            {
                ObjectInstance instance = objects.Resolve(target);
                Room room = instance.Room ?? throw new CommandInvalidArgumentsException("The object is not part of a room.");

                return new Framing(Orbit(ViewFocus.OfObject(instance, room), arguments), room, null, instance);
            }

            if (framesRoom)
            {
                if (arguments.Room is not { } slot)
                    throw new CommandInvalidArgumentsException("An area needs the room it is in.");

                Room room = RoomLookup.Get(level, slot);

                if (arguments.Area is not { } rectangle)
                    return new Framing(Orbit(ViewFocus.OfRoom(room), arguments), room, null, null);

                RectangleInt2 area = rectangle.ToArea(slot, room);

                return new Framing(Orbit(ViewFocus.OfArea(room, area), arguments), room, area, null);
            }

            return FrameByPoints(level, arguments);
        }
        catch (ArgumentOutOfRangeException exception)
        {
            throw new CommandInvalidArgumentsException(FirstLine(exception.Message), exception);
        }
    }

    private static Framing FrameByPoints(Level level, LookArguments arguments)
    {
        if (arguments.Target is not { } target)
            throw new CommandInvalidArgumentsException("A position needs the target that the camera looks at.");

        LookCamera camera;

        if (arguments.Position is { } position)
        {
            if (arguments.Heading is not null || arguments.Pitch is not null || arguments.Distance is not null)
                throw new CommandInvalidArgumentsException("Leave heading, pitch and distance out with position and target: they follow from the two points.");

            camera = LookCamera.FromPoints(ToVector(position), ToVector(target), arguments.FieldOfView);
        }
        else
        {
            camera = LookCamera.Create(
                ToVector(target),
                arguments.Heading ?? LookCamera.DefaultHeadingDegrees,
                arguments.Pitch ?? LookCamera.DefaultPitchDegrees,
                arguments.Distance ?? LookCamera.PointDistance,
                arguments.FieldOfView);
        }

        var space = new LevelSpace(level);
        Room? start = OpenRoomAt(space, camera.Position) ?? OpenRoomAt(space, camera.Target);

        return new Framing(camera, start, null, null);
    }

    // The room whose open space holds a point (as spatial.at finds it), or null when the point is in a wall, under a floor, over a ceiling or over no room.
    private static Room? OpenRoomAt(LevelSpace space, Vector3 point)
    {
        PointProbe probe = space.Probe(point);

        return probe.Place == PointPlace.Open ? probe.Cell?.Room : null;
    }

    private static LookCamera Orbit(ViewFocus focus, LookArguments arguments)
    {
        if (arguments.Distance is { } distance)
            focus = focus with { Distance = distance };

        return LookCamera.Orbit(focus, arguments.Heading ?? LookCamera.DefaultHeadingDegrees, arguments.Pitch ?? LookCamera.DefaultPitchDegrees, arguments.FieldOfView);
    }

    private IRhiDevice GetDevice()
    {
        try
        {
            return devices.Get();
        }
        catch (Exception exception) when (exception is InvalidOperationException or NotSupportedException or DllNotFoundException or EntryPointNotFoundException)
        {
            s_logger.Warn(exception, "An agent asked for a look, but the graphics device is not available.");

            throw new CommandRefusedException("The graphics device of the editor is not available, so no look can be drawn: " + exception.Message, PopupType.Error);
        }
    }

    private static void CheckEdge(string name, int pixels)
    {
        if (pixels is < LevelLookRenderer.MinEdge or > LevelLookRenderer.MaxEdge)
            throw new CommandInvalidArgumentsException($"The {name} {pixels} is not from {LevelLookRenderer.MinEdge} to {LevelLookRenderer.MaxEdge} pixels.");
    }

    private static Vector3 ToVector(WorldPoint point)
        => new(point.X, point.Y, point.Z);

    // The message of an argument exception ends with the name of the parameter, which means nothing to an agent.
    private static string FirstLine(string message)
    {
        int end = message.IndexOf(" (Parameter", StringComparison.Ordinal);

        return end < 0 ? message : message[..end];
    }

    private static ReadOnlyMemory<byte> ToPng(ImageC image)
    {
        using var stream = new MemoryStream();

        image.SavePngToStreamFast(stream);

        return stream.ToArray();
    }

    private readonly record struct Framing(LookCamera Camera, Room? Room, RectangleInt2? Area, ObjectInstance? Object);
}
