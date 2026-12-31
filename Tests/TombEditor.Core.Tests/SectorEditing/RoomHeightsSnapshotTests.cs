using TestSupport;
using TombEditor.SectorEditing;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.SectorEditing;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorStructs;

namespace TombEditor.Tests.SectorEditing;

/// <summary>
/// One drag of a shape tool changes the heights on every move of the mouse, each time from the snapshot taken at its start. However the mouse got to a place, the room is then the same
/// as if it had gone there at once.
/// </summary>
[TestClass]
public sealed class RoomHeightsSnapshotTests
{
    private const int Step = Level.FullClickHeight;

    [TestMethod]
    [DataRow(SectorVerticalPart.QA)]
    [DataRow(SectorVerticalPart.WS)]
    [DataRow(SectorVerticalPart.Floor2)]
    [DataRow(SectorVerticalPart.Ceiling2)]
    public void ADragWithWholeSectorsDependsOnlyOnWhereTheMouseIs(SectorVerticalPart part)
    {
        AssertWayDoesNotMatter((room, value) =>
        {
            for (int x = 1; x < RandomRooms.Size - 1; x++)
            {
                for (int z = 1; z < RandomRooms.Size - 1; z++)
                {
                    SectorHeights.Raise(room, x, z, part, value * x * Step);
                    room.Sectors[x, z].FixHeights();
                }
            }
        });
    }

    [TestMethod]
    [DataRow(SectorVerticalPart.QA)]
    [DataRow(SectorVerticalPart.WS)]
    [DataRow(SectorVerticalPart.Floor2)]
    [DataRow(SectorVerticalPart.Ceiling2)]
    public void ADragOfTheCornersDependsOnlyOnWhereTheMouseIs(SectorVerticalPart part)
    {
        SectorRegion inside = new RectangleInt2(1, 1, RandomRooms.Size - 2, RandomRooms.Size - 2);

        AssertWayDoesNotMatter((room, value) =>
        {
            for (int x = 1; x < RandomRooms.Size; x++)
            {
                for (int z = 1; z < RandomRooms.Size; z++)
                    SectorRegionCorners.ModifyHeight(room, x, z, part, value * z * Step, inside);
            }
        });
    }

    [TestMethod]
    public void ADetachedStepHalfComesBackWhenTheMouseDoes()
    {
        var room = new Room(Level.CreateSimpleLevel(), 5, 5, System.Numerics.Vector3.One);
        Sector sector = room.Sectors[2, 2];
        sector.Floor.DiagonalSplit = DiagonalSplit.XnZn;
        sector.Floor.SetStepDiagonal(0, 0);
        SectorSurface before = sector.Floor;

        var snapshot = new RoomHeightsSnapshot(room);
        SectorHeights.Raise(room, 2, 2, SectorVerticalPart.QA, -3 * Step);
        sector.FixHeights();
        Assert.AreEqual((-3 * Step, -3 * Step), sector.Floor.GetStepDiagonal(), "The step half may not stand above the main half.");

        snapshot.Restore();

        Assert.AreEqual(before, sector.Floor);
        Assert.AreEqual((0, 0), sector.Floor.GetStepDiagonal());
    }

    // Applies a drag to the same random rooms twice: over several places to the last one, and straight to the last one.
    private static void AssertWayDoesNotMatter(Action<Room, int> move)
    {
        var random = new Random(37);

        for (int seed = 0; seed < 60; seed++)
        {
            int last = random.Next(-3, 4);

            Assert.AreEqual(Drag(last), Drag(-4, 6, -9, 2, last), $"Room {seed}, moved to {last}.");

            string Drag(params int[] places)
            {
                Room room = new RandomRooms(seed, maxSplits: 2).Create(Level.CreateSimpleLevel(), 0, 0);
                var snapshot = new RoomHeightsSnapshot(room);

                foreach (int place in places)
                {
                    snapshot.Restore();
                    move(room, place);
                }

                return string.Join('\n', room.Sectors.Cast<Sector>().Select(SectorText.Describe));
            }
        }
    }
}
