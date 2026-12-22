using System.Numerics;
using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorEnums.Extensions;
using TombLib.Wad;

namespace TombLib.Tests.LevelData.Analysis.TextViews;

/// <summary>
/// The level that the text view tests draw: a hall (slot 0) with an inner wall, a diagonal wall, a slope, a raised sector, a diagonal floor step,
/// flagged sectors, Lara and two objects in one sector; an annex (slot 1) behind a portal in the west wall of the hall; and a cellar (slot 2) whose
/// ceiling meets the floor of the hall, under a floor portal.
/// </summary>
internal static class TextViewFixture
{
    /// <summary>Builds the level.</summary>
    /// <returns>The level and its hall.</returns>
    public static (Level Level, Room Hall) Build()
    {
        var builder = new LevelBuilder(TRVersion.Game.TR4);
        RoomBuilder hall = builder.AddRoom("Hall", 7, 6, slot: 0);

        // The annex and the hall overlap by two columns, so the west border of the hall is the portal.
        RoomBuilder annex = builder.AddRoom("Annex", 4, 6, new VectorInt3(-2, 0, 0), slot: 1);
        RoomBuilder cellar = builder.AddRoom("Cellar", 7, 6, new VectorInt3(0, -3072, 0), slot: 2, ceiling: 3072);

        hall.Walls(new RectangleInt2(5, 1, 5, 1))
            .DiagonalWall(1, 4, DiagonalSplit.XnZp)
            .FloorSlope(new RectangleInt2(2, 1, 3, 1), Direction.PositiveX, 256)
            .Floor(new RectangleInt2(4, 3, 4, 3), 512)
            .FloorCorners(4, 4, xnZp: 512, xpZp: 512, xpZn: 0, xnZn: 512, split: DiagonalSplit.XnZp)
            .Flags(new RectangleInt2(5, 4, 5, 4), SectorFlags.Monkey | SectorFlags.Box)
            .Flags(new RectangleInt2(4, 2, 4, 2), SectorFlags.DeathFire);

        hall.Portal(new RectangleInt2(0, 2, 0, 3), PortalDirection.WallNegativeX, annex.Room);
        hall.Portal(new RectangleInt2(2, 2, 3, 3), PortalDirection.Floor, cellar.Room);

        hall.Add(new MoveableInstance { WadObjectId = WadMoveableId.Lara, Position = new Vector3(1536.0f, 0.0f, 1536.0f) });
        hall.Add(new LightInstance(LightType.Point) { Position = new Vector3(4608.0f, 512.0f, 4608.0f) });
        hall.Add(new StaticInstance { Position = new Vector3(4700.0f, 512.0f, 4700.0f) });

        return (builder.Build(), hall.Room);
    }

    /// <summary>
    /// Builds a room whose floors and ceilings have detached diagonal step halves: in the row z 1, one sector for each split (x 1 to 4: XnZp, XpZp,
    /// XpZn, XnZn) whose floor is at 2 clicks with the apex at 0 and the step half at -1 and 0 clicks at its diagonal corners of the lower and the higher
    /// x, and whose ceiling is at 10 clicks with the apex at 12 and the step half at 13 and 12. In the row z 2, a diagonal step that is not detached
    /// (x 1, split XnZp, at 2 clicks with the apex at 0) and a diagonal wall (x 2, split XpZn) whose floor step half is at 0 and 1 click.
    /// </summary>
    /// <returns>The room.</returns>
    public static Room BuildDetachedHalves()
    {
        const int Click = Level.FullClickHeight;
        var builder = new LevelBuilder(TRVersion.Game.TombEngine);
        RoomBuilder room = builder.AddRoom("Halves", 6, 4);
        DiagonalSplit[] splits = [DiagonalSplit.XnZp, DiagonalSplit.XpZp, DiagonalSplit.XpZn, DiagonalSplit.XnZn];

        for (int index = 0; index < splits.Length; index++)
        {
            DiagonalSplit split = splits[index];
            int x = 1 + index;

            room.FloorCorners(x, 1,
                    Corner(split, SectorEdge.XnZp, 2, 0), Corner(split, SectorEdge.XpZp, 2, 0), Corner(split, SectorEdge.XpZn, 2, 0), Corner(split, SectorEdge.XnZn, 2, 0), split)
                .StepHalf(x, 1, floor: true, -Click, 0)
                .CeilingCorners(x, 1,
                    Corner(split, SectorEdge.XnZp, 10, 12), Corner(split, SectorEdge.XpZp, 10, 12), Corner(split, SectorEdge.XpZn, 10, 12), Corner(split, SectorEdge.XnZn, 10, 12), split)
                .StepHalf(x, 1, floor: false, 13 * Click, 12 * Click);
        }

        room.FloorCorners(1, 2, xnZp: 2 * Click, xpZp: 2 * Click, xpZn: 0, xnZn: 2 * Click, split: DiagonalSplit.XnZp)
            .DiagonalWall(2, 2, DiagonalSplit.XpZn)
            .FloorCorners(2, 2, 0, 0, 0, 0, DiagonalSplit.XpZn)
            .StepHalf(2, 2, floor: true, 0, Click);

        builder.Build();
        return room.Room;

        // The height of a corner in clicks: the apex of the split at its own height, every other corner at the height of the main half.
        static int Corner(DiagonalSplit split, SectorEdge corner, int main, int apex)
            => (corner == split.GetApex() ? apex : main) * Click;
    }
}
