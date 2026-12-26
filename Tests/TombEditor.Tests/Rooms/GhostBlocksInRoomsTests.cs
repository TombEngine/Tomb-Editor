using System.Numerics;
using TombEditor.Commands.CopyPaste;
using TombEditor.Rooms;
using TombEditor.Tests.RoomStructureUndo;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorEnums.Extensions;
using TombLib.LevelData.SectorStructs;
using TombLib.Utils;

namespace TombEditor.Tests.Rooms;

/// <summary>What becomes of ghost blocks with a diagonal of their own when their room is turned, split, merged, cropped, copied or gets a flip room.</summary>
[TestClass]
[DoNotParallelize]
public class GhostBlocksInRoomsTests
{
    private const int Click = Level.FullClickHeight;

    private static readonly VectorInt2 s_step = new(3, 4);
    private static readonly VectorInt2 s_wall = new(7, 5);

    [TestMethod]
    [DataRow(false, 1)]
    [DataRow(false, -1)]
    [DataRow(false, 2)]
    [DataRow(true, 0)]
    [DataRow(true, 2)]
    public void ATurnAndAMirrorTurnThem_AndUndoAndRedoAreExact(bool mirror, int quarters)
    {
        using RoomStructureScenario scenario = CreateScenario();
        scenario.Editor.Service<FlipRooms>().Make(scenario.Room3, 2);
        scenario.Editor.UndoManager.ClearAll();
        var transformation = new RectTransformation { MirrorX = mirror, QuadrantRotation = quarters };
        IReadOnlyList<Room> turned = [];

        scenario.AssertRoundTrip(() =>
        {
            turned = scenario.Editor.Service<RoomTransforms>().Transform([scenario.Room3], transformation, static _ => true) ?? [];
            AssertTurned(turned);
        });

        AssertTurned(turned);

        scenario.Editor.UndoManager.Undo();
        AssertShapes(scenario.Room3, s_step, s_wall);
        AssertShapes(scenario.Room3.AlternateRoom, s_step, s_wall);

        void AssertTurned(IReadOnlyList<Room> rooms)
        {
            Assert.AreEqual(2, rooms.Count, "The room and its flip room.");

            foreach (Room room in rooms)
            {
                GhostBlockInstance step = GetGhostBlock(room, transformation.Transform(s_step, room.SectorSize));
                GhostBlockInstance wall = GetGhostBlock(room, transformation.Transform(s_wall, room.SectorSize));

                Assert.AreEqual(Turned(DiagonalSplit.XnZp), step.Floor.DiagonalSplit);
                Assert.AreEqual(Turned(DiagonalSplit.XpZp), step.Ceiling.DiagonalSplit);
                Assert.AreEqual(3 * Click, step.Floor.GetHeight(step.Floor.DiagonalSplit.GetMainCorner(), SurfaceHalf.Main));
                Assert.AreEqual(Click, step.Floor.GetHeight(step.Floor.DiagonalSplit.GetApex(), SurfaceHalf.Step));
                Assert.IsTrue(wall.HasWallHalf);
                Assert.AreEqual(Turned(DiagonalSplit.XnZn), wall.Floor.DiagonalSplit);
                Assert.AreEqual(-2 * Click, wall.Floor.GetHeight(wall.Floor.DiagonalSplit.GetApex(), SurfaceHalf.Step));
            }
        }

        DiagonalSplit Turned(DiagonalSplit split)
        {
            // The corners in the order of a turn to the left.
            DiagonalSplit[] around = [DiagonalSplit.XpZp, DiagonalSplit.XnZp, DiagonalSplit.XnZn, DiagonalSplit.XpZn];
            int corner = Array.IndexOf(around, split);

            if (mirror)
                corner ^= 1;

            return around[(corner + quarters + 4) % 4];
        }
    }

    [TestMethod]
    public void ASplitCutsThemWithTheirSectors()
    {
        using RoomStructureScenario scenario = CreateScenario();

        scenario.AssertRoundTrip(() => scenario.Editor.Service<RoomSplitting>().Split(scenario.Room3, new RectangleInt2(1, 1, 5, 18)));

        Room[] rooms = [.. scenario.Level.ExistingRooms.Where(static room => room.GhostBlocks.Any())];

        Assert.AreEqual(2, rooms.Length);
        AssertShape(GetGhostBlock(rooms.Single(static room => room.NumXSectors == 7), s_step), CreateStep());
        AssertShape(rooms.Single(static room => room.NumXSectors != 7).GhostBlocks.Single(), CreateWall());
    }

    [TestMethod]
    public void AnInnerPartTakesThemAlong()
    {
        using RoomStructureScenario scenario = CreateScenario();
        Room split = scenario.Room3;

        scenario.AssertRoundTrip(() => split = scenario.Editor.Service<RoomSplitting>().Split(scenario.Room3, new RectangleInt2(3, 4, 8, 8)));

        AssertShapes(split, new VectorInt2(1, 1), new VectorInt2(5, 2));
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void AMergeMovesThemToTheMergedRoom(bool flipped)
    {
        using RoomStructureScenario scenario = CreateScenario();
        AddGhostBlocks(scenario.Level, scenario.Room1);

        // The merged room has a flip room when one of the two has one, which gets the ghost blocks of the other room too.
        if (flipped)
            scenario.Editor.Service<FlipRooms>().Make(scenario.Room0, 1);

        scenario.Editor.UndoManager.ClearAll();
        Room? merged = null;

        scenario.AssertRoundTrip(() => merged = scenario.Editor.Service<RoomMerging>().Merge([scenario.Room0, scenario.Room1], static _ => true, static (_, _) => true));

        Assert.IsNotNull(merged);
        Assert.AreEqual(flipped, merged.AlternateRoom is not null);

        foreach (Room room in merged.Versions)
            AssertShapes(room, s_step + new VectorInt2(18, 0), s_wall + new VectorInt2(18, 0));
    }

    [TestMethod]
    public void ACropKeepsThem()
    {
        using RoomStructureScenario scenario = CreateScenario();

        scenario.AssertRoundTrip(() => scenario.Editor.Service<RoomCropping>().Crop(scenario.Room3, new RectangleInt2(1, 2, 12, 12), useFloor: false));

        AssertShapes(scenario.Room3, s_step - new VectorInt2(1, 2), s_wall - new VectorInt2(1, 2));
    }

    [TestMethod]
    public void ACopiedRoomAndAFlipRoomHaveThemToo()
    {
        using RoomStructureScenario scenario = CreateScenario();

        AssertShapes(scenario.Editor.Service<NewRooms>().Copy(scenario.Room3), s_step, s_wall);

        scenario.Editor.Service<FlipRooms>().Make(scenario.Room3, 1);
        AssertShapes(scenario.Room3.AlternateRoom, s_step, s_wall);

        scenario.Editor.SelectedRooms = [scenario.Room3];
        byte[] copied = ClipboardHelper.ToBytes(scenario.Editor.Service<LevelClipboard>().CopyRooms(Vector2.Zero));
        HashSet<Room> before = [.. scenario.Level.ExistingRooms];

        scenario.Editor.Service<LevelClipboard>().AddRooms(ClipboardHelper.FromBytes<RoomClipboardData>(copied) ?? throw new InvalidOperationException(), new VectorInt2(60, 0));

        foreach (Room room in scenario.Level.ExistingRooms.Where(room => !before.Contains(room)))
            AssertShapes(room, s_step, s_wall);
    }

    private static RoomStructureScenario CreateScenario()
    {
        var scenario = new RoomStructureScenario();
        AddGhostBlocks(scenario.Level, scenario.Room3);

        return scenario;
    }

    private static void AddGhostBlocks(Level level, Room room)
    {
        GhostBlockInstance step = CreateStep();
        GhostBlockInstance wall = CreateWall();

        step.SectorPosition = s_step;
        wall.SectorPosition = s_wall;
        room.AddObject(level, step);
        room.AddObject(level, wall);
    }

    // A step in the floor whose lower half is tilted, and one in the ceiling along the other line.
    private static GhostBlockInstance CreateStep()
    {
        var floor = new SectorSurface { XnZp = 3 * Click, XpZp = 3 * Click, XpZn = Click, XnZn = 3 * Click, DiagonalSplit = DiagonalSplit.XnZp };
        floor.SetStepDiagonal(0, 2 * Click);

        return new GhostBlockInstance { Floor = floor, Ceiling = new SectorSurface { XpZp = -4 * Click, XnZp = -4 * Click, XpZn = -4 * Click, DiagonalSplit = DiagonalSplit.XpZp } };
    }

    private static GhostBlockInstance CreateWall()
    {
        var wall = new GhostBlockInstance();
        wall.SetShape(new SectorSurface { XpZp = -2 * Click, DiagonalSplit = DiagonalSplit.XnZn }, new SectorSurface { DiagonalSplit = DiagonalSplit.XnZn }, wallHalf: true);

        return wall;
    }

    private static GhostBlockInstance GetGhostBlock(Room? room, VectorInt2 position)
        => room?.GetSectorTry(position)?.GhostBlock ?? throw new AssertFailedException($"No ghost block at {position} in {room}.");

    private static void AssertShapes(Room? room, VectorInt2 step, VectorInt2 wall)
    {
        AssertShape(GetGhostBlock(room, step), CreateStep());
        AssertShape(GetGhostBlock(room, wall), CreateWall());
    }

    private static void AssertShape(GhostBlockInstance ghostBlock, GhostBlockInstance expected)
        => Assert.IsTrue(ghostBlock.HasShape(expected.Floor, expected.Ceiling, expected.HasWallHalf), ghostBlock.ToString());
}
