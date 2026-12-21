using System.Numerics;
using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorEnums.Extensions;
using TombLib.LevelData.SectorStructs;

namespace TombLib.Data.Tests.LevelData;

/// <summary>
/// The room geometry of a detached step half: its triangle is drawn at its own three heights on floors and ceilings in every split, the main half stays
/// where it was, and picking hits the step half where it is drawn.
/// </summary>
[TestClass]
public class RoomGeometryTests
{
    private const int Click = 256;
    private const int Ceiling = 16 * Click;

    private static readonly DiagonalSplit[] s_splits = [DiagonalSplit.XnZp, DiagonalSplit.XpZp, DiagonalSplit.XpZn, DiagonalSplit.XnZn];

    [TestMethod]
    public void TheTriangleOfADetachedStepHalfIsDrawnAtItsOwnHeights()
    {
        foreach (DiagonalSplit split in s_splits)
        {
            foreach (bool floor in new[] { true, false })
            {
                Room room = BuildStep(split, floor);
                SectorSurface surface = floor ? room.Sectors[1, 1].Floor : room.Sectors[1, 1].Ceiling;
                (SectorFace first, SectorFace second) = floor ? (SectorFace.Floor, SectorFace.Floor_Triangle2) : (SectorFace.Ceiling, SectorFace.Ceiling_Triangle2);

                foreach (SectorFace face in new[] { first, second })
                {
                    SurfaceHalf half = surface.HalfOf(face);
                    Dictionary<SectorEdge, float> drawn = DrawnCorners(room, face);

                    Assert.AreEqual(3, drawn.Count, $"{split}, {face}: a triangle.");

                    foreach (SectorEdge corner in drawn.Keys)
                    {
                        int expected = Expected(split, floor, corner, half);
                        Assert.AreEqual(expected, drawn[corner], $"{split}, {face} ({half} half): the corner {corner}.");
                    }
                }
            }
        }
    }

    [TestMethod]
    public void PickingHitsADetachedStepHalfWhereItIsDrawn()
    {
        Room room = BuildStep(DiagonalSplit.XpZn, floor: true);

        // A point of the step half (the triangle at the apex XnZp) a quarter of a sector from the corner at negative X and positive Z. The step half falls from
        // the apex at -1 click to -2 clicks at XpZp and -3 clicks at XnZn, so the plane there is at -1.75 clicks; the flat step was at -1 click.
        var point = new Vector3(1.25f * Level.SectorSizeUnit, 0, 1.75f * Level.SectorSizeUnit);
        float above = 2 * Level.SectorSizeUnit;

        RoomGeometry.IntersectionInfo? hit = room.RoomGeometry.RayIntersectsGeometry(new Ray(point with { Y = above }, -Vector3.UnitY));

        Assert.IsNotNull(hit, "The ray straight down hits the floor.");
        Assert.AreEqual(new VectorInt2(1, 1), hit.Value.Pos);
        Assert.AreEqual(SectorFace.Floor, hit.Value.Face, "The step half of the split XpZn is the face Floor.");
        Assert.AreEqual(-1.75f * Click, hit.Value.VerticalCoord, 0.01f, "The hit is on the tilted step half.");
    }

    // A 3x3 room whose middle sector has a split floor or ceiling with a detached step half at three distinct heights.
    private static Room BuildStep(DiagonalSplit split, bool floor)
    {
        var builder = new LevelBuilder(TRVersion.Game.TombEngine);
        RoomBuilder room = builder.AddRoom("Room", 3, 3, ceiling: Ceiling);
        Sector sector = room.Room.Sectors[1, 1];
        ref SectorSurface surface = ref floor ? ref sector.Floor : ref sector.Ceiling;

        surface.DiagonalSplit = split;

        foreach (SectorEdge corner in new[] { SectorEdge.XnZp, SectorEdge.XpZp, SectorEdge.XpZn, SectorEdge.XnZn })
            surface.SetHeight(corner, Expected(split, floor, corner, corner == split.GetApex() ? SurfaceHalf.Step : SurfaceHalf.Main));

        (SectorEdge atLowXEnd, SectorEdge atHighXEnd) = split.GetDiagonalCorners();
        surface.SetStepDiagonal(Expected(split, floor, atLowXEnd, SurfaceHalf.Step), Expected(split, floor, atHighXEnd, SurfaceHalf.Step));

        builder.Build();
        return room.Room;
    }

    // The heights, written out by hand: the main half at the floor (0) or 2 clicks under the ceiling; the step half one click further from it at the apex and
    // at the diagonal corner with the lower Z, two clicks at the other.
    private static int Expected(DiagonalSplit split, bool floor, SectorEdge corner, SurfaceHalf half)
    {
        int main = floor ? 0 : Ceiling - 2 * Click;
        int away = floor ? -Click : Click;

        if (half == SurfaceHalf.Main || corner == split.GetMainCorner())
            return main;

        if (corner == split.GetApex())
            return main + away;

        bool lowerZ = corner is SectorEdge.XpZn or SectorEdge.XnZn;
        return main + (lowerZ ? 3 : 2) * away;
    }

    // The heights the room geometry drew for a face of the sector at (1, 1), by the corner of the sector each vertex is at.
    private static Dictionary<SectorEdge, float> DrawnCorners(Room room, SectorFace face)
    {
        VertexRange range = room.RoomGeometry.VertexRangeLookup[new SectorFaceIdentity(1, 1, face)];
        var corners = new Dictionary<SectorEdge, float>();

        foreach (Vector3 vertex in room.RoomGeometry.VertexPositions.Skip(range.Start).Take(range.Count))
        {
            bool highX = vertex.X > 1.5f * Level.SectorSizeUnit;
            bool highZ = vertex.Z > 1.5f * Level.SectorSizeUnit;
            SectorEdge corner = (highX, highZ) switch
            {
                (false, true) => SectorEdge.XnZp,
                (true, true) => SectorEdge.XpZp,
                (true, false) => SectorEdge.XpZn,
                _ => SectorEdge.XnZn
            };

            corners[corner] = vertex.Y;
        }

        return corners;
    }
}
