using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.RoomEditing;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorStructs;

namespace TombLib.Data.Tests.LevelData;

/// <summary>What a room does with its sectors when its size changes.</summary>
[TestClass]
public class RoomTests
{
    private const int Click = Level.FullClickHeight;

    [TestMethod]
    public void MovingTheFloorAndTheCeilingOfARoomMovesTheStepHalvesAndTheSplitsToo()
    {
        const int down = -2 * Click, up = 3 * Click;

        Level level = Level.CreateSimpleLevel();
        Room room = new RandomRooms(seed: 5, maxSplits: 2).Create(level, 0, 0);
        Sector[,] before = (Sector[,])room.Sectors.Clone();

        foreach (VectorInt2 position in InnerSectors())
            before[position.X, position.Y] = room.Sectors[position.X, position.Y].Clone();

        // Without a fill for new sectors the two heights are the distances that the floor and the ceiling move, as when somebody drags the floor or the ceiling of a room.
        RoomArea.Resize(room, level, room.LocalArea, down, up, useFloor: null);

        foreach (VectorInt2 position in InnerSectors())
        {
            Sector expected = before[position.X, position.Y];
            expected.Floor.Offset(down);
            expected.Ceiling.Offset(up);

            for (SectorEdge corner = 0; corner < SectorEdge.Count; corner++)
            {
                foreach (SectorSplit split in expected.ExtraFloorSplits)
                    split.SetEdge(corner, split.GetEdge(corner) + down);

                foreach (SectorSplit split in expected.ExtraCeilingSplits)
                    split.SetEdge(corner, split.GetEdge(corner) + up);
            }

            Assert.AreEqual(SectorText.Describe(expected), SectorText.Describe(room.Sectors[position.X, position.Y]), $"The sector {position}.");
        }

        static IEnumerable<VectorInt2> InnerSectors()
            => from x in Enumerable.Range(1, RandomRooms.Size - 2) from z in Enumerable.Range(1, RandomRooms.Size - 2) select new VectorInt2(x, z);
    }
}
