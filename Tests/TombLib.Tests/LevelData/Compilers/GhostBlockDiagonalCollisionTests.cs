using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.Compilers;
using TombLib.LevelData.Compilers.Pathfinding;
using TombLib.LevelData.Engines;
using TombLib.LevelData.SectorCollision;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorEnums.Extensions;
using TombLib.LevelData.SectorStructs;
using TombLib.Tests.LevelData.Compilers.Pathfinding;

namespace TombLib.Tests.LevelData.Compilers;

/// <summary>
/// The collision of a ghost block with a diagonal of its own. Over any drawn sector it is what the compilers write for a drawn step or wall of the shape that comes out, and enemies get the same
/// boxes. What the drawn sector or the game cannot hold is built and has a warning.
/// </summary>
[TestClass]
public class GhostBlockDiagonalCollisionTests
{
    private const int Click = Level.FullClickHeight;
    private const int X = 2;
    private const int Z = 2;

    private static readonly DiagonalSplit[] s_splits = [DiagonalSplit.XnZp, DiagonalSplit.XpZp, DiagonalSplit.XpZn, DiagonalSplit.XnZn];

    [TestMethod]
    [DataRow(TRVersion.Game.TR2)]
    [DataRow(TRVersion.Game.TR2X)]
    [DataRow(TRVersion.Game.TR4)]
    [DataRow(TRVersion.Game.TombEngine)]
    public void ItCompilesAsADrawnSectorOfTheSameShape(TRVersion.Game game)
    {
        foreach (DiagonalSplit split in s_splits)
        {
            foreach (bool wall in new[] { false, true })
            {
                foreach ((string name, SectorSurface drawnFloor) in DrawnFloors(split))
                {
                    foreach (SectorSurface offsets in new[] { Halves(split, 2, 0), Halves(split, 0, 1), Tilted(split) })
                    {
                        Room ghostRoom = CreateRoom(game, drawnFloor);
                        var ghostBlock = new GhostBlockInstance { SectorPosition = new VectorInt2(X, Z) };
                        ghostBlock.SetShape(offsets, wall ? Halves(split, 0, -1) : default, wall);
                        ghostRoom.AddObject(ghostRoom.Level, ghostBlock);

                        Room drawnRoom = CreateRoom(game, ghostRoom.Sectors[X, Z].GetCollisionSurface(floor: true));
                        drawnRoom.Sectors[X, Z].Ceiling = ghostRoom.Sectors[X, Z].GetCollisionSurface(floor: false);

                        if (wall)
                            drawnRoom.Sectors[X, Z].Type = SectorType.Wall;

                        string message = $"{split}, {(wall ? "wall" : "step")}, {name}, {offsets.XnZp} {offsets.XpZp} {offsets.XpZn} {offsets.XnZn}";
                        Assert.AreEqual(Compile(drawnRoom, game, out _), Compile(ghostRoom, game, out _), message);
                        Assert.AreEqual(CompiledPathfinding.Dump(drawnRoom.Level), CompiledPathfinding.Dump(ghostRoom.Level), message);
                    }
                }
            }
        }
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR4, 1)]
    [DataRow(TRVersion.Game.TR2X, 1)]
    [DataRow(TRVersion.Game.TR2, 2)]
    public void ADiagonalAlongTheOtherLineThanTheDrawnOneHasAWarning(TRVersion.Game game, int expected)
    {
        Room room = CreateRoom(game, Halves(DiagonalSplit.XpZp, 2, 0));
        room.AddObject(room.Level, new GhostBlockInstance { SectorPosition = new VectorInt2(X, Z), Floor = Halves(DiagonalSplit.XnZp, 1, 0) });

        Compile(room, game, out List<string> warnings);

        Assert.AreEqual(expected, warnings.Count, string.Join('\n', warnings));
        StringAssert.StartsWith(warnings[0], $"The ghost block in room '{room}' at {new VectorInt2(X, Z)} cuts the floor along the other diagonal than the drawn one.");
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR1, 2)]
    [DataRow(TRVersion.Game.TR2, 2)]
    [DataRow(TRVersion.Game.TR1X, 0)]
    [DataRow(TRVersion.Game.TR3, 0)]
    [DataRow(TRVersion.Game.TR4, 0)]
    public void AWallHalfHasAWarningInAGameWithOneSlopeForASurface(TRVersion.Game game, int expected)
    {
        Room room = CreateRoom(game, default);
        var ghostBlock = new GhostBlockInstance { SectorPosition = new VectorInt2(X, Z) };
        room.AddObject(room.Level, ghostBlock);
        ghostBlock.SetDiagonalWall();

        Compile(room, game, out List<string> warnings);

        Assert.AreEqual(expected, warnings.Count, string.Join('\n', warnings));

        if (expected > 0)
        {
            StringAssert.StartsWith(warnings[0], $"Diagonal floor step of the ghost block in room '{room}' at {new VectorInt2(X, Z)}: the game writes one slope for the whole floor");
            StringAssert.EndsWith(warnings[0], "and the wall half is not solid.");
        }
    }

    [TestMethod]
    public void CrossingHalvesOfAGhostBlockHaveTheWarningOfADrawnStep()
    {
        SectorSurface offsets = Halves(DiagonalSplit.XnZp, 1, 0);
        offsets.SetStepDiagonal(0, 2 * Click);
        Room room = CreateRoom(TRVersion.Game.TR4, default);
        room.AddObject(room.Level, new GhostBlockInstance { SectorPosition = new VectorInt2(X, Z), Floor = offsets });

        Compile(room, TRVersion.Game.TR4, out List<string> warnings);

        StringAssert.StartsWith(warnings.Single(), "Diagonal floor step of the ghost block in room");
        StringAssert.Contains(warnings.Single(), "has two halves that cross");
    }

    // The floors that the ghost block is put over: flat, a slope, a fold along each line, and a drawn step along each line.
    private static IEnumerable<(string Name, SectorSurface Floor)> DrawnFloors(DiagonalSplit split)
    {
        DiagonalSplit across = s_splits[(Array.IndexOf(s_splits, split) + 1) % s_splits.Length];

        yield return ("flat", Even(4));
        yield return ("slope", new SectorSurface { XnZp = 4 * Click, XpZp = 5 * Click, XpZn = 5 * Click, XnZn = 4 * Click });
        yield return ("fold", Fold(split));
        yield return ("fold across", Fold(across));
        yield return ("step", Halves(split, 5, 4));
        yield return ("step of the other half", Halves(split.GetOpposite(), 5, 4));
        yield return ("step across", Halves(across, 5, 4));
    }

    private static SectorSurface Even(int clicks)
    {
        var surface = new SectorSurface();
        surface.SetHeight(clicks * Click);

        return surface;
    }

    private static SectorSurface Fold(DiagonalSplit split)
    {
        SectorSurface surface = Even(4);
        surface.SetHeight(split.GetMainCorner(), 5 * Click);

        return surface;
    }

    private static SectorSurface Halves(DiagonalSplit split, int main, int step)
    {
        SectorSurface surface = Even(main);
        surface.DiagonalSplit = split;
        surface.SetHeight(split.GetApex(), step * Click);

        return surface;
    }

    private static SectorSurface Tilted(DiagonalSplit split)
    {
        SectorSurface surface = Halves(split, 2, -1);
        surface.SetHeight(split.GetMainCorner(), 3 * Click);
        surface.SetStepDiagonal(Click, 0);

        return surface;
    }

    private static Room CreateRoom(TRVersion.Game game, SectorSurface floor)
    {
        var builder = new LevelBuilder(game);
        Room room = builder.AddRoom("Room", 5, 5, ceiling: 16 * Click).Room;
        room.Sectors[X, Z].Floor = floor;

        return builder.Build().ExistingRooms[0];
    }

    // The height and the floor data words of both surfaces, or their planes and walls in TombEngine. A game of TRX has the words of its one slope and those of the triangles.
    private static string Compile(Room room, TRVersion.Game game, out List<string> warnings)
    {
        var position = new VectorInt2(X, Z);
        warnings = [];

        if (game == TRVersion.Game.TombEngine)
        {
            var (floor, ceiling) = RoomSectorShape.Read(room, position, SectorShapeRules.TombEngine);
            return Planes(floor) + " | " + Planes(ceiling);
        }

        var reporter = new CollectingProgressReporter();
        var compiler = new LevelCompilerClassicTR(room.Level, "level.out", reporter);
        var (floorShape, ceilingShape) = RoomSectorShape.Read(room, position, SectorShapeRules.OfClassic(EngineSpec.Of(game).Sectors));
        TRVersion.Game[] passes = game.Native() == game ? [game] : [game.Native(), game];
        string text = string.Join(" & ", passes.Select(pass => Words(floorShape, ceilingShape.Max, isCeiling: false, pass) + " | " + Words(ceilingShape, floorShape.Min, isCeiling: true, pass)));
        warnings = reporter.Warnings;

        return text;

        string Words(RoomSectorShape shape, int oppositeExtreme, bool isCeiling, TRVersion.Game pass)
        {
            var words = new List<ushort>();
            int lastFunction = -1;
            compiler.BuildFloorDataCollision(shape, oppositeExtreme, isCeiling, words, ref lastFunction, room, position, pass);

            return $"{LevelCompilerClassicTR.SectorHeightOf(shape, isCeiling)}: {string.Join(' ', words.Select(static word => word.ToString("x4")))}";
        }

        static string Planes(RoomSectorShape shape)
            => $"{shape.IsSplit} {shape.SplitDirectionIsXEqualsZ} {shape.SplitWallFirst} {shape.SplitWallSecond} {shape.GetSplitPlane(true, 0)} {shape.GetSplitPlane(false, 0)}";
    }
}
