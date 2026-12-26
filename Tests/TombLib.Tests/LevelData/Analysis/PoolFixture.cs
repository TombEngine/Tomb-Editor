using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorStructs;

namespace TombLib.Tests.LevelData.Analysis;

/// <summary>
/// A pool under a deck, joined by a water surface with textured faces over the sectors (1, 1) to (3, 3). The pool has a diagonal wall in the corner XpZn of its sector (2, 2), so the surface
/// there is open at XnZp only and the other half of the deck is solid ground.
/// </summary>
internal static class PoolFixture
{
    /// <summary>The sector with the edge of the pool, on x and on z.</summary>
    public const int Edge = 2;

    /// <summary>Builds the level.</summary>
    /// <param name="deckSplit">The diagonal step of the floor of the deck at the edge, all at one height; none leaves it one square.</param>
    /// <returns>The level, its deck and its pool.</returns>
    public static (Level Level, Room Deck, Room Pool) Build(DiagonalSplit deckSplit = DiagonalSplit.None)
    {
        var builder = new LevelBuilder(TRVersion.Game.TR4);
        RoomBuilder deck = builder.AddRoom("Deck", 5, 5, slot: 0);
        RoomBuilder pool = builder.AddRoom("Pool", 5, 5, new VectorInt3(0, -1024, 0), slot: 1, ceiling: 1024);

        pool.Room.Properties.Type = RoomType.Water;
        pool.DiagonalWall(Edge, Edge, DiagonalSplit.XpZn);
        deck.FloorCorners(Edge, Edge, 0, 0, 0, 0, deckSplit);
        deck.Portal(new RectangleInt2(1, 1, 3, 3), PortalDirection.Floor, pool.Room, PortalOpacity.TraversableFaces);

        return (builder.Build(), deck.Room, pool.Room);
    }
}
