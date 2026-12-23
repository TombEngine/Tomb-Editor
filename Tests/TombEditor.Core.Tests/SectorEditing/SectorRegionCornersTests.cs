using System.Numerics;
using TombEditor.SectorEditing;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;

namespace TombEditor.Tests.SectorEditing;

/// <summary>
/// A shape laid over the bounds of a region of another shape than a rectangle: the sectors of the region take the shape exactly as they would in the whole rectangle, and the
/// sectors outside the region keep their corners.
/// </summary>
[TestClass]
public sealed class SectorRegionCornersTests
{
    private static readonly RectangleInt2 s_bounds = new(2, 2, 6, 6);

    [TestMethod]
    public void ACheckerboardTakesTheDomeOfItsBoundsAndTheOtherSectorsKeepTheirCorners()
    {
        SectorRegion board = SectorRegion.FromRectangles(Enumerable.Range(0, 25)
            .Select(index => new VectorInt2(s_bounds.X0 + index % 5, s_bounds.Y0 + index / 5))
            .Where(sector => (sector.X + sector.Y) % 2 == 0)
            .Select(sector => new RectangleInt2(sector, sector)));

        Room whole = DomeOver(s_bounds);
        Room shaped = DomeOver(board);
        Room flat = CreateRoom();

        for (int x = 0; x < flat.NumXSectors; x++)
        {
            for (int z = 0; z < flat.NumZSectors; z++)
            {
                Room expected = board.Contains(x, z) ? whole : flat;

                for (SectorEdge corner = 0; corner < SectorEdge.Count; corner++)
                {
                    Assert.AreEqual(expected.Sectors[x, z].Floor.GetHeight(corner), shaped.Sectors[x, z].Floor.GetHeight(corner), $"The corner {corner} of the sector ({x}, {z}).");
                }
            }
        }
    }

    [TestMethod]
    public void ARectangleMovesTheCornersOfItsSectorsOnly()
    {
        Room room = CreateRoom();
        SectorRegionCorners.ModifyHeight(room, 3, 3, SectorVerticalPart.QA, 256, new RectangleInt2(3, 3, 4, 4));

        Assert.AreEqual(256, room.Sectors[3, 3].Floor.XnZn);
        Assert.AreEqual(0, room.Sectors[2, 2].Floor.XpZp);
        Assert.AreEqual(0, room.Sectors[2, 3].Floor.XpZn);
    }

    // A dome of the height of each corner of the grid over the bounds, as the shape tools lay it.
    private static Room DomeOver(SectorRegion region)
    {
        Room room = CreateRoom();
        Vector2 centre = new(s_bounds.X0 + 2.5f, s_bounds.Y0 + 2.5f);

        for (int x = s_bounds.X0; x <= s_bounds.X1 + 1; x++)
        {
            for (int z = s_bounds.Y0; z <= s_bounds.Y1 + 1; z++)
            {
                int height = (int)(256 * (4 - Vector2.Distance(centre, new Vector2(x, z))));
                SectorRegionCorners.ModifyHeight(room, x, z, SectorVerticalPart.QA, height, region);
            }
        }

        return room;
    }

    private static Room CreateRoom()
        => new(Level.CreateSimpleLevel(), 10, 10, Vector3.One);
}
