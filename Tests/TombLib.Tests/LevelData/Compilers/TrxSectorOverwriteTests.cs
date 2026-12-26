using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.Compilers;
using TombLib.LevelData.Compilers.Pathfinding;
using TombLib.LevelData.Compilers.Util;
using TombLib.LevelData.SectorEnums;

namespace TombLib.Tests.LevelData.Compilers;

/// <summary>What TRX gets beside the level file for a sector whose floor or ceiling leads to a room that the byte of the sector cannot name.</summary>
/// <remarks>It is not run in parallel: a compile changes the working folder of the process.</remarks>
[TestClass]
[DoNotParallelize]
public class TrxSectorOverwriteTests
{
    private const int Rooms = 257;
    private const ushort NoBox = 0xFFFF;

    [TestMethod]
    [DataRow(TRVersion.Game.TR1X)]
    [DataRow(TRVersion.Game.TR2X)]
    [DataRow(TRVersion.Game.TR3X)]
    public void TheBoxIsThePlainNumber_AlsoWhereTheLevelFileSharesItsWordWithTheFootstepSound(TRVersion.Game game)
    {
        Level level = CompileLevels.Build(StackBehindManyRooms, game);
        level.Settings.FastMode = true;
        level.Settings.RearrangeVerticalRooms = false;

        List<string> wrong = [];
        List<ushort> boxes = [];

        _ = CompiledLevel.Compile(level, compiler =>
        {
            var pathfinding = (PathfindingData)CompilerStateText.RequiredField(compiler, "_pathfinding");

            foreach (TrxSectorOverwrite edit in CompilerStateText.Entries(CompilerStateText.Call(compiler, "GenerateTrxSectorEdits")).OfType<TrxSectorOverwrite>())
            {
                int box = pathfinding.SectorBox(level.Rooms[edit.RoomIndex], edit.X, edit.Z);
                ushort expected = box == PathfindingData.NoBox ? NoBox : (ushort)box;

                boxes.Add(expected);

                if (edit.BaseSector.BoxIndex != expected)
                    wrong.Add($"room {edit.RoomIndex}, sector {edit.X}, {edit.Z}: {edit.BaseSector.BoxIndex} instead of {expected}");
            }

            return string.Empty;
        });

        Assert.AreEqual(0, wrong.Count, string.Join(Environment.NewLine, wrong));
        Assert.IsTrue(boxes.Contains(NoBox) && boxes.Exists(static box => box is > 0 and < NoBox), "The level has sectors with a box and sectors without one: " + string.Join(", ", boxes));
    }

    // The last two rooms stand on each other. An enemy cannot walk on one sector below the portal.
    private static void StackBehindManyRooms(LevelBuilder builder)
    {
        const int perRow = 16;

        for (int slot = 0; slot < Rooms - 2; slot++)
            builder.AddRoom("room " + slot, 3, 3, new VectorInt3(slot % perRow * 4, 0, slot / perRow * 4));

        RoomBuilder below = builder.AddRoom("below", 5, 5, new VectorInt3(perRow * 4, 0, 0));
        RoomBuilder above = builder.AddRoom("above", 5, 5, new VectorInt3(perRow * 4, Room.DefaultHeight, 0));

        below.Flags(new RectangleInt2(1, 1, 1, 1), SectorFlags.NotWalkableFloor);
        above.Portal(new RectangleInt2(1, 1, 2, 2), PortalDirection.Floor, below.Room);
    }
}
