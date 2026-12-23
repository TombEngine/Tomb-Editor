#nullable enable

using System;
using TombLib.Wad.Catalog;

namespace TombLib.LevelData.Engines;

/// <summary>
/// The limits of the engine of a game version that a level is built against: room size and counts of rooms, moveables, lights, faces and pathfinding boxes. A
/// limit is <see langword="null"/> when the engine has none that the editor knows of.
/// </summary>
/// <remarks>
/// <para>
/// The values are the ones the level compilers check, read from the engine catalogs (<c>Catalogs/Engines/&lt;game&gt;/Limits.xml</c>, through
/// <see cref="TrCatalog.GetLimit"/>); a TRX game takes the values of its classic game where its own catalog has none. The compilers warn when a level passes
/// them: the room size in <c>BuildRoom</c> of <c>Compilers/Rooms.cs</c> (and of <c>Compilers/TombEngine/Rooms.cs</c>), the moveables in <c>PrepareItems</c> of
/// <c>LevelCompilerClassicTR.cs</c>, the lights, vertices and faces of a room in <c>Compilers/Rooms.cs</c>, the floor heights and the rooms that floor and
/// ceiling portals reach in <c>BuildFloorData</c> of <c>Compilers/FloorData.cs</c>, and the boxes and overlaps in <c>Compilers/Pathfinding.cs</c>.
/// </para>
/// <para>
/// The engines agree where they can be checked: <c>MAX_ROOMS</c> is 1024 in TRX (<c>game/rooms/const.h</c>) and in TombEngine (<c>Game/control/control.h</c>),
/// and the editor holds 1024 rooms at most (<see cref="Level.MaxNumberOfRooms"/>). TRX raises <c>MAX_ITEMS</c> to 10240 (<c>game/items/const.h</c>), but its
/// catalogs keep the moveable limits of the classic games, so the compiler warns at the classic count. TRNG has room for fewer rooms than the catalog of TR4 says
/// (<see cref="RoomRules.MaxCount"/>), so its number comes from its spec.
/// </para>
/// </remarks>
/// <param name="RoomSize">The size, in sectors with the border walls, that a side of a room must stay below: a room of the limit or larger may not draw right.</param>
/// <param name="RoomCount">The most rooms a level holds, flip rooms included.</param>
/// <param name="VerticalRoomCount">How many of the first rooms floor and ceiling portals can lead to: a room further down the list gets no passable vertical portal.</param>
/// <param name="MoveableCount">The most moveables a level holds before the game may crash.</param>
/// <param name="MoveableSafeCount">The most moveables a level holds before saved games may break.</param>
/// <param name="RoomLightCount">The most dynamic lights a room holds before the game may crash.</param>
/// <param name="RoomVertexCount">The most vertices of the geometry of a room.</param>
/// <param name="RoomFaceCount">About the most faces of the geometry of a room.</param>
/// <param name="FloorHeight">How far floors and ceilings may be from the world origin, up or down, in clicks of 256 world units.</param>
/// <param name="BoxCount">The most pathfinding boxes of a level.</param>
/// <param name="OverlapCount">The most pathfinding overlaps of a level.</param>
/// <param name="TexturePages">The most texture pages of a level.</param>
/// <param name="TextureInfos">The most texture infos (distinct texture placements) of a level.</param>
public sealed record EngineLimits(
    int? RoomSize,
    int? RoomCount,
    int? VerticalRoomCount,
    int? MoveableCount,
    int? MoveableSafeCount,
    int? RoomLightCount,
    int? RoomVertexCount,
    int? RoomFaceCount,
    int? FloorHeight,
    int? BoxCount,
    int? OverlapCount,
    int? TexturePages,
    int? TextureInfos)
{
    /// <summary>
    /// Reads the limits of an engine from the engine catalogs, which must be loaded, and from its spec.
    /// </summary>
    /// <param name="engine">The engine.</param>
    /// <returns>The limits.</returns>
    internal static EngineLimits Read(EngineSpec engine)
    {
        int? Known(Limit limit)
        {
            int value = engine.LimitOf(limit);

            // The catalogs write int.MaxValue for no limit, and int.MinValue is what a catalog that lacks the limit gives.
            return value is int.MaxValue or int.MinValue ? null : value;
        }

        int roomCount = Math.Min(Known(Limit.RoomMaxCount) ?? Level.MaxNumberOfRooms, Level.MaxNumberOfRooms);

        return new EngineLimits(
            Known(Limit.RoomDimensions),
            roomCount,
            Known(Limit.RoomSafeCount),
            Known(Limit.ItemMaxCount),
            Known(Limit.ItemSafeCount),
            Known(Limit.RoomLightCount),
            Known(Limit.RoomVertexCount),
            Known(Limit.RoomFaceCount),
            Known(Limit.FloorHeight),
            Known(Limit.BoxLimit),
            Known(Limit.OverlapLimit),
            Known(Limit.TexPages),
            Known(Limit.TexInfos));
    }
}
