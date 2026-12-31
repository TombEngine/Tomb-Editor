using System.IO;
using System.Text;
using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.Compilers;
using TombLib.LevelData.Engines;
using TombLib.LevelData.SectorCollision;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorEnums.Extensions;
using TombLib.LevelData.SectorStructs;

namespace TombLib.Tests.LevelData.Compilers;

/// <summary>
/// The collision and the portals of sectors with a ghost block on every kind of floor and ceiling that has a diagonal: folds, diagonal steps, diagonal walls,
/// and floor and ceiling portals through them. Each line of the golden is one floor and one ceiling: the portal as it is drawn and as the collision has it, the
/// classic floor data words of a game with one slope per surface, of its TRX variant and of a game with triangles, and the two planes of TombEngine.
/// </summary>
[TestClass]
public class GhostBlockCollisionGoldenTests
{
    private const int Click = Level.FullClickHeight;

    private static readonly string s_goldenFolder = Path.Combine(Golden.RepositoryRoot, "Tests", "TombLib.Tests", "LevelData", "Compilers", "Goldens");

    // The compilers differ between these games only: one slope per surface, the triangles of TRX beside it, triangles in the floor data, and planes.
    private static readonly TRVersion.Game[] s_games = [TRVersion.Game.TR2, TRVersion.Game.TR2X, TRVersion.Game.TR4, TRVersion.Game.TombEngine];
    private static readonly DiagonalSplit[] s_splits = [DiagonalSplit.XnZp, DiagonalSplit.XpZp, DiagonalSplit.XpZn, DiagonalSplit.XnZn];

    // The offsets of a ghost block in clicks: at the main corner, at the two ends of the diagonal and at the apex of the split of its sector. The last two bring
    // the main half of the floor steps down to the lower half, the second of them with the lower half raised.
    private static readonly (string Name, int Main, int Low, int High, int Apex)[] s_offsets =
    [
        ("zero", 0, 0, 0, 0),
        ("even", 1, 1, 1, 1),
        ("apex", 0, 0, 0, 1),
        ("main", 9, 0, 0, 0),
        ("ends", 0, 1, 1, 0),
        ("twisted", 0, 0, 1, 2),
        ("level", -2, -2, -2, 0),
        ("turned", -2, -2, -2, 2)
    ];

    [TestMethod]
    public void TheCollisionOfGhostBlocksOnDiagonals()
        => Golden.Verify(s_goldenFolder, "GhostBlocksOnDiagonals.collision", Describe(OnDiagonals));

    [TestMethod]
    public void TheCollisionAndPortalsOfGhostBlocksOverPortals()
        => Golden.Verify(s_goldenFolder, "GhostBlocksOverPortals.collision", Describe(OverPortals));

    // A room per kind of sector, a row per split and a column per ghost block: a fold, a diagonal step and a diagonal wall, with a step half two clicks from
    // the main half on the floor and one click on the ceiling.
    private static void OnDiagonals(LevelBuilder builder)
    {
        foreach ((string name, int index) in new[] { "Fold", "Step", "Wall" }.Select((name, index) => (name, index)))
        {
            RoomBuilder room = builder.AddRoom(name, s_offsets.Length + 2, s_splits.Length + 2, new VectorInt3(20 * index, 0, 0));

            ForEachBlock((x, z, split, floor, ceiling) =>
            {
                DiagonalSplit drawn = name == "Fold" ? DiagonalSplit.None : split;
                Corners(room, x, z, split, drawn, isFloor: true, main: 2, ends: name == "Fold" ? 0 : 2, apex: 0);
                Corners(room, x, z, split, drawn, isFloor: false, main: 11, ends: name == "Fold" ? 12 : 11, apex: 12);

                if (name == "Wall")
                    room.DiagonalWall(x, z, split);

                room.GhostBlock(x, z, floor, ceiling);
            });
        }
    }

    // Pairs of rooms joined through their whole floor and ceiling. The sectors of the upper room are flat, have a fold or a step whose lower half lies in the
    // plane of the portal, or a diagonal wall; the ghost blocks stand in the upper room, and in a last pair in the lower one under the same steps.
    private static void OverPortals(LevelBuilder builder)
    {
        string[] kinds = ["Flat", "Fold", "Step", "Wall", "Below"];

        for (int index = 0; index < kinds.Length; index++)
        {
            string kind = kinds[index];
            int sizeX = s_offsets.Length + 2;
            int sizeZ = s_splits.Length + 2;
            RoomBuilder upper = builder.AddRoom(kind + " upper", sizeX, sizeZ, new VectorInt3(20 * index, 0, 0));
            RoomBuilder lower = builder.AddRoom(kind + " lower", sizeX, sizeZ, new VectorInt3(20 * index, -12 * Click, 0));

            ForEachBlock((x, z, split, floor, ceiling) =>
            {
                if (kind == "Fold")
                    Corners(upper, x, z, split, DiagonalSplit.None, isFloor: true, main: 2, ends: 0, apex: 0);
                else if (kind is "Step" or "Below")
                    Corners(upper, x, z, split, split, isFloor: true, main: 2, ends: 2, apex: 0);

                if (kind == "Wall")
                {
                    Corners(upper, x, z, split, split, isFloor: true, main: 2, ends: 2, apex: 0);
                    upper.DiagonalWall(x, z, split);
                }

                if (kind == "Below")
                    lower.GhostBlock(x, z, default, ceiling);
                else
                    upper.GhostBlock(x, z, floor, default);
            });

            upper.Portal(new RectangleInt2(1, 1, sizeX - 2, sizeZ - 2), PortalDirection.Floor, lower.Room);
        }
    }

    private static void ForEachBlock(Action<int, int, DiagonalSplit, SectorSurface, SectorSurface> place)
    {
        for (int column = 0; column < s_offsets.Length; column++)
        {
            for (int row = 0; row < s_splits.Length; row++)
            {
                var (_, main, low, high, apex) = s_offsets[column];
                place(column + 1, row + 1, s_splits[row], Surface(s_splits[row], main, low, high, apex), Surface(s_splits[row], -main, -low, -high, -apex));
            }
        }
    }

    private static SectorSurface Surface(DiagonalSplit split, int main, int low, int high, int apex)
    {
        var surface = new SectorSurface();
        (SectorEdge lowXEnd, SectorEdge highXEnd) = split.GetDiagonalCorners();

        surface.SetHeight(split.GetMainCorner(), main * Click);
        surface.SetHeight(lowXEnd, low * Click);
        surface.SetHeight(highXEnd, high * Click);
        surface.SetHeight(split.GetApex(), apex * Click);
        return surface;
    }

    private static void Corners(RoomBuilder room, int x, int z, DiagonalSplit split, DiagonalSplit drawn, bool isFloor, int main, int ends, int apex)
    {
        SectorSurface surface = Surface(split, main, ends, ends, apex);

        // A fold is made along the diagonal of the split.
        surface.SplitDirectionIsXEqualsZ = split is DiagonalSplit.XnZp or DiagonalSplit.XpZn;

        if (isFloor)
            room.FloorCorners(x, z, surface.XnZp, surface.XpZp, surface.XpZn, surface.XnZn, drawn, surface.SplitDirectionToggled);
        else
            room.CeilingCorners(x, z, surface.XnZp, surface.XpZp, surface.XpZn, surface.XnZn, drawn, surface.SplitDirectionToggled);
    }

    private static string Describe(Action<LevelBuilder> shape)
    {
        var text = new StringBuilder();
        var builder = new LevelBuilder(TRVersion.Game.TR4);
        shape(builder);

        foreach (Room room in builder.Build().ExistingRooms)
        {
            text.AppendLine("room " + room.Name + ":");

            for (int row = 0; row < s_splits.Length; row++)
            {
                for (int column = 0; column < s_offsets.Length; column++)
                    Describe(text, room, new VectorInt2(column + 1, row + 1), s_splits[row] + " " + s_offsets[column].Name);
            }
        }

        return text.ToString();
    }

    private static void Describe(StringBuilder text, Room room, VectorInt2 position, string name)
    {
        text.AppendLine($"  {name}: floor {Portal(PortalConnections.OfFloor)}, ceiling {Portal(PortalConnections.OfCeiling)}");

        foreach (TRVersion.Game game in s_games)
        {
            if (room.GetSector(position).IsFullWall)
                continue;

            (string floor, string ceiling, List<string> warnings) = game == TRVersion.Game.TombEngine ? Planes(room, position) : Words(room, position, game);
            text.AppendLine($"    {game}: {floor} | {ceiling}{string.Concat(warnings.Select(warning => " ! " + warning))}");
        }

        string Portal(Func<Room, VectorInt2, bool, RoomConnectionInfo> connection)
            => connection(room, position, false).AnyType + " as " + connection(room, position, true).TraversableType;
    }

    private static (string Floor, string Ceiling, List<string> Warnings) Planes(Room room, VectorInt2 position)
    {
        var (floor, ceiling) = RoomSectorShape.Read(room, position, SectorShapeRules.TombEngine);
        return (Planes(floor), Planes(ceiling), []);

        string Planes(RoomSectorShape shape)
        {
            string halves = $"{Half(shape.SplitWallFirst, shape.SplitPortalFirst)}/{Half(shape.SplitWallSecond, shape.SplitPortalSecond)}";
            string planes = FormattableString.Invariant($"{shape.GetSplitPlane(true, 0)} {shape.GetSplitPlane(false, 0)}");
            return $"{(shape.SplitDirectionIsXEqualsZ ? "X=Z" : "X=-Z")} {halves} {planes}";
        }

        static string Half(bool wall, bool portal)
            => wall ? "wall" : portal ? "portal" : "solid";
    }

    private static (string Floor, string Ceiling, List<string> Warnings) Words(Room room, VectorInt2 position, TRVersion.Game game)
    {
        var reporter = new CollectingProgressReporter();
        var compiler = new LevelCompilerClassicTR(room.Level, "level.out", reporter);
        var (floor, ceiling) = RoomSectorShape.Read(room, position, SectorShapeRules.OfClassic(EngineSpec.Of(game).Sectors));

        return (Words(floor, ceiling.Max, isCeiling: false), Words(ceiling, floor.Min, isCeiling: true), reporter.Warnings);

        string Words(RoomSectorShape shape, int oppositeExtreme, bool isCeiling)
        {
            var words = new List<ushort>();
            int lastFunction = -1;

            compiler.BuildFloorDataCollision(shape, oppositeExtreme, isCeiling, words, ref lastFunction, room, position, game);
            int height = LevelCompilerClassicTR.SectorHeightOf(shape, isCeiling);
            return string.Join(" ", words.Select(word => word.ToString("x4")).Prepend(Invariant.I(height)));
        }
    }
}
