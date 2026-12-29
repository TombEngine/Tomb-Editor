using System;
using System.Linq;
using System.Numerics;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.Compilers.Pathfinding.Preview;
using TombLib.LevelData.Triggers;

namespace TombEditor.Pathfinding;

/// <summary>
/// Finds the sector whose box the game takes for an enemy: the one in the room of the enemy. That is the room behind a doorway, and the room below when the enemy is over an opening, because it falls or swims
/// down. It stays in the room above when it stands on the solid half of the sector or on a bridge.
/// </summary>
internal static class EnemyStart
{
    // A tilted bridge goes down from the height of its object: the steepest one by two clicks in the middle of the sector.
    private const float BridgeSlope = 2 * Level.FullClickHeight;

    /// <summary>Gets the sector where the search for an enemy starts.</summary>
    /// <param name="room">The room of the enemy, as it is with the flip maps that are on.</param>
    /// <param name="position">The position of the enemy in its room.</param>
    /// <param name="flipped">Whether the flip maps are on.</param>
    /// <returns>The sector.</returns>
    public static SectorPlace Of(Room room, Vector3 position, bool flipped)
    {
        var sector = new VectorInt2((int)MathF.Floor(position.X / Level.SectorSizeUnit), (int)MathF.Floor(position.Z / Level.SectorSizeUnit));
        SectorPlace place = new SectorPlace(room, sector).BehindDoorway(flipped);

        // The level file has whole units.
        float x = MathF.Round(position.X) - sector.X * Level.SectorSizeUnit;
        float z = MathF.Round(position.Z) - sector.Y * Level.SectorSizeUnit;
        float height = room.WorldPos.Y + position.Y;

        for (int left = Level.MaxNumberOfRooms; left > 0 && IsOpenUnder(place, x, z) && !HasBridgeUnder(place, height, flipped); left--)
            place = place.Below(flipped);

        return place;
    }

    // Asks for the half that the enemy is over. An object that was just placed is in the middle of its sector, so it matters whose the diagonal is.
    private static bool IsOpenUnder(SectorPlace place, float x, float z)
    {
        RoomConnectionType opening = place.Opening;

        // Without triangles in the floor data the whole sector is open.
        if (opening is RoomConnectionType.NoPortal or RoomConnectionType.FullPortal || !place.Room.Level.Settings.Engine.Sectors.HasTriangles)
            return opening != RoomConnectionType.NoPortal;

        bool isAtLowX = opening is RoomConnectionType.TriangularPortalXnZp or RoomConnectionType.TriangularPortalXpZn
            ? x < z || (x == z && !place.Room.Level.Settings.Engine.Sectors.HasDiagonalXEqualsZAtHighX)
            : x + z <= Level.SectorSizeUnit;

        return isAtLowX == (opening is RoomConnectionType.TriangularPortalXnZn or RoomConnectionType.TriangularPortalXnZp);
    }

    // A bridge that reaches up to the opening can be an object of either room. One that is lower down does not keep the enemy in the room above.
    private static bool HasBridgeUnder(SectorPlace place, float height, bool flipped)
    {
        float opening = place.Room.WorldPos.Y + place.Room.GetSector(place.Sector).Floor.Min;

        return HasBridge(place, opening, height + BridgeSlope) || HasBridge(place.Below(flipped), opening, height + BridgeSlope);
    }

    // The objects of a room stay where they are when its flip room is shown.
    private static bool HasBridge(SectorPlace place, float lowest, float highest)
        => place.Room.Objects.Concat(place.Room.AlternateBaseRoom?.Objects ?? []).OfType<MoveableInstance>().Any(moveable => moveable.SectorPosition == place.Sector
            && place.Room.WorldPos.Y + moveable.Position.Y >= lowest && place.Room.WorldPos.Y + moveable.Position.Y <= highest
            && TriggerTypeDefaults.OfMoveable(place.Room.Level.Settings.GameVersion, moveable.WadObjectId.TypeId) == TriggerType.Dummy);
}
