#nullable enable

using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace TombLib.LevelData.Compilers.Pathfinding.Preview;

/// <summary>
/// Keeps the pathfinding preview of a level until the level changes: it is built again when a room was added, removed, replaced or moved in the order
/// the engine numbers them, or when anything the generator reads changed (<see cref="PathfindingInputStamp"/>). Building it costs a run of the
/// generator; checking it reads every sector once.
/// </summary>
/// <remarks>
/// The cache is safe to use from several threads. It holds its levels weakly, so a closed level goes with its preview and its rooms.
/// </remarks>
public sealed class PathfindingPreviewCache
{
    private readonly ConditionalWeakTable<Level, Entry> _entries = new();

    /// <summary>Gets the preview of a level, building it only when the level changed since the last call.</summary>
    /// <param name="level">The level.</param>
    /// <returns>The preview.</returns>
    public PathfindingPreview Get(Level level)
        => Get(level, out _);

    /// <summary>Gets the preview of a level, building it only when the level changed since the last call, and tells whether it was built now.</summary>
    /// <param name="level">The level.</param>
    /// <param name="built"><see langword="true"/> when the preview was built by this call; <see langword="false"/> when it came from the cache.</param>
    /// <returns>The preview.</returns>
    public PathfindingPreview Get(Level level, out bool built)
    {
        lock (_entries)
        {
            IReadOnlyList<Room?> rooms = PathfindingPreview.RoomsInEngineOrder(level);
            ulong stamp = PathfindingInputStamp.Of(level.Settings.GameVersion, rooms);

            if (_entries.TryGetValue(level, out Entry? entry) && entry.Stamp == stamp && SameRooms(entry.Rooms, rooms))
            {
                built = false;
                return entry.Preview;
            }

            PathfindingPreview preview = PathfindingPreview.Build(level, rooms);

            _entries.AddOrUpdate(level, new Entry([.. rooms], stamp, preview));
            built = true;
            return preview;
        }
    }

    private static bool SameRooms(Room?[] cached, IReadOnlyList<Room?> rooms)
    {
        if (cached.Length != rooms.Count)
            return false;

        for (int index = 0; index < cached.Length; index++)
        {
            if (!ReferenceEquals(cached[index], rooms[index]))
                return false;
        }

        return true;
    }

    private sealed record Entry(Room?[] Rooms, ulong Stamp, PathfindingPreview Preview);
}
