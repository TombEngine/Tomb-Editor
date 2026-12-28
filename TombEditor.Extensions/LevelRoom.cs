using System.Collections.Generic;
using System.Numerics;

namespace TombEditor.Extensions;

/// <summary>
/// Names a room while the editor runs. The number says nothing else, is not saved with the level (<see cref="ChangeOwnData.Rooms"/> is for that) and is never given twice.
/// </summary>
/// <param name="Number">The number.</param>
public readonly record struct RoomId(long Number)
{
    /// <summary>Makes an id for a room that an edit adds, so that the other changes of the edit can name it. It can be used on any thread.</summary>
    /// <returns>The id. It is the one of the room once the edit was applied, and names nothing until then.</returns>
    public static RoomId CreateNew()
        => new(NewIds.Next());
}

/// <summary>
/// A room of a level.
/// </summary>
public sealed record LevelRoom
{
    /// <summary>Gets the id.</summary>
    public required RoomId Id { get; init; }

    /// <summary>Gets the number that the editor shows in front of the name. A deleted room leaves its number free for another one.</summary>
    public required int Number { get; init; }

    /// <summary>Gets the name.</summary>
    public required string Name { get; init; }

    /// <summary>Gets the corner of the room with the smallest X and Z in the level, in units. A sector is 1024 units wide.</summary>
    public required Vector3 Position { get; init; }

    /// <summary>Gets the number of sectors along X, with the outer walls.</summary>
    public required int Width { get; init; }

    /// <summary>Gets the number of sectors along Z, with the outer walls.</summary>
    public required int Length { get; init; }

    /// <summary>Gets the tags.</summary>
    public IReadOnlyList<string> Tags { get; init; } = [];

    /// <summary>Gets whether the room is locked, which keeps it from being moved.</summary>
    public bool IsLocked { get; init; }

    /// <summary>Gets how the room looks, sounds and plays.</summary>
    public RoomSettings Settings { get; init; } = new();

    /// <summary>Gets the number of the flipmap that swaps the room, or <see langword="null"/> when none does.</summary>
    public int? FlipMap { get; init; }

    /// <summary>Gets the room that the flipmap swaps this one with, or <see langword="null"/>.</summary>
    public RoomId? FlipRoom { get; init; }

    /// <summary>Gets whether this is the room that comes with the flipmap, and not the one that the level starts with.</summary>
    public bool IsFlipped { get; init; }
}

/// <summary>
/// A rectangle of sectors of a room.
/// </summary>
/// <param name="X">The first sector along X. The outer wall is sector 0.</param>
/// <param name="Z">The first sector along Z.</param>
/// <param name="Width">The number of sectors along X.</param>
/// <param name="Length">The number of sectors along Z.</param>
public readonly record struct SectorArea(int X, int Z, int Width, int Length);
