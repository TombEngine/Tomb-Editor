#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using TombLib.LevelData.Analysis.Spatial;

namespace TombLib.LevelData.Analysis.Playability;

/// <summary>
/// The steps that one plan of the level found, for the others: far from the rooms that a flip map turns and from the bridges, Lara gets from a place to the same ones in every plan, whatever the doors do.
/// </summary>
internal sealed class StepMemory
{
    private readonly HashSet<VectorInt2> _own = [];
    private readonly Dictionary<RoomCell, Jumps> _jumps = [];
    private readonly Dictionary<RoomCell, RouteStep[]> _moves = [];

    /// <summary>Initializes a new instance of the <see cref="StepMemory"/> class.</summary>
    /// <param name="space">The space of a plan, with its decks.</param>
    /// <param name="flipGroups">The groups that a flip map can turn.</param>
    /// <param name="farthestStep">How far a step of Lara goes at most, in sectors.</param>
    public StepMemory(LevelSpace space, IReadOnlyCollection<int> flipGroups, int farthestStep)
    {
        foreach (Room room in space.Rooms.Where(room => room.AlternateOpposite is not null && flipGroups.Contains(room.AlternateGroup)))
            Keep(room.SectorPos, room.SectorPos + room.SectorSize - VectorInt2.One, farthestStep);

        foreach (RoomCell deck in space.Decks)
            Keep(deck.WorldSector, deck.WorldSector, farthestStep);
    }

    /// <summary>Gets the moves without a jump from a place, the falls that hurt her among them.</summary>
    /// <param name="finder">The finder with the rules of the space that she is in.</param>
    /// <param name="place">The place.</param>
    /// <returns>The moves.</returns>
    public IEnumerable<RouteStep> MovesFrom(RouteFinder finder, RoomCell place)
    {
        if (_own.Contains(place.WorldSector))
            return finder.MovesFrom(place, withHurtingFalls: true);

        if (!_moves.TryGetValue(place, out RouteStep[]? moves))
            _moves[place] = moves = [.. finder.MovesFrom(place, withHurtingFalls: true)];

        return moves;
    }

    /// <summary>Gets the jumps from a place, those that end in a fall that hurts her among them.</summary>
    /// <param name="finder">The finder with the rules of the space that she is in.</param>
    /// <param name="place">The place.</param>
    /// <param name="isWanted">Tells whether a jump to a world sector is of interest. Jumps to others can be among them.</param>
    /// <returns>The jumps.</returns>
    public IEnumerable<RouteStep> JumpsFrom(RouteFinder finder, RoomCell place, Func<VectorInt2, bool> isWanted)
    {
        if (_own.Contains(place.WorldSector))
            return finder.JumpsFrom(place, isWanted, withHurtingFalls: true);

        if (!_jumps.TryGetValue(place, out Jumps? jumps))
            _jumps[place] = jumps = new Jumps();

        // Only the sectors that no plan has asked for yet are judged.
        jumps.Found.AddRange(finder.JumpsFrom(place, sector => isWanted(sector) && jumps.Judged.Add(sector), withHurtingFalls: true));
        return jumps.Found;
    }

    private void Keep(VectorInt2 first, VectorInt2 last, int farthestStep)
    {
        for (int x = first.X - farthestStep; x <= last.X + farthestStep; x++)
        {
            for (int z = first.Y - farthestStep; z <= last.Y + farthestStep; z++)
                _own.Add(new VectorInt2(x, z));
        }
    }

    private sealed class Jumps
    {
        public HashSet<VectorInt2> Judged { get; } = [];

        public List<RouteStep> Found { get; } = [];
    }
}
