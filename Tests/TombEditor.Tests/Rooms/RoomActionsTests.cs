using Nickelony.Toolkit.MessageBox;
using System.IO;
using System.Numerics;
using System.Text;
using TestSupport;
using TombEditor.Commands;
using TombEditor.Composition;
using TombEditor.Rooms;
using TombEditor.Settings;
using TombEditor.Tests.Infrastructure;
using TombEditor.Tests.RoomStructureUndo;
using TombEditor.Tests.Undo;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.RoomEditing;
using TombLib.LevelData.RoomEnvironment;
using TombLib.LevelData.SectorEnums;
using TombLib.Rendering;
using TombLib.Utils;
using TombLib.Workbench.Settings;

namespace TombEditor.Tests.Rooms;

/// <summary>
/// The actions that make, delete, reshape, move and select rooms and portals: what each tells the views and in which order, what it refuses, how many undo steps it makes, what is selected
/// afterwards, and which rooms it changed and lit.
/// </summary>
/// <remarks>
/// The goldens are the files of <c>Rooms/Goldens</c>. Every room is lit before an action in the geometry mode, and waits for its lighting before one in the lighting mode, so a room that the action
/// rebuilt shows as changed.
/// </remarks>
[TestClass]
[DoNotParallelize]
public sealed class RoomActionsTests
{
    private const short RoomSize = Room.DefaultRoomDimensions;

    // The first free slot of the scenario.
    private const int FreeSlot = 4;

    [TestMethod]
    public void Portals()
    {
        var log = new Log();

        log.Write("create over a wall, with splits", static s => AddSideRoom(s), static s => CreateSidePortal(s, true));
        log.Write("create over a wall and keep the selection", static s => AddSideRoom(s), static s => CreateSidePortal(s, false));
        log.Write("create over a wall between flipped rooms", static s => Flip(s, AddSideRoom(s)), static s => CreateSidePortal(s, false));
        log.Write("create in the lighting mode", static s =>
        {
            AddSideRoom(s);
            s.Editor.Mode = EditorMode.Lighting;
        }, static s => CreateSidePortal(s, false));
        log.Write("create over a floor, which keeps the splits", static s =>
        {
            s.Level.Rooms[FreeSlot] = new Room(s.Level, 8, 8, Vector3.Zero, "Cellar") { Position = new VectorInt3(18, -3072, 0) };
            s.Room1.Sectors[2, 2].SetHeight(SectorVerticalPart.Floor2, SectorEdge.XnZp, -512);
        }, static s => new RoomPortals(s.Editor).Create(s.Room1, new RectangleInt2(2, 2, 3, 3), PortalDirection.Floor, s.Level.Rooms[FreeSlot]));

        foreach (EditorMode mode in new[] { EditorMode.Geometry, EditorMode.Lighting })
        {
            log.Write($"opacity in the mode {mode}", s =>
            {
                s.Editor.SelectedObject = s.Room1.Portals.First();
                s.Editor.Mode = mode;
            }, static s => PortalInteractiveCommands.SetOpacity(s.Editor, PortalOpacity.SolidFaces));
        }

        log.Write("the opacity that the portal has", static s => s.Editor.SelectedObject = s.Room1.Portals.First(), static s => PortalInteractiveCommands.SetOpacity(s.Editor, PortalOpacity.None));
        log.Write("opacity of no portal", static s => s.Editor.SelectedObject = s.Camera, static s => PortalInteractiveCommands.SetOpacity(s.Editor, PortalOpacity.SolidFaces));

        log.Write("mirror", static s => s.Editor.SelectedObject = s.Room1.Portals.First(), static s => PortalInteractiveCommands.ToggleClassicMirror(s.Editor), TRVersion.Game.TombEngine);
        log.Write("mirror off", static s =>
        {
            s.Room1.Portals.First().Effect = PortalEffectType.ClassicMirror;
            s.Editor.SelectedObject = s.Room1.Portals.First();
        }, static s => PortalInteractiveCommands.ToggleClassicMirror(s.Editor), TRVersion.Game.TombEngine);
        log.Write("mirror of no portal", static s => s.Editor.SelectedObject = null, static s => PortalInteractiveCommands.ToggleClassicMirror(s.Editor), TRVersion.Game.TombEngine);
        log.Write("mirror in a game without it", static s => s.Editor.SelectedObject = s.Room1.Portals.First(), static s => PortalInteractiveCommands.ToggleClassicMirror(s.Editor));

        log.Verify();
    }

    [TestMethod]
    public void NewRooms()
    {
        var log = new Log();

        log.Write("new room", static s => { }, static s => new NewRooms(s.Editor).Make(FreeSlot + 1));
        log.Write("new room that is not selected, without a grid", static s => SetSetting(s, GeneralSettings.GridNewRoom, false), static s => new NewRooms(s.Editor).Make(FreeSlot, false));
        log.Write("new room of another size, with a grid", static s =>
        {
            SetSetting(s, GeneralSettings.GridNewRoom, true);
            SetSetting(s, GeneralSettings.DefaultNewRoomSize, 7);
            s.Editor.Mode = EditorMode.Lighting;
        }, static s => new NewRooms(s.Editor).Make(FreeSlot));
        log.Write("grid of the walls", static s => { }, static s => new NewRooms(s.Editor).GridWalls(s.Room3, new RectangleInt2(0, 0, 6, 19)));

        log.Write("rename", static s => { }, static s => new RoomNames(s.Editor).Rename(s.Room2, "Hall"));
        log.Write("rename to the same name", static s => { }, static s => new RoomNames(s.Editor).Rename(s.Room2, "Room 2"));

        foreach (string name in new[] { "Hall", "Hall (copy)", "Hall (copy 2)", "Hall (copy 9) of", "Hall (copy x)", "Hall (copy", "Hall (copying)" })
            log.Write($"copy of '{name}'", s => s.Room1.Name = name, static s => new NewRooms(s.Editor).Copy(s.Room1));

        log.Write("copy in the lighting mode", static s => s.Editor.Mode = EditorMode.Lighting, static s => new NewRooms(s.Editor).Copy(s.Room1));
        log.Write("copy in a full level", FillLevel, static s => new NewRooms(s.Editor).Copy(s.Room1));
        log.Write("room for two in a level with one free slot", static s =>
        {
            FillLevel(s);
            s.Level.Rooms[^1] = null;
        }, static s =>
        {
            Assert.IsTrue(FreeRoomSlots.Has(s.Level, 1));
            Assert.IsFalse(FreeRoomSlots.Has(s.Level, 2));
            FreeRoomSlots.Require(s.Level, 1);
            FreeRoomSlots.Require(s.Level, 2);
        });

        log.Verify();
    }

    [TestMethod]
    public void AdjoiningRooms()
    {
        var log = new Log();
        RectangleInt2 border = new(0, 0, RoomSize - 1, RoomSize - 1);
        RectangleInt2 inside = new(3, 4, 6, 8);

        (PortalDirection Direction, RectangleInt2 Area)[] sides =
        [
            (PortalDirection.Ceiling, inside),
            (PortalDirection.Floor, inside),
            (PortalDirection.WallNegativeX, new RectangleInt2(0, 4, 0, 8)),
            (PortalDirection.WallNegativeX, new RectangleInt2(0, 4, 3, 8)),
            (PortalDirection.WallPositiveX, new RectangleInt2(RoomSize - 1, 4, RoomSize - 1, 8)),
            (PortalDirection.WallNegativeZ, new RectangleInt2(4, 0, 9, 0)),
            (PortalDirection.WallPositiveZ, new RectangleInt2(4, RoomSize - 1, 9, RoomSize - 1)),
            (PortalDirection.WallPositiveZ, new RectangleInt2(4, RoomSize - 4, 9, RoomSize - 1))
        ];

        foreach ((PortalDirection direction, RectangleInt2 area) in sides)
        {
            log.Write($"{direction} {area}", static s =>
            {
                ShapeRoom(s.Room3);
                s.Room3.Properties.Type = RoomType.Water;
                s.Room3.Properties.TypeStrength = 2;
                s.Room3.Properties.FlagCold = true;
                s.Room3.Properties.FlagDamage = true;
                s.Room3.Properties.FlagOutside = true;
                s.Room3.Properties.FlagHorizon = true;
                s.Room3.Properties.AmbientLight = new Vector3(0.25f, 0.5f, 0.75f);
                s.Editor.SelectedRooms = [s.Room3];
            }, s => MakeAdjoining(s, s.Room3, Select(area), direction, true, 6));
        }

        log.Write("over the whole ceiling, for no selection", static s => s.Editor.SelectedRooms = [s.Room3], static s => MakeAdjoining(s, s.Room3, SectorSelection.None, PortalDirection.Ceiling, true, 2048));
        log.Write("without a grid and without the words of its place", static s =>
        {
            s.Editor.SelectedRooms = [s.Room3];
            SetSetting(s, InterfaceSettings.GenerateRoomDescriptions, false);
        }, static s => MakeAdjoining(s, s.Room3, Select(new RectangleInt2(3, 4, 6, 8)), PortalDirection.Ceiling, false, 2048));
        log.Write("that is not selected", static s => s.Editor.SelectedRooms = [s.Room3], static s => MakeAdjoining(s, s.Room3, Select(new RectangleInt2(3, 4, 6, 8)), PortalDirection.Floor, false, 2048, select: false));
        log.Write("of a room that is not selected", static s => { }, static s => MakeAdjoining(s, s.Room3, Select(new RectangleInt2(3, 4, 6, 8)), PortalDirection.Floor, false, 2048));
        log.Write("of a flipped room in the lighting mode", static s =>
        {
            Flip(s, s.Room3);
            s.Editor.SelectedRooms = [s.Room3.AlternateRoom];
            s.Editor.Mode = EditorMode.Lighting;
        }, static s => MakeAdjoining(s, s.Room3, Select(new RectangleInt2(3, 4, 6, 8)), PortalDirection.Floor, false, 2048));

        foreach (PortalDirection direction in new[] { PortalDirection.Ceiling, PortalDirection.Floor })
        {
            log.Write($"{direction} that flattens the sectors under it", static s =>
            {
                ShapeRoom(s.Room3);
                s.Editor.SelectedRooms = [s.Room3];
            }, s => MakeAdjoining(s, s.Room3, Select(inside), direction, true, 2048, flattenArea: true));
        }

        log.Write("refused inside the border walls", static s => { }, static s => MakeAdjoining(s, s.Room3, Select(new RectangleInt2(0, 0, 0, 0)), PortalDirection.Ceiling, false, 6));
        log.Write("refused over a portal", static s => { }, static s => MakeAdjoining(s, s.Room1, Select(new RectangleInt2(0, 3, 0, 5)), PortalDirection.WallNegativeX, false, 6));
        log.Write("refused for sectors that are not a rectangle", static s => { }, static s => MakeAdjoining(
            s, s.Room3, new SectorSelection { Region = new SectorRegion(new RectangleInt2(3, 3, 5, 5)).Without(new VectorInt2(4, 4)) }, PortalDirection.Ceiling, false, 6));

        foreach (PortalDirection direction in new[] { PortalDirection.WallNegativeX, PortalDirection.WallPositiveX, PortalDirection.WallNegativeZ, PortalDirection.WallPositiveZ })
        {
            log.Write($"{direction} refused away from the border, before a full level", FillLevel, s => MakeAdjoining(s, s.Room3, Select(inside), direction, false, 6));
            log.Write($"{direction} refused in a full level", FillLevel, s => MakeAdjoining(s, s.Room3, Select(sides.Last(side => side.Direction == direction).Area), direction, false, 6));
        }

        log.Write("Ceiling refused in a full level", FillLevel, s => MakeAdjoining(s, s.Room3, Select(border), PortalDirection.Ceiling, false, 6));
        log.Write("refused as an exception", FillLevel, s => new AdjoiningRooms(s.Editor).Make(s.Room3, Select(border), PortalDirection.Ceiling, false, 6));

        log.Verify();
    }

    [TestMethod]
    public void DeletedRooms()
    {
        var log = new Log();

        log.Write("the selected room, after another room", static s =>
        {
            s.Editor.SelectRoom(s.Room3);
            s.Editor.SelectRoom(s.Room1);
        }, static s => new RoomDeletion(s.Editor).Delete([s.Room1]));
        log.Write("the selected room and the one before", static s =>
        {
            s.Editor.SelectRoom(s.Room2);
            s.Editor.SelectRoom(s.Room1);
        }, static s => new RoomDeletion(s.Editor).Delete([s.Room1, s.Room2]));
        log.Write("a room that is not selected", static s => { }, static s => new RoomDeletion(s.Editor).Delete([s.Room2]));
        log.Write("in the lighting mode", static s => s.Editor.Mode = EditorMode.Lighting, static s => new RoomDeletion(s.Editor).Delete([s.Room2]));
        log.Write("without the notice of the triggers", static s => { }, static s => new RoomDeletion(s.Editor).Delete([s.Room1], announceTriggers: false));
        log.Write("next to a flipped room", static s => Flip(s, s.Room2), static s => new RoomDeletion(s.Editor).Delete([s.Room1]));
        log.Write("a flipped room, given twice", static s => Flip(s, s.Room1), static s => new RoomDeletion(s.Editor).Delete([s.Room1, s.Room1.AlternateRoom, s.Room1]));
        log.Write("all rooms", static s => { }, static s => new RoomDeletion(s.Editor).Delete(s.Level.ExistingRooms));
        log.Write("no room", static s => { }, static s => new RoomDeletion(s.Editor).Delete([]));

        log.Verify();
    }

    [TestMethod]
    public void FlipRooms()
    {
        var log = new Log();

        log.Write("made", static s => s.Room1.Properties.Locked = true, static s => new FlipRooms(s.Editor).Make(s.Room1, 3));
        log.Write("made in the lighting mode", static s => s.Editor.Mode = EditorMode.Lighting, static s => new FlipRooms(s.Editor).Make(s.Room1, 3));
        log.Write("deleted", static s => Flip(s, s.Room1), static s => new FlipRooms(s.Editor).Delete(s.Room1));
        log.Write("deleted while it is selected and triggers point at it", static s =>
        {
            Room flip = Flip(s, s.Room1);

            s.Room3.AddObject(s.Level, new TriggerInstance(new RectangleInt2(6, 6, 6, 6)) { TargetType = TriggerTargetType.FlipMap, Target = flip });
            s.Editor.SelectedRoom = flip;
        }, static s => new FlipRooms(s.Editor).Delete(s.Room1.AlternateRoom));
        log.Write("of a room that has none", static s => { }, static s => new FlipRooms(s.Editor).Delete(s.Room1));

        log.Verify();
    }

    [TestMethod]
    public void ReshapedRooms()
    {
        var log = new Log();
        RectangleInt2 crop = new(2, 2, 12, 15);

        foreach (bool useFloor in new[] { false, true })
            log.Write($"crop, floor {useFloor}", static s => ShapeRoom(s.Room1), s => new RoomCropping(s.Editor).Crop(s.Room1, crop, useFloor));

        foreach (bool useFloor in new[] { false, true })
            log.Write($"grow, floor {useFloor}", static s => ShapeRoom(s.Room1), s => new RoomCropping(s.Editor).Crop(s.Room1, new RectangleInt2(-2, 0, 21, 19), useFloor));

        log.Write("crop with selected sectors inside", static s => s.Editor.SelectedSectors = Select(new RectangleInt2(1, 3, 5, 6)), s => new RoomCropping(s.Editor).Crop(s.Room1, crop, true));
        log.Write("crop with selected sectors outside", static s => s.Editor.SelectedSectors = Select(new RectangleInt2(14, 3, 15, 6)), s => new RoomCropping(s.Editor).Crop(s.Room1, crop, true));
        log.Write("crop of a flipped room in the lighting mode", static s =>
        {
            s.Editor.SelectedRoom = Flip(s, s.Room1);
            s.Editor.SelectedSectors = Select(new RectangleInt2(3, 3, 5, 6));
            s.Editor.Mode = EditorMode.Lighting;
        }, s => new RoomCropping(s.Editor).Crop(s.Room1, crop, true));
        log.Write("crop of a room that is not selected", static s =>
        {
            s.Editor.SelectedRoom = s.Room3;
            s.Editor.SelectedSectors = Select(new RectangleInt2(14, 3, 15, 6));
        }, s => new RoomCropping(s.Editor).Crop(s.Room1, crop, true));

        log.Write("crop removes the portals at the sides", static s => { }, s => RoomResize.RemovesPortalsOrTriggers(s.Room1, new RectangleInt2(0, 0, RoomSize - 1, RoomSize - 1)));
        log.Write("crop leaves a portal in the ceiling", static s =>
        {
            s.Level.Rooms[FreeSlot] = new Room(s.Level, RoomSize, RoomSize, Vector3.Zero, "Attic") { Position = s.Room3.Position + new VectorInt3(0, 3072, 0) };
            s.Room3.AddObject(s.Level, new PortalInstance(new RectangleInt2(15, 15, 16, 16), PortalDirection.Ceiling, s.Level.Rooms[FreeSlot]));
        }, s => RoomResize.RemovesPortalsOrTriggers(s.Room3, crop));

        foreach (RectangleInt2 area in new[] { crop, new RectangleInt2(3, 3, 12, 15), new RectangleInt2(0, 0, 3, 9) })
            log.Write($"crop to {area} removes a trigger", static s => { }, s => RoomResize.RemovesPortalsOrTriggers(s.Room3, area));

        log.Write("split", static s => ShapeRoom(s.Room1), static s => new RoomSplitting(s.Editor).Split(s.Room1, new RectangleInt2(8, 5, 12, 11)));
        log.Write("split with selected sectors", static s => s.Editor.SelectedSectors = Select(new RectangleInt2(8, 5, 12, 11)), static s => new RoomSplitting(s.Editor).Split(s.Room1, new RectangleInt2(8, 5, 12, 11)));
        log.Write("split of a flipped room in the lighting mode", static s =>
        {
            s.Editor.SelectedRoom = Flip(s, s.Room1);
            s.Editor.SelectedSectors = Select(new RectangleInt2(8, 5, 12, 11));
            s.Editor.Mode = EditorMode.Lighting;
        }, static s => new RoomSplitting(s.Editor).Split(s.Room1.AlternateRoom, new RectangleInt2(8, 5, 12, 11)));
        log.Write("split of a corner refused", static s => { }, static s => new RoomSplitting(s.Editor).Split(s.Room1, new RectangleInt2(0, 0, 0, 0)));
        log.Write("split refused in a full level", FillLevel, static s => new RoomSplitting(s.Editor).Split(s.Room1, new RectangleInt2(8, 5, 12, 11)));
        log.Write("split of a flipped room refused with one free slot", static s =>
        {
            Flip(s, s.Room1);
            FillLevel(s);
            s.Level.Rooms[^1] = null;
        }, static s => new RoomSplitting(s.Editor).Split(s.Room1, new RectangleInt2(8, 5, 12, 11)));

        log.Verify();
    }

    [TestMethod]
    public void MergedRooms()
    {
        var log = new Log();

        log.Write("neighbors", static s =>
        {
            ShapeRoom(s.Room1);
            ShapeRoom(s.Room2);
        }, static s => Merge(s, [s.Room1, s.Room2]));
        log.Write("neighbors, from the other side and at another height", static s =>
        {
            ShapeRoom(s.Room1);
            ShapeRoom(s.Room2);
            s.Room2.Position += new VectorInt3(0, 512, 0);
        }, static s => Merge(s, [s.Room2, s.Room1]));
        log.Write("neighbors above and below on Z, in the lighting mode", static s =>
        {
            AddRoomBehind(s);
            s.Editor.Mode = EditorMode.Lighting;
        }, static s => Merge(s, [s.Room3, s.Level.Rooms[FreeSlot]!]));
        log.Write("rooms that are not selected", static s => s.Editor.SelectedRooms = [s.Room3], static s => Merge(s, [s.Room0, s.Room1]));
        log.Write("rooms that triggers point at", static s =>
        {
            s.Room3.AddObject(s.Level, new TriggerInstance(new RectangleInt2(6, 6, 6, 6)) { TargetType = TriggerTargetType.FlipMap, Target = s.Room2 });
        }, static s => Merge(s, [s.Room1, s.Room2]));
        log.Write("a flipped room into one without a flip room", static s =>
        {
            ShapeRoom(s.Room1);
            Flip(s, s.Room2);
        }, static s => Merge(s, [s.Room1, s.Room2]));
        log.Write("two flipped rooms", static s =>
        {
            Flip(s, s.Room1);
            Flip(s, s.Room2);
        }, static s => Merge(s, [s.Room1.AlternateRoom!, s.Room2]));
        log.Write("rooms with a portal in the floor, which is cut", static s =>
        {
            s.Level.Rooms[FreeSlot] = new Room(s.Level, 10, 10, Vector3.Zero, "Cellar") { Position = new VectorInt3(20, -3072, 2) };
            s.Room1.AddObject(s.Level, new PortalInstance(new RectangleInt2(4, 4, 9, 9), PortalDirection.Floor, s.Level.Rooms[FreeSlot]));
        }, static s => Merge(s, [s.Room0, s.Room1]));
        log.Write("rooms that overlap", OverlapRooms, static s => Merge(s, [s.Room3, s.Level.Rooms[FreeSlot]!]));
        log.Write("rooms that overlap, refused", OverlapRooms, static s => new RoomMerging(s.Editor).Merge([s.Room3, s.Level.Rooms[FreeSlot]!], static rooms =>
        {
            Assert.AreEqual("Room 3, Over", string.Join(", ", rooms.Select(static room => room.Name)));
            return false;
        }, static (_, _) => throw new InvalidOperationException("The question of the size comes after the one of the overlap.")));
        log.Write("rooms that are too big together, refused", static s => { }, static s => new RoomMerging(s.Editor).Merge([s.Room0, s.Room1], static _ => throw new InvalidOperationException("Nothing overlaps."), static (size, limit) =>
        {
            Assert.AreEqual((new VectorInt2(37, 19), 32), (size, limit));
            return false;
        }));
        log.Write("one room", static s => { }, static s => Merge(s, [s.Room1]));

        log.Verify();
    }

    [TestMethod]
    public void MovedRooms()
    {
        var log = new Log();

        log.Write("connected rooms", static s => { }, static s =>
        {
            s.Editor.UndoManager.PushRoomsMoved([s.Room0, s.Room1, s.Room2], new VectorInt3(1, 256, -2));
            new RoomMoves(s.Editor).Move([s.Room0, s.Room1, s.Room2], new VectorInt3(1, 256, -2));
        });
        log.Write("a room away from its neighbors, without an undo step", static s => { }, static s => new RoomMoves(s.Editor).Move([s.Room1, s.Room1], new VectorInt3(0, 256, 0)));
        log.Write("in the lighting mode", static s => s.Editor.Mode = EditorMode.Lighting, static s => new RoomMoves(s.Editor).Move([s.Room0], new VectorInt3(0, 256, 0)));

        log.Write("no locked rooms", static s => { }, static s => new LockedRooms(s.Editor).StopMove([s.Room0, s.Room1], static _ => throw new InvalidOperationException("Nothing is locked.")));
        log.Write("locked rooms, unlocked", LockRooms, static s => new LockedRooms(s.Editor).StopMove([s.Room0, s.Room1, s.Room2], static question =>
        {
            Assert.AreEqual("Can't move rooms because some rooms are locked. Unlock and continue?\nLocked rooms: Room 0 ,Room 2", question);
            return MessageBoxOutcome.Yes;
        }));
        log.Write("locked rooms, left locked", LockRooms, static s => new LockedRooms(s.Editor).StopMove([s.Room0, s.Room1, s.Room2], static _ => MessageBoxOutcome.No));
        log.Write("locked rooms with a message alone", static s =>
        {
            LockRooms(s);
            SetSetting(s, InterfaceSettings.OnlyShowSmallMessageWhenRoomIsLocked, true);
        }, static s => new LockedRooms(s.Editor).StopMove([s.Room0, s.Room1, s.Room2], static _ => throw new InvalidOperationException("The setting asks nothing.")));
        log.Write("unlock no locked room", static s => { }, static s => new LockedRooms(s.Editor).Unlock([s.Room0]));

        log.Verify();
    }

    [TestMethod]
    public void TransformedRooms()
    {
        var log = new Log();
        var clockwise = new RectTransformation { QuadrantRotation = -1 };

        log.Write("turned, with the portals to the outside removed", static s => ShapeRoom(s.Room1), s => new RoomTransforms(s.Editor).Transform([s.Room1], clockwise, portals =>
        {
            Assert.AreEqual(2, portals.Count);
            return true;
        }));
        log.Write("turned, refused for the portals to the outside", static s => { }, s => new RoomTransforms(s.Editor).Transform([s.Room1], clockwise, static _ => false));
        log.Write("mirrored with the neighbors, in the lighting mode", static s => s.Editor.Mode = EditorMode.Lighting, static s => new RoomTransforms(s.Editor).Transform(
            [s.Room0, s.Room1, s.Room2], new RectTransformation { MirrorX = true }, static _ => throw new InvalidOperationException("No portal leads to the outside.")));
        log.Write("without a selection of the new rooms", static s => s.Editor.SelectedRooms = [s.Room0, s.Room1], s => new RoomTransforms(s.Editor).Transform([s.Room1], clockwise, static _ => true, select: false));
        log.Write("of a room that is not selected, without a selection", static s => { }, s => new RoomTransforms(s.Editor).Transform([s.Room3], clockwise, static _ => true, select: false));
        log.Write("of a flipped room that a trigger points at", static s =>
        {
            Flip(s, s.Room3);
            s.Room0.AddObject(s.Level, new TriggerInstance(new RectangleInt2(6, 6, 6, 6)) { TargetType = TriggerTargetType.FlipMap, Target = s.Room3 });
        }, s => new RoomTransforms(s.Editor).Transform([s.Room3], clockwise, static _ => true));

        log.Verify();
    }

    [TestMethod]
    public void SelectedRooms()
    {
        var log = new Log();

        static void Mark(RoomStructureScenario s)
        {
            s.Room0.Properties.Type = RoomType.Water;
            s.Room2.Properties.Type = RoomType.Water;
            s.Room1.Properties.Type = RoomType.Quicksand;
            s.Room2.Properties.FlagHorizon = true;
            s.Room3.Properties.FlagOutside = true;
            s.Room0.Properties.Tags = ["cave", "dark"];
            s.Room3.Properties.Tags = ["cave"];
        }

        log.Write("water", Mark, static s => SelectWhere(s, RoomSelectionKind.Water));
        log.Write("quicksand", Mark, static s => SelectWhere(s, RoomSelectionKind.Quicksand));
        log.Write("sky", Mark, static s => SelectWhere(s, RoomSelectionKind.Sky));
        log.Write("outside", Mark, static s => SelectWhere(s, RoomSelectionKind.Outside));
        log.Write("outside, of which there are none", static s => { }, static s => SelectWhere(s, RoomSelectionKind.Outside));
        log.Write("one of the tags", Mark, static s => new MatchingRooms(s.Editor).Select(static room => RoomTags.Match(room.Properties.Tags, ["cave", "dark"], false)));
        log.Write("all of the tags", Mark, static s => new MatchingRooms(s.Editor).Select(static room => RoomTags.Match(room.Properties.Tags, ["cave", "dark"], true)));
        log.Write("a tag that no room has", Mark, static s => new MatchingRooms(s.Editor).Select(static room => RoomTags.Match(room.Properties.Tags, ["wet"], false)));

        log.Verify();
    }

    // As the tools of the 3D view make it: a refusal is a message.
    private static Room? MakeAdjoining(RoomStructureScenario scenario, Room room, SectorSelection selection, PortalDirection direction, bool grid, int depth, bool select = true, bool flattenArea = false)
    {
        Room? made = null;

        CommandRefusedException.ReportOn(scenario.Editor, () => made = new AdjoiningRooms(scenario.Editor).Make(room, selection, direction, grid, depth, select, flattenArea));

        return made;
    }

    private static IReadOnlyList<Room> SelectWhere(RoomStructureScenario scenario, RoomSelectionKind kind)
        => [.. new RoomServices(new EditorAccessor(() => scenario.Editor)).SelectWhere(new SelectRoomsWhereArguments(kind)).Rooms.Select(slot => scenario.Level.Rooms[slot]!)];

    private static Room? Merge(RoomStructureScenario scenario, IReadOnlyCollection<Room> rooms)
        => new RoomMerging(scenario.Editor).Merge(rooms, static _ => true, static (_, _) => true);

    private static void SetSetting<T>(RoomStructureScenario scenario, SettingDescriptor<T> descriptor, T value)
        => _ = scenario.Editor.Settings.SetAsync(descriptor, value).Result;

    private static SectorSelection Select(RectangleInt2 area)
        => new() { Region = area };

    // A flip room; the step of the undo history that made it is forgotten.
    private static Room Flip(RoomStructureScenario scenario, Room room)
    {
        new FlipRooms(scenario.Editor).Make(room, 1);
        scenario.Editor.UndoManager.ClearAll();

        return room.AlternateRoom;
    }

    // A small room at the right side of room 2, which no portal leads to.
    private static Room AddSideRoom(RoomStructureScenario scenario)
    {
        var room = new Room(scenario.Level, 5, 5, Vector3.Zero, "Side") { Position = new VectorInt3(3 * (RoomSize - 2), 0, 0) };

        scenario.Level.Rooms[FreeSlot] = room;
        scenario.Room2.Sectors[RoomSize - 1, 2].SetHeight(SectorVerticalPart.Floor2, SectorEdge.XnZp, 512);
        scenario.Room2.Sectors[RoomSize - 1, 2].SetHeight(SectorVerticalPart.Ceiling2, SectorEdge.XnZp, 1024);

        return room;
    }

    private static void CreateSidePortal(RoomStructureScenario scenario, bool resetSelection)
    {
        Editor editor = scenario.Editor;

        editor.SelectedSectors = Select(new RectangleInt2(RoomSize - 1, 1, RoomSize - 1, 3));
        editor.SelectedObject = scenario.Camera;
        new RoomPortals(editor).Create(scenario.Room2, new RectangleInt2(RoomSize - 1, 1, RoomSize - 1, 3), PortalDirection.WallPositiveX, scenario.Level.Rooms[FreeSlot], resetSelection);
    }

    // A room that shares its front wall with the back wall of room 3.
    private static void AddRoomBehind(RoomStructureScenario scenario)
    {
        var room = new Room(scenario.Level, 9, 7, Vector3.Zero, "Behind") { Position = scenario.Room3.Position + new VectorInt3(3, 0, RoomSize - 2) };

        scenario.Level.Rooms[FreeSlot] = room;
        ShapeRoom(room);
        ShapeRoom(scenario.Room3);
    }

    private static void OverlapRooms(RoomStructureScenario scenario)
    {
        var room = new Room(scenario.Level, 9, 7, Vector3.Zero, "Over") { Position = scenario.Room3.Position + new VectorInt3(3, 0, RoomSize - 4) };

        scenario.Level.Rooms[FreeSlot] = room;
        ShapeRoom(room);
    }

    private static void LockRooms(RoomStructureScenario scenario)
        => scenario.Room0.Properties.Locked = scenario.Room2.Properties.Locked = true;

    private static void FillLevel(RoomStructureScenario scenario)
    {
        for (int slot = 0; slot < scenario.Level.Rooms.Length; slot++)
            scenario.Level.Rooms[slot] ??= new Room(scenario.Level, 3, 3, Vector3.Zero, "Filler") { Position = new VectorInt3(200, 0, 200) };
    }

    // Heights that differ at every sector, splits and textures on the walls, and a few walls inside.
    private static void ShapeRoom(Room room)
    {
        var texture = new TextureArea { Texture = TextureInvisible.Instance };

        for (int x = 0; x < room.NumXSectors; x++)
        {
            for (int z = 0; z < room.NumZSectors; z++)
            {
                Sector sector = room.Sectors[x, z];

                sector.Floor.SetHeight(256 * ((x + (2 * z)) % 4));
                sector.Ceiling.SetHeight(room.GetHighestCorner() - (256 * (x % 2)));

                if (sector.IsAnyWall)
                {
                    sector.SetHeight(SectorVerticalPart.Floor2, SectorEdge.XnZp, -256 * (1 + (z % 3)));
                    sector.SetHeight(SectorVerticalPart.Ceiling2, SectorEdge.XpZn, 5120 + (256 * (x % 3)));
                    sector.SetFaceTexture(SectorFace.Wall_PositiveX_QA, texture);
                    sector.SetFaceTexture(SectorFace.Wall_NegativeZ_Middle, texture);
                }
                else if (x == 6 && z == 2)
                {
                    sector.Type = SectorType.Wall;
                }
            }
        }
    }

    private sealed class Log([System.Runtime.CompilerServices.CallerMemberName] string name = "")
    {
        private readonly StringBuilder _text = new();

        public void Write(string title, Action<RoomStructureScenario> prepare, Action<RoomStructureScenario> action, TRVersion.Game game = TRVersion.Game.TRNG)
            => Write(title, prepare, s =>
            {
                action(s);
                return null;
            }, game);

        public void Write(string title, Action<RoomStructureScenario> prepare, Func<RoomStructureScenario, object?> action, TRVersion.Game game = TRVersion.Game.TRNG)
        {
            using var scenario = new RoomStructureScenario(game);
            Editor editor = scenario.Editor;

            prepare(scenario);

            foreach (Room room in scenario.Level.ExistingRooms)
                room.Rebuild(!editor.ShouldRelight);

            _text.Append("== ").AppendLine(title);
            _text.Append(ActionTrace.Of(editor, () => action(scenario)));
        }

        public void Verify()
            => Golden.Verify(Path.Combine(Golden.RepositoryRoot, "Tests", "TombEditor.Tests", "Rooms", "Goldens"), name, _text.ToString());
    }
}
