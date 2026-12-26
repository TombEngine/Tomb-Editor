using Nickelony.Toolkit.Commands;
using System.Numerics;
using System.Text;
using System.Text.Json;
using TestSupport;
using TombEditor.Commands;
using TombEditor.SectorEditing;
using TombEditor.Tests.Characterization;
using TombEditor.Tests.Infrastructure;
using TombLib;
using TombLib.LevelData;

namespace TombEditor.Tests.Composition;

/// <summary>
/// Long random runs of the commands that shape rooms, with wall portals between the rooms: after every command each corner of the ground stands where the commands so far put it, seen in the
/// world and not in one room, and every portal leads to a room of the level. A corner that a portal, a neighbor room, an undo or a change of the size of a room lifts or lowers on the side ends
/// the run with the list of commands.
/// </summary>
[TestClass]
[DoNotParallelize]
public class PortalCornerTests
{
    private const int Click = Level.FullClickHeight;

    private static readonly JsonSerializerOptions s_json = new(JsonSerializerDefaults.Web);

    // Enough for every command to meet every kind of neighbor; the fixed seeds make a failure repeatable.
    private const int Seeds = 60;

    [TestMethod]
    public void ARaiseThroughAPortalNamesTheSectorsBeyondTheAreaThatItMoved()
        => WithJoinedRooms("A smooth raise beside a portal", static (rig, rooms) =>
        {
            const int raised = 4 * Click;
            int last = rooms.Opening - 1;

            SectorEditResult answer = Run(rig, SectorCommandIds.Raise, new { room = rooms.Slot, area = SectorAt(last, 2), amount = raised, smooth = true });

            Assert.AreEqual(raised, rooms.Other.Sectors[1, 2].Floor.XnZp, "The corner that touches the raised sector moved with it.");
            Assert.AreEqual(2, answer.AlsoMoved?.Count);
            CollectionAssert.AreEquivalent(new VectorInt2[] { new(last, 1), new(last - 1, 1), new(last - 1, 2), new(last - 1, 3), new(last, 3) }, FloorsOf(answer, rooms.Slot));
            CollectionAssert.AreEquivalent(new VectorInt2[] { new(1, 1), new(1, 2), new(1, 3) }, FloorsOf(answer, rooms.OtherSlot));
            Assert.IsNull(answer.Notes, "No sector of the area is in the opening.");

            answer = Run(rig, SectorCommandIds.Raise, new { room = rooms.Slot, area = SectorAt(1, 2), amount = raised, smooth = true });
            Assert.AreEqual(rooms.Slot, answer.AlsoMoved?.Single().Room, "A raise away from the portal changes one room.");

            answer = Run(rig, SectorCommandIds.Raise, new { room = rooms.Slot, area = SectorAt(1, 2), amount = raised });
            Assert.IsNull(answer.AlsoMoved, "Without smoothing only the area moves.");
        });

    [TestMethod]
    [DataRow("qa")]
    [DataRow("ws")]
    public void ARaiseOfTheWallInAnOpeningNamesTheFloorOrTheCeilingBehindIt(string part)
        => WithJoinedRooms("A raise of the walls in an opening", (rig, rooms) =>
        {
            var area = new { x0 = rooms.Opening, z0 = 2, x1 = rooms.Opening, z1 = 3 };
            int before = rooms.Other.Sectors[1, 2].Ceiling.XnZn;

            SectorEditResult answer = Run(rig, SectorCommandIds.Raise, new { room = rooms.Slot, area, amount = -Click, part, arrow = "cornerSW" });

            MovedSectors moved = answer.AlsoMoved?.Single() ?? throw new AssertFailedException("The answer names no other sector.");
            IReadOnlyList<SectorRect> behind = [new(1, 2, 1, 3)];

            Assert.AreEqual(rooms.OtherSlot, moved.Room);
            CollectionAssert.AreEqual(part == "qa" ? behind.ToArray() : null, moved.Floor?.ToArray());
            CollectionAssert.AreEqual(part == "ws" ? behind.ToArray() : null, moved.Ceiling?.ToArray());
            Assert.IsNull(moved.WallParts);
            Assert.AreEqual((part == "qa" ? -Click : 0, part == "ws" ? before - Click : before), (rooms.Other.Sectors[1, 2].Floor.XnZn, rooms.Other.Sectors[1, 2].Ceiling.XnZn));
            StringAssert.Contains(answer.Notes?.Single(), $"({rooms.Opening}, 2), ({rooms.Opening}, 3) are in the opening of a portal");
            StringAssert.Contains(answer.Notes?.Single(), $"(room {rooms.OtherSlot})");
        });

    [TestMethod]
    [DataRow(SectorCommandIds.Raise, "\"amount\": 512")]
    [DataRow(SectorCommandIds.Raise, "\"amount\": 512, \"smooth\": true")]
    [DataRow(SectorCommandIds.Raise, "\"amount\": -512, \"part\": \"ws\", \"smooth\": true")]
    [DataRow(SectorCommandIds.Raise, "\"amount\": 512, \"part\": \"floor2\"")]
    [DataRow(SectorCommandIds.Raise, "\"amount\": 512, \"arrow\": \"edgeE\"")]
    [DataRow(SectorCommandIds.Raise, "\"amount\": 512, \"oppositeDiagonal\": true")]
    [DataRow(SectorCommandIds.Randomize, "\"seed\": 3, \"surface\": \"floor\", \"direction\": \"up\"")]
    [DataRow(SectorCommandIds.Randomize, "\"seed\": 3, \"surface\": \"floor\", \"direction\": \"up\", \"sharp\": true")]
    [DataRow(SectorCommandIds.Realign, "\"surface\": \"floor\"")]
    [DataRow(SectorCommandIds.ConvertToQuads, "\"surface\": \"floor\"")]
    [DataRow(SectorCommandIds.Smooth, "\"surface\": \"floor\"")]
    [DataRow(SectorCommandIds.Average, "\"surface\": \"floor\"")]
    [DataRow(SectorCommandIds.Flatten, "\"surface\": \"floor\"")]
    [DataRow(SectorCommandIds.Reset, "")]
    [DataRow(SectorCommandIds.GridWalls, "")]
    [DataRow(SectorCommandIds.SetKind, "\"kind\": \"wall\"")]
    [DataRow(SectorCommandIds.SetKind, "\"kind\": \"floor\"")]
    [DataRow(SectorCommandIds.SetDiagonal, "\"target\": \"floorStep\"")]
    [DataRow(SectorCommandIds.SetDiagonal, "\"target\": \"wall\"")]
    public void NoSectorBeyondTheAreaMovesWithoutBeingNamed(string id, string arguments)
        => WithJoinedRooms($"{id} at a portal", (rig, rooms) =>
        {
            // The floors on both sides are uneven, so that every command has something to do.
            for (int x = 1; x < rooms.Opening; x++)
            {
                for (int z = 1; z < rooms.Room.NumZSectors - 1; z++)
                {
                    rooms.Room.Sectors[x, z].Floor.XnZp = ((x * 3) + z) * 100;
                    rooms.Other.Sectors[x, z].Floor.XpZn = ((x * 2) + z) * 100;
                }
            }

            foreach (int x0 in new[] { rooms.Opening, rooms.Opening - 1 })
            {
                string json = $"{{\"room\": {rooms.Slot}, \"area\": {{\"x0\": {x0}, \"z0\": 2, \"x1\": {rooms.Opening}, \"z1\": 3}}{(arguments.Length > 0 ? ", " : string.Empty)}{arguments}}}";
                var heights = rooms.Room.Level.ExistingRooms.ToDictionary(room => Array.IndexOf(rooms.Room.Level.Rooms, room), static room => new RoomHeightsSnapshot(room));

                CommandRunResult result = rig.Host.CreateRunner().RunAsync(GroupHostRig.CreateRequest(id, json)).GetAwaiter().GetResult();
                Assert.AreEqual(CommandRunOutcome.Completed, result.Outcome, result.Message);
                IReadOnlyList<MovedSectors> named = result.Value?.Deserialize<SectorEditResult>(s_json)?.AlsoMoved ?? [];

                foreach ((int slot, RoomHeightsSnapshot before) in heights)
                {
                    SectorHeightChange[] moved = [.. before.FindChanges().Where(change => slot != rooms.Slot || change.Position.X < x0 || change.Position.Y is < 2 or > 3)];
                    MovedSectors? named1 = named.SingleOrDefault(sectors => sectors.Room == slot);

                    AssertNamed(moved.Where(static change => change.Floor), named1?.Floor, $"floors of room {slot} from x {x0}");
                    AssertNamed(moved.Where(static change => change.Ceiling), named1?.Ceiling, $"ceilings of room {slot} from x {x0}");
                    AssertNamed(moved.Where(static change => change.WallParts), named1?.WallParts, $"wall parts of room {slot} from x {x0}");
                }
            }
        });

    private static void AssertNamed(IEnumerable<SectorHeightChange> moved, IReadOnlyList<SectorRect>? named, string what)
        => CollectionAssert.AreEquivalent(moved.Select(static change => change.Position).ToArray(), SectorsOf(named), what);

    private static VectorInt2[] FloorsOf(SectorEditResult answer, int slot)
        => SectorsOf(answer.AlsoMoved?.Single(sectors => sectors.Room == slot).Floor);

    private static VectorInt2[] SectorsOf(IReadOnlyList<SectorRect>? rectangles)
    {
        return
        [
            .. (rectangles ?? []).SelectMany(static rectangle => Enumerable.Range(rectangle.X0, rectangle.X1 - rectangle.X0 + 1)
                .SelectMany(x => Enumerable.Range(rectangle.Z0, rectangle.Z1 - rectangle.Z0 + 1).Select(z => new VectorInt2(x, z))))
        ];
    }

    private static object SectorAt(int x, int z)
        => new { x0 = x, z0 = z, x1 = x, z1 = z };

    private static SectorEditResult Run(GroupHostRig rig, string id, object arguments)
    {
        CommandRunResult result = rig.Host.CreateRunner().RunAsync(GroupHostRig.CreateRequest(id, JsonSerializer.Serialize(arguments, s_json))).GetAwaiter().GetResult();

        Assert.AreEqual(CommandRunOutcome.Completed, result.Outcome, result.Message);

        return result.Value?.Deserialize<SectorEditResult>(s_json) ?? throw new AssertFailedException("The command has no answer.");
    }

    // Two rooms side by side on X: the wall sectors at the X of the opening lie over the floor sectors at X 1 of the other room.
    private static void WithJoinedRooms(string name, Action<GroupHostRig, JoinedRooms> test)
    {
        StaWorker.Run(
            name,
            () =>
            {
                using var guard = new WindowCreationGuard();
                (Workspace workspace, FixtureHandles _) = FixtureWorkspace.Create(FixtureKind.TombEngine);
                using GroupHostRig rig = GroupHostRig.Create(workspace);
                Level level = workspace.Level;
                (int slot, Room room) = AddRoom(60);
                int last = room.NumXSectors - 2;
                (int otherSlot, Room other) = AddRoom(60 + last);

                room.AddObject(level, new PortalInstance(new RectangleInt2(last + 1, 1, last + 1, room.NumZSectors - 2), PortalDirection.WallPositiveX, other));
                test(rig, new JoinedRooms(slot, room, otherSlot, other, last + 1));

                return true;

                (int Slot, Room Room) AddRoom(int x)
                {
                    int free = Array.FindIndex(level.Rooms, static other => other is null);

                    level.Rooms[free] = new Room(level, 6, 6, Vector3.One, $"Room {free}") { Position = new VectorInt3(x, 0, 60) };

                    return (free, level.Rooms[free]);
                }
            });
    }

    private sealed record JoinedRooms(int Slot, Room Room, int OtherSlot, Room Other, int Opening);

    [TestMethod]
    public void NoCommandMovesACornerOfTheGroundThatItWasNotAskedToMove()
    {
        var failures = new StringBuilder();

        for (int seed = 0; seed < Seeds; seed++)
        {
            if (Run(seed, 40) is { } failure)
                failures.AppendLine(failure);
        }

        Assert.AreEqual(string.Empty, failures.ToString());
    }

    private static string? Run(int seed, int steps)
    {
        return StaWorker.Run(
            "A run of commands",
            () =>
            {
                using var guard = new WindowCreationGuard();
                (Workspace workspace, FixtureHandles _) = FixtureWorkspace.Create(FixtureKind.TombEngine);

                try
                {
                    using var rig = GroupHostRig.Create(workspace);

                    return new PortalCornerWalk(workspace, rig, new Random(seed)).Run(steps) is { } failure ? $"Seed {seed}: {failure}" : null;
                }
                finally
                {
                    workspace.Dispose();
                }
            });
    }
}
