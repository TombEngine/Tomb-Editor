#nullable enable

using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using TombLib.LevelData.Analysis.Spatial;

namespace TombLib.LevelData.Analysis.Playability;

/// <summary>The flip groups of a level that change something for Lara, and what the triggers for flip maps do with them.</summary>
/// <remarks>
/// <c>TO_FLIPMAP</c>, <c>TO_FLIPON</c> and <c>TO_FLIPOFF</c> in <c>Game/control/trigger.cpp</c> of TombEngine, and <c>M_HandleFlipMap</c>, <c>M_HandleFlipOn</c> and <c>M_HandleFlipOff</c> of TRX: a flip map trigger adds its code
/// bits to those of the flip map, whatever the type of the trigger is, and with all five the flip map goes on; only a switch takes them away again. The other two do nothing before the flip map has all five, but in TR5 they
/// always work (<see cref="TombLib.LevelData.Engines.TriggerRules.FlipOnNeedsCodeBits"/>).
/// </remarks>
internal sealed class FlipGroups
{
    private readonly bool _flipsAllRooms;
    private readonly bool _flipOnNeedsCodeBits;
    private readonly HashSet<int> _changing;
    private readonly Dictionary<int, byte> _bits = [];

    /// <summary>Initializes a new instance of the <see cref="FlipGroups"/> class.</summary>
    /// <param name="level">The level.</param>
    /// <param name="on">The flip maps that are on at the start, as after a trigger with all code bits, or <see langword="null"/> for none.</param>
    public FlipGroups(Level level, IReadOnlySet<int>? on = null)
    {
        foreach (int map in on ?? new HashSet<int>())
            _bits[map] = PlayDoor.AllCodeBits;

        _flipOnNeedsCodeBits = level.Settings.Engine.Triggers.FlipOnNeedsCodeBits;
        _flipsAllRooms = level.Settings.Engine.Rooms.FlipsAllRooms(level.Settings);
        _changing = [.. level.ExistingRooms.Where(static room => room.AlternateBaseRoom is null && room.AlternateRoom is { } flipped && Differ(room, flipped)).Select(static room => (int)room.AlternateGroup)];
    }

    /// <summary>Gets the groups that change something.</summary>
    public IReadOnlyCollection<int> Changing
        => _changing;

    /// <summary>Gets how many code bits of the flip maps are set, which only grows.</summary>
    public int BitsSet
        => _bits.Values.Sum(static bits => BitOperations.PopCount(bits));

    /// <summary>Lets a trigger act on the flip maps, and tells which sets of them can be on after it.</summary>
    /// <param name="trigger">The trigger, one that names a flip map.</param>
    /// <param name="setup">The trigger that sets up its sector.</param>
    /// <param name="on">The groups that are on before.</param>
    /// <returns>The set of groups, or <see langword="null"/> when the trigger changes none.</returns>
    public IReadOnlySet<int>? After(TriggerInstance trigger, TriggerInstance setup, IReadOnlySet<int> on)
    {
        if (!trigger.NamesFlipMap() || trigger.Target is not TriggerParameterUshort target)
            return null;

        int map = target.Key;

        if (trigger.TargetType == TriggerTargetType.FlipMap)
            _bits[map] = (byte)(_bits.GetValueOrDefault(map) | setup.CodeBits & PlayDoor.AllCodeBits);

        if ((_flipOnNeedsCodeBits || trigger.TargetType == TriggerTargetType.FlipMap) && _bits.GetValueOrDefault(map) != PlayDoor.AllCodeBits)
            return null;

        return trigger.TargetType switch
        {
            // Thrown again, a switch takes the bits away.
            TriggerTargetType.FlipMap => With(on, map, isOn: setup.TriggerType != TriggerType.Switch || !IsOn(on, map)),
            TriggerTargetType.FlipOn => With(on, map, isOn: true),
            _ => With(on, map, isOn: false)
        };
    }

    /// <summary>Gets the set of groups with a flip map on or off.</summary>
    /// <param name="on">The groups that are on before.</param>
    /// <param name="map">The flip map.</param>
    /// <param name="isOn">Whether it is on after.</param>
    /// <returns>The set, or <see langword="null"/> when that changes nothing for Lara.</returns>
    public IReadOnlySet<int>? With(IReadOnlySet<int> on, int map, bool isOn)
    {
        if (_flipsAllRooms)
            return _changing.Count == 0 || _changing.IsSubsetOf(on) == isOn ? null : isOn ? _changing : new HashSet<int>();

        if (!_changing.Contains(map) || on.Contains(map) == isOn)
            return null;

        return new HashSet<int>(isOn ? on.Append(map) : on.Where(group => group != map));
    }

    private bool IsOn(IReadOnlySet<int> on, int map)
        => _flipsAllRooms ? _changing.IsSubsetOf(on) : on.Contains(map);

    // Whether the check would read anything else in the one version than in the other.
    private static bool Differ(Room room, Room flipped)
    {
        if (room.Properties.Type != flipped.Properties.Type || room.WorldPos != flipped.WorldPos || room.SectorSize != flipped.SectorSize || flipped.Objects.OfType<MoveableInstance>().Any())
            return true;

        for (int x = 0; x < room.NumXSectors; x++)
        {
            for (int z = 0; z < room.NumZSectors; z++)
            {
                if (Differ(new RoomCell(room, x, z), new RoomCell(flipped, x, z)))
                    return true;
            }
        }

        return false;
    }

    private static bool Differ(RoomCell cell, RoomCell flipped)
    {
        Sector first = cell.Room.Sectors[cell.X, cell.Z];
        Sector second = flipped.Room.Sectors[cell.X, cell.Z];
        var sector = new VectorInt2(cell.X, cell.Z);

        if (first.Type != second.Type || first.Flags != second.Flags || first.WallPortal?.AdjoiningRoom != second.WallPortal?.AdjoiningRoom || first.Triggers.Count != second.Triggers.Count)
            return true;

        if (PortalConnections.OfFloor(cell.Room, sector, true).TraversableType != PortalConnections.OfFloor(flipped.Room, sector, true).TraversableType
            || PortalConnections.OfCeiling(cell.Room, sector, true).TraversableType != PortalConnections.OfCeiling(flipped.Room, sector, true).TraversableType)
        {
            return true;
        }

        if (!first.Triggers.Zip(second.Triggers).All(static pair => IsSame(pair.First, pair.Second)))
            return true;

        // Near the four corners and the middle, so that both triangles of a split sector are looked at.
        return !first.IsFullWall && new[] { (0.1f, 0.1f), (0.9f, 0.1f), (0.1f, 0.9f), (0.9f, 0.9f), (0.5f, 0.5f) }
            .Any(point => cell.FloorAt(point.Item1, point.Item2) != flipped.FloorAt(point.Item1, point.Item2) || cell.CeilingAt(point.Item1, point.Item2) != flipped.CeilingAt(point.Item1, point.Item2));
    }

    private static bool IsSame(TriggerInstance first, TriggerInstance second)
        => first.TriggerType == second.TriggerType && first.TargetType == second.TargetType && Equals(first.Target, second.Target) && Equals(first.Timer, second.Timer) && Equals(first.Extra, second.Extra)
            && first.CodeBits == second.CodeBits;
}
