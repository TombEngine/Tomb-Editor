using System.Numerics;
using TombEditor.Commands.Objects;
using TombEditor.Objects;
using TombEditor.Tests.Infrastructure;
using TombEditor.Tests.KeyBindings;
using TombEditor.Tests.RoomStructureUndo;
using TombEditor.Viewport;
using TombLib;
using TombLib.LevelData;

namespace TombEditor.Tests.Objects;

/// <summary>
/// The actions that turn, scale, move and color objects: what each does to the object and to the lighting, which of them leave an undo step, and which leave the object alone.
/// </summary>
/// <remarks>The goldens are the files of <c>Objects/Goldens</c>.</remarks>
[TestClass]
[DoNotParallelize]
public sealed class ObjectTransformActionsTests
{
    private static readonly Vector3 s_start = new(4000.0f, 100.0f, 4000.0f);

    private static readonly Vector3 s_red = new(0.5f, 0.125f, 0.0f);

    [TestMethod]
    public void Resets()
    {
        var log = new ActionLog("Objects");

        foreach (RotationAxis axis in Enum.GetValues<RotationAxis>())
        {
            log.Write($"rotation of an imported geometry, axis {axis}", static s => Place(s, Turned()), s => s.Workspace.Get<ObjectTransforms>().ResetRotation(Placed(s), axis));
            log.Write($"rotation of a light, axis {axis}", static s => (s.Light.RotationX, s.Light.RotationY) = (10.0f, 20.0f), s => s.Workspace.Get<ObjectTransforms>().ResetRotation(s.Light, axis));
        }

        log.Write("rotation of a static mesh in the lighting mode", static s =>
        {
            Place(s, new StaticInstance { RotationY = 45.0f });
            s.Workspace.Modes.SwitchMode(EditorMode.Lighting);
        }, static s => s.Workspace.Get<ObjectTransforms>().ResetRotation(Placed(s)));
        log.Write("rotation of a camera", static s => { }, static s => s.Workspace.Get<ObjectTransforms>().ResetRotation(s.Camera));
        log.Write("rotation of a group with a light, in the lighting mode", static s =>
        {
            SelectGroup(s).RotationY = 30.0f;
            s.Workspace.Modes.SwitchMode(EditorMode.Lighting);
        }, static s => s.Workspace.Get<ObjectTransforms>().ResetRotation(s.Workspace.Selected<PositionBasedObjectInstance>()));

        log.Write("scale of an imported geometry", static s => Place(s, Turned()), static s => s.Workspace.Get<ObjectTransforms>().ResetScale(Placed(s)));
        log.Write("scale of a sphere volume", static s => Place(s, new SphereVolumeInstance { Scale = 3.0f }), static s => s.Workspace.Get<ObjectTransforms>().ResetScale(Placed(s)));
        log.Write("size of a box volume", static s => Place(s, new BoxVolumeInstance { Size = new Vector3(10.0f, 20.0f, 30.0f) }), static s => s.Workspace.Get<ObjectTransforms>().ResetScale(Placed(s)));
        log.Write("scale of a camera", static s => { }, static s => s.Workspace.Get<ObjectTransforms>().ResetScale(s.Camera));

        log.Verify();
    }

    [TestMethod]
    public void Sizes()
    {
        var log = new ActionLog("Objects");

        // The selected object is another one than the scaled one, which shows which of them is announced.
        foreach ((float scale, double quantization) in new[] { (1.7f, 0.0), (1.7f, 1.5), (3.1f, 2.0), (0.001f, 0.0), (500.0f, 0.0) })
        {
            log.Write($"scale {scale} in steps of {quantization}", static s =>
            {
                Place(s, Turned());
                s.Workspace.Selection.SelectObject(s.Camera);
            }, s => s.Workspace.Get<ObjectTransforms>().ScaleTo((IScaleable)Placed(s), scale, quantization));
        }

        foreach ((Vector3 outward, Vector3 distance, float step, bool bothSides) in new[]
        {
            (Vector3.UnitX, new Vector3(1300.0f, 0.0f, 0.0f), 512.0f, false), (-Vector3.UnitY, new Vector3(0.0f, 300.0f, 0.0f), 128.0f, false),
            (Vector3.UnitZ, new Vector3(0.0f, 0.0f, -300.4f), 1.0f, false), (-Vector3.UnitZ, new Vector3(0.0f, 0.0f, 600.0f), 512.0f, true),
            (new Vector3(1.0f, 0.0f, -1.0f), new Vector3(1300.0f, 0.0f, -300.0f), 512.0f, false)
        })
        {
            log.Write($"resize {outward} by {distance} in steps of {step}{(bothSides ? ", both sides" : "")}", static s =>
            {
                Place(s, new BoxVolumeInstance());
                s.Workspace.Selection.SelectObject(s.Camera);
            }, s => 
            {
                var box = (BoxVolumeInstance)Placed(s);
                s.Workspace.Get<ObjectTransforms>().Resize(box, (box.Size, box.Position), outward, distance, step, bothSides);
            });
        }

        log.Verify();
    }

    [TestMethod]
    public void Moves()
    {
        var log = new ActionLog("Objects");

        foreach ((string title, Vector3 target) in new[]
        {
            ("inside", new Vector3(5300.0f, 170.0f, 6700.0f)), ("along one axis only", s_start with { X = 5300.0f }), ("into a wall", s_start with { X = 500.0f }),
            ("before the first sector", s_start with { Z = -1.0f }), ("behind the last sector", s_start with { X = 21000.0f })
        })
        {
            log.Write($"drag {title}", static s => Place(s, new CameraInstance()), s => s.Workspace.Get<ObjectTransforms>().MoveTo(Placed(s), target, new Vector3(512.0f, 128.0f, 512.0f), false));
            log.Write($"drag {title}, over the borders", static s => Place(s, new CameraInstance()), s => s.Workspace.Get<ObjectTransforms>().MoveTo(Placed(s), target, Vector3.Zero, true));
        }

        log.Write("drag of a light in the lighting mode", static s => s.Workspace.Modes.SwitchMode(EditorMode.Lighting), static s => s.Workspace.Get<ObjectTransforms>().MoveTo(s.Light, new Vector3(6000.0f, 600.0f, 6000.0f), Vector3.Zero, false));
        log.Write("drag of a group with a light in the lighting mode", static s =>
        {
            SelectGroup(s);
            s.Workspace.Modes.SwitchMode(EditorMode.Lighting);
        }, static s => s.Workspace.Get<ObjectTransforms>().MoveTo(s.Workspace.Selected<ObjectGroup>(), new Vector3(6000.0f, 600.0f, 6000.0f), Vector3.Zero, false));

        log.Write("move by a distance out of the room", static s => { }, static s => s.Workspace.Get<ObjectEdits>().Move(s.Camera, new Vector3(-4000.0f, 8.0f, 0.0f)));

        foreach (EditorMode mode in new[] { EditorMode.Geometry, EditorMode.Lighting })
        {
            log.Write($"light to a sector of another room, mode {mode}", s =>
            {
                s.Workspace.Selection.SelectObject(s.Light);
                s.Workspace.Modes.SwitchMode(mode);
            }, static s => s.Workspace.Get<ObjectTransforms>().MoveToSector(s.Light, s.Room3, new VectorInt2(4, 6)));
        }

        log.Write("camera to a sector of another room", static s => { }, static s => s.Workspace.Get<ObjectTransforms>().MoveToSector(s.Camera, s.Room3, new VectorInt2(4, 6)));

        log.Write("light to another room, in the lighting mode", static s => s.Workspace.Modes.SwitchMode(EditorMode.Lighting), static s => s.Workspace.Get<ObjectInteractiveCommands>().MoveToRoom(s.Light, s.Room2));
        log.Write("camera to its own room", static s => { }, static s => s.Workspace.Get<ObjectInteractiveCommands>().MoveToRoom(s.Camera, s.Room1));
        log.Write("camera to a room that is gone", static s => { }, static s => s.Workspace.Get<ObjectInteractiveCommands>().MoveToRoom(s.Camera, new Room(s.Level, 8, 8, Vector3.Zero)));
        log.Write("nothing to another room", static s => { }, static s => s.Workspace.Get<ObjectInteractiveCommands>().MoveToCurrentRoom());

        log.Verify();
    }

    [TestMethod]
    public void Rotations()
    {
        var log = new ActionLog("Objects");

        foreach (RotationAxis axis in new[] { RotationAxis.X, RotationAxis.Y, RotationAxis.Roll })
        {
            log.Write($"drag to 47 degrees, axis {axis}", static s => Place(s, Turned()), s => s.Workspace.Get<ObjectTransforms>().TurnTo(Placed(s), axis, 47.0f, 0.0f, false));
            log.Write($"drag to 47 degrees in steps of 45, axis {axis}", static s => Place(s, Turned()), s => s.Workspace.Get<ObjectTransforms>().TurnTo(Placed(s), axis, 47.0f, 45.0f, false));
            log.Write($"drag of a camera, axis {axis}", static s => { }, s => s.Workspace.Get<ObjectTransforms>().TurnTo(s.Camera, axis, 47.0f, 0.0f, false));
        }

        foreach (RotationAxis axis in new[] { RotationAxis.Y, RotationAxis.X, RotationAxis.Roll })
        {
            log.Write($"turn by 5 degrees, axis {axis}", static s => Place(s, Turned()), s => s.Workspace.Get<ObjectEdits>().Rotate(Placed(s), axis, 5.0f));
            log.Write($"turn of a camera, axis {axis}", static s => { }, s => s.Workspace.Get<ObjectEdits>().Rotate(s.Camera, axis, 5.0f));
        }

        log.Write("turn of a light in the lighting mode", static s => s.Workspace.Modes.SwitchMode(EditorMode.Lighting), static s => s.Workspace.Get<ObjectEdits>().Rotate(s.Light, RotationAxis.X, 5.0f));

        foreach (bool isAltHeld in new[] { false, true })
        {
            log.Write($"turn of a group by 90 degrees, {(isAltHeld ? "with" : "without")} Alt", static s =>
            {
                Place(s, new StaticInstance { RotationY = 10.0f });
                SelectGroup(s, Placed(s));
            }, s =>
            {
                using var keys = new PostedKeys();

                keys.Hold(alt: isAltHeld);
                s.Workspace.Get<ObjectEdits>().Rotate(s.Workspace.Selected<ObjectInstance>(), RotationAxis.Y, 90.0f);
                keys.Hold(alt: isAltHeld);
                s.Workspace.Get<ObjectEdits>().Rotate(Placed(s), RotationAxis.Y, 1.0f);
            });
        }

        log.Verify();
    }

    [TestMethod]
    public void Colors()
    {
        var log = new ActionLog("Objects");

        log.Write("color of a static mesh", static s => Place(s, new StaticInstance()), static s => s.Workspace.Get<ObjectColors>().Apply((IColorable)Placed(s), s_red));
        log.Write("color of a group with a light, in the lighting mode", static s =>
        {
            Place(s, new StaticInstance());
            SelectGroup(s, Placed(s));
            s.Workspace.Modes.SwitchMode(EditorMode.Lighting);
        }, static s => s.Workspace.Get<ObjectColors>().Apply(s.Workspace.Selected<ObjectGroup>(), s_red));

        foreach (Vector3? picked in new Vector3?[] { s_red, null })
        {
            string end = picked is null ? "cancelled after a try" : "picked";

            log.Write($"picker for a light in the lighting mode, {end}", static s => s.Workspace.Modes.SwitchMode(EditorMode.Lighting), s => PickColor(s, s.Light, picked));
            log.Write($"picker for a static mesh, {end}, without an undo step", static s => Place(s, new StaticInstance()), s => PickColor(s, (IColorable)Placed(s), picked, false));
            log.Write($"picker for a group, {end}", static s =>
            {
                Place(s, new StaticInstance { Color = new Vector3(0.25f) });
                SelectGroup(s, Placed(s));
            }, s => PickColor(s, s.Workspace.Selected<ObjectGroup>(), picked));
        }

        log.Verify();
    }

    // The colors that the picker tried out and that the caller is told are part of the answer.
    private static object PickColor(RoomStructureScenario s, IColorable target, Vector3? picked, bool recordUndo = true)
    {
        using var services = new DialogServiceScope { PickedColor = picked, TriedColor = s_red };
        Vector3? told = null;

        s.Workspace.Get<ObjectColors>().Pick(target, color => told = color, recordUndo);

        return $"told {told} hidden selection {s.Workspace.Get<IViewportService>().SelectionHidden}";
    }

    private static ImportedGeometryInstance Turned()
        => new() { RotationX = 10.0f, RotationY = 20.0f, Roll = 30.0f, Scale = 2.0f };

    // The object is the last one of the room.
    private static void Place(RoomStructureScenario s, PositionBasedObjectInstance instance)
    {
        instance.Position = s_start;
        s.Room1.AddObject(s.Level, instance);
    }

    private static PositionBasedObjectInstance Placed(RoomStructureScenario s)
        => s.Room1.Objects[^1];

    private static ObjectGroup SelectGroup(RoomStructureScenario s, params PositionBasedObjectInstance[] more)
    {
        var group = new ObjectGroup([s.Camera, s.Light, .. more]);

        s.Workspace.Selection.SelectObject(group);

        return group;
    }
}
