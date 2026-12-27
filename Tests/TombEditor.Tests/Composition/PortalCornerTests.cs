using System.Numerics;
using System.Text;
using TestSupport;
using TombEditor.Commands;
using TombEditor.Tests.Characterization;
using TombEditor.Tests.Infrastructure;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorStructs;
using TombLib.Rendering;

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

    // Enough for every command to meet every kind of neighbor; the fixed seeds make a failure repeatable.
    private const int Seeds = 60;

    [TestMethod]
    public void ASmoothRaiseMovesTheCornerBehindAPortal_AndARaiseAwayFromItDoesNot()
        => WithJoinedRooms("A smooth raise beside a portal", static (sectors, rooms) =>
        {
            const int Raised = 4 * Click;
            int last = rooms.Opening - 1;
            SectorSurface[] before = FloorsOf(rooms.Other);

            sectors.Raise(rooms.Room, new RectangleInt2(last, 2, last, 2), Raised, SectorVerticalPart.QA, true, false, ArrowType.EntireFace);

            Assert.AreEqual(Raised, rooms.Other.Sectors[1, 2].Floor.XnZp, "The corner that touches the raised sector moved with it.");
            Assert.AreEqual(3, FloorsOf(rooms.Other).Zip(before).Count(static floors => !floors.First.Equals(floors.Second)), "The floors around that corner, and no other.");

            before = FloorsOf(rooms.Other);
            sectors.Raise(rooms.Room, new RectangleInt2(1, 2, 1, 2), Raised, SectorVerticalPart.QA, true, false, ArrowType.EntireFace);

            CollectionAssert.AreEqual(before, FloorsOf(rooms.Other), "A raise away from the portal changes one room.");
        });

    [TestMethod]
    [DataRow(SectorVerticalPart.QA)]
    [DataRow(SectorVerticalPart.WS)]
    public void ARaiseOfTheWallInAnOpeningMovesTheFloorOrTheCeilingBehindIt(SectorVerticalPart part)
        => WithJoinedRooms("A raise of the walls in an opening", (sectors, rooms) =>
        {
            int before = rooms.Other.Sectors[1, 2].Ceiling.XnZn;

            sectors.Raise(rooms.Room, new RectangleInt2(rooms.Opening, 2, rooms.Opening, 3), -Click, part, false, false, ArrowType.CornerSW);

            bool isFloor = part == SectorVerticalPart.QA;
            Assert.AreEqual((isFloor ? -Click : 0, isFloor ? before : before - Click), (rooms.Other.Sectors[1, 2].Floor.XnZn, rooms.Other.Sectors[1, 2].Ceiling.XnZn));
        });

    private static SectorSurface[] FloorsOf(Room room)
        => [.. room.Sectors.Cast<Sector>().Select(static sector => sector.Floor)];

    // Two rooms side by side on X: the wall sectors at the X of the opening lie over the floor sectors at X 1 of the other room.
    private static void WithJoinedRooms(string name, Action<SectorServices, JoinedRooms> test)
    {
        StaWorker.Run(
            name,
            () =>
            {
                using var guard = new WindowCreationGuard();
                (Workspace workspace, FixtureHandles _) = FixtureWorkspace.Create(FixtureKind.TombEngine);
                Level level = workspace.Level;
                Room room = AddRoom(60);
                int last = room.NumXSectors - 2;
                Room other = AddRoom(60 + last);

                room.AddObject(level, new PortalInstance(new RectangleInt2(last + 1, 1, last + 1, room.NumZSectors - 2), PortalDirection.WallPositiveX, other));
                test(workspace.Get<SectorServices>(), new JoinedRooms(room, other, last + 1));

                return true;

                Room AddRoom(int x)
                {
                    int free = Array.FindIndex(level.Rooms, static other => other is null);

                    level.Rooms[free] = new Room(level, 6, 6, Vector3.One, $"Room {free}") { Position = new VectorInt3(x, 0, 60) };

                    return level.Rooms[free];
                }
            });
    }

    private sealed record JoinedRooms(Room Room, Room Other, int Opening);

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
                    return new PortalCornerWalk(workspace, new Random(seed)).Run(steps) is { } failure ? $"Seed {seed}: {failure}" : null;
                }
                finally
                {
                    workspace.Dispose();
                }
            });
    }
}
