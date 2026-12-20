using System.Numerics;
using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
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
}
