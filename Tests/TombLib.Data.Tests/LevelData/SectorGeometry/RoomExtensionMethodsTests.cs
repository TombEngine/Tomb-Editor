using System.Numerics;
using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorEnums.Extensions;
using TombLib.LevelData.SectorStructs;

namespace TombLib.Data.Tests.LevelData.SectorGeometry;

/// <summary>
/// The walls around a detached step half meet it: the walls on its cardinal edges, of its own sector and of the sectors next to it, end at the heights the
/// step half is drawn at, and the wall along the diagonal stands between the two halves at each end, so it is a triangle where they meet. Every check reads
/// the drawn room geometry, so it compares the walls with the floors and ceilings rather than with the code that places them.
/// </summary>
[TestClass]
public class RoomExtensionMethodsTests
{
    private const int Click = 256;
    private const int RoomCeiling = 16 * Click;

    private static readonly DiagonalSplit[] s_splits = [DiagonalSplit.XnZp, DiagonalSplit.XpZp, DiagonalSplit.XpZn, DiagonalSplit.XnZn];
    private static readonly Direction[] s_sides = [Direction.PositiveZ, Direction.PositiveX, Direction.NegativeZ, Direction.NegativeX];

    // The middle sector of a 5x5 room.
    private static readonly VectorInt2 s_middle = new(2, 2);

    [TestMethod]
    public void TheWallsOfASectorEndAtItsDetachedStepHalf()
    {
        // The floor of the middle sector stands above its neighbours and its ceiling hangs below theirs, so the walls on its edges belong to it.
        foreach (DiagonalSplit split in s_splits)
        {
            foreach (bool floor in new[] { true, false })
            {
                Room room = BuildMiddleStep(split, floor, neighbourHeight: floor ? 0 : RoomCeiling);
                var met = new HashSet<float>();

                foreach (Direction side in s_sides)
                    met.UnionWith(AssertWallMeetsTheMiddle(room, s_middle, side, floor, $"{split}, {(floor ? "floor" : "ceiling")}, the middle sector's wall on {side}"));

                AssertAllHeightsOfTheStepWereMet(met, floor, split);
            }
        }
    }

    [TestMethod]
    public void TheWallsOfTheNeighboursEndAtADetachedStepHalf()
    {
        // The floor of the middle sector lies below its neighbours and its ceiling above theirs, so the walls on its edges belong to the neighbours.
        foreach (DiagonalSplit split in s_splits)
        {
            foreach (bool floor in new[] { true, false })
            {
                Room room = BuildMiddleStep(split, floor, neighbourHeight: floor ? 8 * Click : 10 * Click);
                var met = new HashSet<float>();

                foreach (Direction side in s_sides)
                {
                    VectorInt2 neighbour = s_middle + Offset(side);
                    met.UnionWith(AssertWallMeetsTheMiddle(room, neighbour, Opposite(side), floor, $"{split}, {(floor ? "floor" : "ceiling")}, the neighbour's wall toward {side}"));
                }

                AssertAllHeightsOfTheStepWereMet(met, floor, split);
            }
        }
    }

    [TestMethod]
    public void TheDiagonalWallOfADetachedStepIsATriangleWhereItsHalvesMeet()
    {
        foreach (DiagonalSplit split in s_splits)
        {
            foreach (bool floor in new[] { true, false })
            {
                int main = floor ? 4 * Click : 12 * Click;
                int away = floor ? -Click : Click;
                (SectorEdge atLowXEnd, SectorEdge atHighXEnd) = split.GetDiagonalCorners();
                SectorFace face = floor ? SectorFace.Wall_Diagonal_QA : SectorFace.Wall_Diagonal_WS;
                string label = $"{split}, {(floor ? "floor" : "ceiling")}";

                // The halves meet at the end with the lower X and are two clicks apart at the other.
                Room room = BuildDiagonalStep(split, floor, main, main, main + 2 * away);

                Assert.AreEqual(3, VerticesOf(room, s_middle, face).Length, $"{label}: a triangle.");
                CollectionAssert.AreEquivalent(new float[] { main }, HeightsAt(room, s_middle, face, atLowXEnd), $"{label}: the end where the halves meet.");
                CollectionAssert.AreEquivalent(new float[] { main, main + 2 * away }, HeightsAt(room, s_middle, face, atHighXEnd), $"{label}: the other end.");

                // Apart at both ends, the wall is a quad.
                room = BuildDiagonalStep(split, floor, main, main + away, main + 2 * away);

                Assert.AreEqual(6, VerticesOf(room, s_middle, face).Length, $"{label}: a quad.");
                CollectionAssert.AreEquivalent(new float[] { main, main + away }, HeightsAt(room, s_middle, face, atLowXEnd), $"{label}: the end with the lower X.");
            }
        }
    }

    [TestMethod]
    public void ADiagonalWallStandsOnItsDetachedFloorHalf()
    {
        foreach (DiagonalSplit split in s_splits)
        {
            var builder = new LevelBuilder(TRVersion.Game.TombEngine);
            RoomBuilder room = builder.AddRoom("Room", 5, 5, ceiling: RoomCeiling);
            room.DiagonalWall(s_middle.X, s_middle.Y, split);

            // The floor half of the wall tilts from the apex at 1 click to 2 and 3 clicks at the ends of the diagonal; the hidden half of the wall meets it there.
            (SectorEdge atLowXEnd, SectorEdge atHighXEnd) = split.GetDiagonalCorners();
            ref SectorSurface surface = ref room.Room.Sectors[s_middle.X, s_middle.Y].Floor;
            surface.SetHeight(split.GetApex(), Click);
            surface.SetHeight(atLowXEnd, 2 * Click);
            surface.SetHeight(atHighXEnd, 3 * Click);
            surface.SetStepDiagonal(2 * Click, 3 * Click);
            builder.Build();

            SectorFace floorFace = surface.HalfOf(SectorFace.Floor) == SurfaceHalf.Step ? SectorFace.Floor : SectorFace.Floor_Triangle2;

            Assert.IsFalse(room.Room.RoomGeometry.VertexRangeLookup.ContainsKey(new SectorFaceIdentity(s_middle.X, s_middle.Y, SectorFace.Wall_Diagonal_QA)),
                $"{split}: no step stands between the floor half and the wall.");

            foreach ((SectorEdge corner, int height) in new[] { (atLowXEnd, 2 * Click), (atHighXEnd, 3 * Click) })
            {
                CollectionAssert.AreEquivalent(new float[] { height }, HeightsAt(room.Room, s_middle, floorFace, corner), $"{split}: the floor half at {corner}.");
                Assert.AreEqual(height, HeightsAt(room.Room, s_middle, SectorFace.Wall_Diagonal_Middle, corner).Min(), $"{split}: the foot of the wall at {corner}.");
            }
        }
    }

    // A 5x5 room whose middle sector has a split floor or ceiling with a detached step half; every other sector of the inside has the given height on that
    // surface. The floor's main half is at 4 clicks and its step half at 1 click at the apex, 2 clicks at the end of the diagonal with the lower X and 3 at
    // the other; the ceiling's main half is at 12 clicks and its step half 3, 2 and 1 clicks above it at the same corners.
    private static Room BuildMiddleStep(DiagonalSplit split, bool floor, int neighbourHeight)
    {
        var builder = new LevelBuilder(TRVersion.Game.TombEngine);
        RoomBuilder room = builder.AddRoom("Room", 5, 5, ceiling: RoomCeiling);
        var inside = new RectangleInt2(1, 1, 3, 3);

        if (floor)
            room.Floor(inside, neighbourHeight);
        else
            room.Ceiling(inside, neighbourHeight);

        int main = floor ? 4 * Click : 12 * Click;
        int away = floor ? -Click : Click;
        ref SectorSurface surface = ref Surface(room.Room, s_middle, floor);

        surface.XnZp = surface.XpZp = surface.XpZn = surface.XnZn = main;
        surface.DiagonalSplit = split;
        surface.SetHeight(split.GetApex(), main + 3 * away);
        surface.SetStepDiagonal(main + 2 * away, main + away);

        builder.Build();
        return room.Room;
    }

    // A 5x5 room whose middle sector has a split floor or ceiling: the main half flat at one height and the step half at its own heights.
    private static Room BuildDiagonalStep(DiagonalSplit split, bool floor, int main, int stepAtLowXEnd, int stepAtHighXEnd)
    {
        var builder = new LevelBuilder(TRVersion.Game.TombEngine);
        RoomBuilder room = builder.AddRoom("Room", 5, 5, ceiling: RoomCeiling);
        ref SectorSurface surface = ref Surface(room.Room, s_middle, floor);

        surface.XnZp = surface.XpZp = surface.XpZn = surface.XnZn = main;
        surface.DiagonalSplit = split;
        surface.SetHeight(split.GetApex(), stepAtHighXEnd);
        surface.SetStepDiagonal(stepAtLowXEnd, stepAtHighXEnd);

        builder.Build();
        return room.Room;
    }

    // The wall of a sector on one side has a vertex at each corner of that edge at the height the middle sector's floor or ceiling is drawn at there; returns
    // those heights.
    private static float[] AssertWallMeetsTheMiddle(Room room, VectorInt2 sector, Direction side, bool floor, string label)
    {
        SectorFace wall = floor ? SectorFaceExtensions.GetQaFace(side) : SectorFaceExtensions.GetWsFace(side);
        Vector2[] edge = EdgeCorners(sector, side);
        float[] middle = MiddleSurfaceAt(room, edge, floor);

        for (int i = 0; i < 2; i++)
            CollectionAssert.Contains(HeightsAt(room, sector, wall, edge[i]), middle[i], $"{label}: the corner {edge[i]}.");

        return middle;
    }

    // Around its edges the middle sector is drawn at the main half and at the three heights of its step half, so the walls met the detached half.
    private static void AssertAllHeightsOfTheStepWereMet(HashSet<float> met, bool floor, DiagonalSplit split)
    {
        int main = floor ? 4 * Click : 12 * Click;
        int away = floor ? -Click : Click;
        float[] expected = [main, main + away, main + 2 * away, main + 3 * away];

        CollectionAssert.AreEquivalent(expected, met.ToArray(), $"{split}, {(floor ? "floor" : "ceiling")}: the heights the walls met.");
    }

    // The heights of the middle sector's floor or ceiling at the two corners of one of its edges, as drawn by the triangle that has that edge.
    private static float[] MiddleSurfaceAt(Room room, Vector2[] edge, bool floor)
    {
        SectorFace[] faces = floor ? [SectorFace.Floor, SectorFace.Floor_Triangle2] : [SectorFace.Ceiling, SectorFace.Ceiling_Triangle2];

        foreach (SectorFace face in faces)
        {
            float[] first = HeightsAt(room, s_middle, face, edge[0]);
            float[] second = HeightsAt(room, s_middle, face, edge[1]);

            if (first.Length > 0 && second.Length > 0)
                return [first[0], second[0]];
        }

        throw new AssertFailedException("No triangle of the middle sector has the edge.");
    }

    private static ref SectorSurface Surface(Room room, VectorInt2 sector, bool floor)
    {
        Sector found = room.Sectors[sector.X, sector.Y];
        return ref floor ? ref found.Floor : ref found.Ceiling;
    }

    private static Vector3[] VerticesOf(Room room, VectorInt2 sector, SectorFace face)
    {
        VertexRange range = room.RoomGeometry.VertexRangeLookup[new SectorFaceIdentity(sector.X, sector.Y, face)];
        return room.RoomGeometry.VertexPositions.Skip(range.Start).Take(range.Count).ToArray();
    }

    // The heights of the vertices of a face at a grid point, in sectors, of the room.
    private static float[] HeightsAt(Room room, VectorInt2 sector, SectorFace face, Vector2 gridPoint)
    {
        if (!room.RoomGeometry.VertexRangeLookup.ContainsKey(new SectorFaceIdentity(sector.X, sector.Y, face)))
            return [];

        return VerticesOf(room, sector, face)
            .Where(vertex => vertex.X == gridPoint.X * Level.SectorSizeUnit && vertex.Z == gridPoint.Y * Level.SectorSizeUnit)
            .Select(vertex => vertex.Y)
            .Distinct()
            .ToArray();
    }

    private static float[] HeightsAt(Room room, VectorInt2 sector, SectorFace face, SectorEdge corner)
        => HeightsAt(room, sector, face, GridPoint(sector, corner));

    private static Vector2 GridPoint(VectorInt2 sector, SectorEdge corner) => corner switch
    {
        SectorEdge.XnZp => new Vector2(sector.X, sector.Y + 1),
        SectorEdge.XpZp => new Vector2(sector.X + 1, sector.Y + 1),
        SectorEdge.XpZn => new Vector2(sector.X + 1, sector.Y),
        _ => new Vector2(sector.X, sector.Y)
    };

    private static Vector2[] EdgeCorners(VectorInt2 sector, Direction side) => side switch
    {
        Direction.PositiveZ => [GridPoint(sector, SectorEdge.XnZp), GridPoint(sector, SectorEdge.XpZp)],
        Direction.PositiveX => [GridPoint(sector, SectorEdge.XpZp), GridPoint(sector, SectorEdge.XpZn)],
        Direction.NegativeZ => [GridPoint(sector, SectorEdge.XpZn), GridPoint(sector, SectorEdge.XnZn)],
        _ => [GridPoint(sector, SectorEdge.XnZn), GridPoint(sector, SectorEdge.XnZp)]
    };

    private static VectorInt2 Offset(Direction side) => side switch
    {
        Direction.PositiveZ => new VectorInt2(0, 1),
        Direction.PositiveX => new VectorInt2(1, 0),
        Direction.NegativeZ => new VectorInt2(0, -1),
        _ => new VectorInt2(-1, 0)
    };

    private static Direction Opposite(Direction side) => side switch
    {
        Direction.PositiveZ => Direction.NegativeZ,
        Direction.PositiveX => Direction.NegativeX,
        Direction.NegativeZ => Direction.PositiveZ,
        _ => Direction.PositiveX
    };
}
