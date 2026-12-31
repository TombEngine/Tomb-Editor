#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using TombLib.LevelData.Analysis.Spatial;
using TombLib.LevelData.SectorEnums;

namespace TombLib.LevelData.Analysis.Playability;

/// <summary>
/// The level with one set of flip maps on, and how far Lara gets in it: the open space with its bridges and trapdoors, the doorways that the doors shut, and the places that she reaches.
/// </summary>
internal sealed partial class PlayPlan
{
    // An item lies on the highest floor of its sector that is not more than this above it.
    private const float ItemTolerance = Level.FullClickHeight;

    private readonly MovementRules _rules;
    private readonly RouteFinder _finder;
    private readonly int _maxPlaces;
    private readonly ILookup<RoomCell, RoomCell> _links;

    private readonly Queue<RoomCell> _queue = new();
    private readonly Queue<RoomCell> _takeOffs = new();
    private readonly Dictionary<RoomCell, int> _reached = [];

    // The sectors with a deck that she stood on.
    private readonly Dictionary<RoomCell, int> _columns = [];
    private readonly Dictionary<VectorInt2, int> _unreachedAt = [];
    private readonly Dictionary<RoomSector, PlayDoor> _shut = [];
    private readonly HashSet<Room> _doubted = [];

    // The places that a fall that hurts her leads to, each with the room that she falls from, and the rooms where she took one.
    private readonly Dictionary<RoomCell, Room> _falls = [];
    private readonly HashSet<Room> _fellIn = [];

    // How far from a door a step can start that the door stops, in sectors.
    private readonly int _farthestStep;

    /// <summary>Initializes a new instance of the <see cref="PlayPlan"/> class, in which Lara has not reached anything yet.</summary>
    /// <param name="space">The space of the level with the flip maps that are on, and with its bridges and trapdoors.</param>
    /// <param name="profile">The movement limits.</param>
    /// <param name="links">The ways that the caller vouches for.</param>
    /// <param name="maxPlaces">The number of places she reaches at most.</param>
    public PlayPlan(LevelSpace space, MovementProfile profile, IReadOnlyList<PlayLink> links, int maxPlaces)
    {
        Space = space;
        _rules = new MovementRules(space, profile);
        _finder = new RouteFinder(_rules);
        _maxPlaces = maxPlaces;
        _links = links.Where(link => IsOpen(link.From) && IsOpen(link.To)).ToLookup(link => space.Settle(Here(link.From)), link => space.Settle(Here(link.To)));
        Places = [.. AllPlaces()];
        _reached.EnsureCapacity(Places.Count);
        _unreachedAt.EnsureCapacity(Places.Count);

        foreach (RoomCell place in Places)
            _unreachedAt[place.WorldSector] = _unreachedAt.GetValueOrDefault(place.WorldSector) + 1;

        _farthestStep = (int)MathF.Ceiling(_rules.Jumps.Longest) + 1;

        if (space.Level.Settings.Engine.Sectors.HasMonkeySwing)
            FindSwings();
    }

    /// <summary>Gets or sets the steps that all versions of a level share, or <see langword="null"/> when there is only this one.</summary>
    public StepMemory? Memory { get; set; }

    /// <summary>Gets what can take Lara where the check sees no way, or <see langword="null"/> to follow only the ways that it knows.</summary>
    public LevelDoubts? Doubts { get; private set; }

    /// <summary>Gets how far a step of Lara goes at most, in sectors.</summary>
    public int FarthestStep => _farthestStep;

    /// <summary>Gets the open space of the level with its flip maps.</summary>
    public LevelSpace Space { get; }

    /// <summary>Gets the flip groups that are on in it.</summary>
    public IReadOnlySet<int> Flips
        => Space.FlipMapsOn;

    /// <summary>Gets every place where Lara can stand or swim, by room and then by sector, those on bridges and trapdoors last.</summary>
    public IReadOnlyList<RoomCell> Places { get; }

    /// <summary>Gets the places that Lara reaches, each with its step.</summary>
    public IReadOnlyDictionary<RoomCell, int> Reached
        => _reached;

    /// <summary>Gets whether the limit of places stopped the search.</summary>
    public bool IsExhausted { get; private set; }

    /// <summary>
    /// Gets the rooms where Lara takes a fall that hurts her but that she survives. When only the ways that the check knows are followed, she takes none, and these are the rooms where one would lead to a new place.
    /// </summary>
    public IEnumerable<Room> HurtingFalls
        => Doubts is null ? _falls.Where(fall => !_reached.ContainsKey(fall.Key)).Select(static fall => fall.Value).Distinct() : _fellIn;

    /// <summary>Gets whether there are places to go on from.</summary>
    public bool HasMore
        => _queue.Count > 0 || _perchQueue.Count > 0 || _swingQueue.Count > 0 || _ropeQueue.Count > 0 || Doubts is not null && _falls.Count > 0;

    /// <summary>Takes what the check cannot judge as working from now on, first in the rooms where Lara was already.</summary>
    /// <param name="doubts">What it cannot judge.</param>
    /// <param name="step">The step.</param>
    public void Follow(LevelDoubts doubts, int step)
    {
        Doubts = doubts;

        foreach (Room room in _reached.Keys.Select(static place => place.Room).Distinct().ToArray())
        {
            if (!FollowDoubts(room, step))
                return;
        }
    }

    /// <summary>Lets a door shut sectors of the space, as long as it is not open.</summary>
    /// <param name="door">The door.</param>
    public void Shut(PlayDoor door)
    {
        foreach (RoomSector sector in DoorBlock.SectorsOf(door.Door, Space))
            _shut.TryAdd(sector, door);
    }

    /// <summary>Counts a place as reached, to go on from there.</summary>
    /// <param name="place">The place.</param>
    /// <param name="step">The step.</param>
    /// <returns>Whether the search may go on; <see langword="false"/> at its limit of places.</returns>
    public bool Reach(RoomCell place, int step)
    {
        if (!_reached.TryAdd(place, step))
            return !IsExhausted;

        _queue.Enqueue(place);

        if (place.Deck is not null)
            _columns.TryAdd(ColumnOf(place), step);

        _unreachedAt[place.WorldSector] = _unreachedAt.GetValueOrDefault(place.WorldSector) - 1;
        IsExhausted = _reached.Count >= _maxPlaces;

        return !IsExhausted;
    }

    /// <summary>Tells whether Lara reached a place by a step.</summary>
    /// <param name="place">The place.</param>
    /// <param name="step">The step.</param>
    /// <returns><see langword="true"/> when she did.</returns>
    public bool IsReached(RoomCell place, int step = int.MaxValue)
        => _reached.TryGetValue(place, out int at) && at <= step;

    /// <summary>Tells whether Lara stood over a sector by a step: on its floor, or on a bridge or a trapdoor over it.</summary>
    /// <param name="column">The place on the floor of the sector.</param>
    /// <param name="step">The step.</param>
    /// <returns><see langword="true"/> when she did.</returns>
    public bool IsOver(RoomCell column, int step = int.MaxValue)
        => IsReached(column, step) || _columns.TryGetValue(column, out int at) && at <= step;

    /// <summary>Tells whether Lara can be over a sector in a jump, from a place that she reached and that is not lower. The engines test most triggers under her in the air too.</summary>
    /// <param name="column">The place on the floor of the sector.</param>
    /// <returns><see langword="true"/> when nothing is between.</returns>
    public bool IsJumpedOver(RoomCell column)
    {
        _placesAt ??= Places.ToLookup(static place => place.WorldSector);
        float floor = column.FloorAt(0.5f, 0.5f);
        int farthest = (int)MathF.Ceiling(_rules.Jumps.Longest);

        for (int x = -farthest; x <= farthest; x++)
        {
            for (int z = -farthest; z <= farthest; z++)
            {
                var offset = new VectorInt2(x, z);
                float gap = offset is { X: 0, Y: 0 } ? 0.0f : JumpReach.GapOf(offset);

                foreach (RoomCell place in _placesAt[column.WorldSector + offset])
                {
                    if (!_reached.ContainsKey(place) || place.IsWater || place.FloorAt(0.5f, 0.5f) is var height && height < floor)
                        continue;

                    // As far as she jumps to a floor of her own height, she is also above one that is lower. Behind a longer gap she is below the edge of the trigger's sector.
                    if (gap > Math.Max(_rules.Jumps.Reach(0.0f) ?? 0.0f, _rules.Jumps.Reach(floor - height) ?? 0.0f))
                        continue;

                    if (Look(place, new VectorInt2(-x, -z), height + FlightHeight) is { } arrival && Space.Settle(arrival) == column)
                        return true;
                }
            }
        }

        return false;
    }

    /// <summary>
    /// Reaches every place that Lara gets to without opening a door. She jumps last, and only toward the sectors with a place that she does not get to on foot, so that few of the jumps have to be judged.
    /// </summary>
    /// <param name="step">The step.</param>
    /// <param name="cancellation">Stops the search.</param>
    public void Flood(int step, CancellationToken cancellation)
    {
        while (!IsExhausted)
        {
            cancellation.ThrowIfCancellationRequested();

            while (_queue.TryDequeue(out RoomCell place))
            {
                cancellation.ThrowIfCancellationRequested();

                if (Doubts is not null && !FollowDoubts(place.Room, step))
                    return;

                if (!Take(place, Memory?.MovesFrom(_finder, place) ?? _finder.MovesFrom(place, withHurtingFalls: true), step))
                    return;

                foreach (RoomCell next in _links[place])
                {
                    if (!Reach(next, step))
                        return;
                }

                GetOnTightRopes(place);
                CatchSwing(place, step);
                _takeOffs.Enqueue(place);
            }

            if (_swingQueue.TryDequeue(out RoomCell swing))
            {
                SwingFrom(swing, step);
            }
            else if (_ropeQueue.TryDequeue(out (TightRope Rope, RoomCell From) walk))
            {
                WalkOn(walk.Rope, walk.From, step);
            }
            else if (_perchQueue.TryDequeue(out Perch? perch))
            {
                LeavePerch(perch, step);
            }
            else if (_takeOffs.TryDequeue(out RoomCell takeOff))
            {
                if (Take(takeOff, Memory?.JumpsFrom(_finder, takeOff, IsWanted) ?? _finder.JumpsFrom(takeOff, IsWanted, withHurtingFalls: true), step))
                    JumpToWays(takeOff, step);
            }
            else if (!TakeFalls(step))
            {
                // They took room for all places, which counts when there are many versions of a level.
                _queue.TrimExcess();
                _takeOffs.TrimExcess();
                return;
            }
        }
    }

    /// <summary>Goes on from the places around a door or a trapdoor that opened.</summary>
    /// <param name="door">The door.</param>
    public void Revisit(PlayDoor door)
    {
        if (door.Door.Room is not { } room)
            return;

        VectorInt2 sector = room.SectorPos + door.Door.SectorPosition;

        // The door shuts the sector beside it, and a trapdoor or a drawbridge can lie over two.
        int farthest = _farthestStep + 2;

        foreach (RoomCell place in _reached.Keys)
        {
            VectorInt2 offset = place.WorldSector - sector;

            if (Math.Abs(offset.X) <= farthest && Math.Abs(offset.Y) <= farthest)
                _queue.Enqueue(place);
        }

        foreach (Perch perch in _perches.Where(static perch => perch.IsReached))
            _perchQueue.Enqueue(perch);

        foreach (RoomCell swing in _swung)
            _swingQueue.Enqueue(swing);

        // The door can be far along a tight rope.
        foreach ((TightRope Rope, RoomCell Over) walk in _ropesOver.Values.SelectMany(static ropes => ropes))
            _ropeQueue.Enqueue(walk);

        foreach (RoomCell end in _tightRopes?.Select(static ropes => ropes.Key).Where(_reached.ContainsKey) ?? [])
            GetOnTightRopes(end);
    }

    /// <summary>Gets the place on the floor of a sector that has triggers.</summary>
    /// <param name="sector">The sector.</param>
    /// <returns>The place, or <see langword="null"/> when the sector is a wall, or Lara falls through it.</returns>
    public RoomCell? TriggerPlaceOf(RoomSector sector)
    {
        if (sector.Room.Sectors[sector.X, sector.Z] is not { WallPortal: null, IsFullWall: false })
            return null;

        var cell = new RoomCell(sector.Room, sector.X, sector.Z);

        return Space.Settle(cell) == cell ? cell : null;
    }

    /// <summary>Gets the place of an object: where Lara stands or swims at its sector, on the bridge that it lies on; none in a wall.</summary>
    /// <param name="instance">The object.</param>
    /// <returns>The place, or <see langword="null"/>.</returns>
    public RoomCell? PlaceOf(PositionBasedObjectInstance instance)
    {
        if (instance.Room is not { } room)
            return null;

        VectorInt2 sector = instance.SectorPosition;

        if (Space.CellOf(Space.VersionOf(room), sector.X, sector.Y) is not { } cell)
            return null;

        float height = room.WorldPos.Y + instance.Position.Y + ItemTolerance;
        IReadOnlyList<RoomCell> supports = Space.SupportsOf(cell);
        RoomCell[] below = [.. supports.Where(place => place.FloorAt(0.5f, 0.5f) <= height)];

        return below.Length == 0 ? supports[0] : below.MaxBy(static place => place.FloorAt(0.5f, 0.5f));
    }

    /// <summary>Lets Lara go on in this plan from where she stood in another one, when a flip map turned the rooms around her. She falls when the floor is lower now.</summary>
    /// <param name="from">The place in the other plan.</param>
    /// <param name="step">The step.</param>
    /// <returns>Whether that led to a new place, or to a fall that hurts her.</returns>
    public bool Arrive(RoomCell from, int step)
    {
        Room room = Space.VersionOf(from.Room);

        if (IsExhausted || Space.CellOf(room, from.X, from.Z) is not { } cell)
            return false;

        return DropTo(cell, from.FloorAt(0.5f, 0.5f), from.Room, step);
    }

    /// <summary>Tells whether Lara can stand in this plan where she was in another one, or where she falls to from there.</summary>
    /// <param name="column">The place on the floor of the sector in the other plan.</param>
    /// <returns><see langword="false"/> when the sector is a wall now or she dies there.</returns>
    public bool Holds(RoomCell column)
        => CellNow(column) is { } cell && IsOver(Space.Settle(cell));

    /// <summary>Gets the places in the column of a sector where Lara stood.</summary>
    /// <param name="column">The place on the floor of the sector.</param>
    /// <returns>The places.</returns>
    public IEnumerable<RoomCell> StoodOver(RoomCell column)
        => Space.SupportsOf(column).Where(_reached.ContainsKey);

    /// <summary>Reaches every place.</summary>
    /// <param name="step">The step.</param>
    /// <returns>Whether the search may go on.</returns>
    public bool ReachAll(int step)
        => Places.All(place => Reach(place, step));

    // Takes the things in a room that the check cannot judge as working, once Lara is in it.
    private bool FollowDoubts(Room room, int step)
    {
        if (!_doubted.Add(room) || Doubts?.ReachFrom(room) is not { } reach)
            return true;

        if (reach == DoubtReach.Level)
            return ReachAll(step);

        HashSet<Room> rooms = [room];

        if (reach == DoubtReach.RoomsAround)
            rooms.UnionWith(room.Portals.Select(portal => Space.VersionOf(portal.AdjoiningRoom)));

        return Places.Where(place => rooms.Contains(place.Room)).All(place => Reach(place, step));
    }

    // Whether there is a place at a world sector that Lara has not reached.
    private bool IsWanted(VectorInt2 sector)
        => _unreachedAt.GetValueOrDefault(sector) > 0;

    // A sector that a caller names in the base room, in the version of the room that is there now.
    private RoomCell Here(RoomCell cell)
        => cell with { Room = Space.VersionOf(cell.Room) };

    // A flip map can put a wall where a way of the caller starts or ends.
    private bool IsOpen(RoomCell cell)
        => !Here(cell).Sector.IsFullWall;

    private RoomCell ColumnOf(RoomCell place)
        => place.Deck is null ? place : Space.Settle(place with { Deck = null });

    // Reaches the places that the steps from a place lead to. Answers whether the search may go on.
    private bool Take(RoomCell place, IEnumerable<RouteStep> steps, int step)
    {
        foreach (RouteStep routeStep in steps)
        {
            if (routeStep.Move.To is not { } next || _reached.ContainsKey(next) || IsShut(place, routeStep, next))
                continue;

            if (routeStep.Move.Kind == MoveKind.Fall || routeStep.Jump is { Hurts: true })
                _falls.TryAdd(next, place.Room);
            else if (!Reach(next, step))
                return false;
        }

        return true;
    }

    // Takes the falls that hurt her, when there is no other way left. Answers whether one led to a new place.
    private bool TakeFalls(int step)
    {
        if (Doubts is null)
            return false;

        KeyValuePair<RoomCell, Room>[] falls = [.. _falls.Where(fall => !_reached.ContainsKey(fall.Key))];
        _falls.Clear();

        foreach ((RoomCell place, Room room) in falls)
        {
            _fellIn.Add(room);

            if (!Reach(place, step))
                break;
        }

        return falls.Length > 0;
    }

    // Whether a step of Lara runs into a shut door: the sector she moves into is shut, or for a move across the side of her sector every way to the place crosses a shut sector, or for a jump a sector along
    // its line is shut.
    private bool IsShut(RoomCell place, RouteStep routeStep, RoomCell next)
    {
        if (_shut.Count == 0)
            return false;

        if (IsShut(next.Room, next.X, next.Z))
            return true;

        if (routeStep.Jump is { } jump)
            return IsShutAlong(place, jump.Path);

        Direction direction = routeStep.Move.Direction;

        if (direction == Direction.None)
            return false;

        VectorInt2 offset = LevelSpace.OffsetOf(direction);
        RoomCell column = ColumnOf(next);
        bool isShut = false;

        foreach (RoomCell cell in Space.Stack(place))
        {
            if (Space.Step(cell, direction) is not { } ahead || Space.Settle(ahead) != column)
                continue;

            if (!IsShut(cell.Room, cell.X + offset.X, cell.Z + offset.Y))
                return false;

            isShut = true;
        }

        return isShut;
    }

    private bool IsShutAlong(RoomCell place, IReadOnlyList<Direction> path)
    {
        RoomCell current = place;

        foreach (Direction direction in path)
        {
            VectorInt2 along = LevelSpace.OffsetOf(direction);

            if (IsShut(current.Room, current.X + along.X, current.Z + along.Y))
                return true;

            if (Space.Step(current, direction) is not { } ahead)
                return false;

            current = ahead;
        }

        return false;
    }

    private bool IsShut(Room room, int x, int z)
        => _shut.TryGetValue(new RoomSector(room, x, z), out PlayDoor? door) && door.OpenedAt is null;

    private IEnumerable<RoomCell> AllPlaces()
    {
        foreach (Room room in Space.Rooms)
        {
            for (int x = 0; x < room.NumXSectors; x++)
            {
                for (int z = 0; z < room.NumZSectors; z++)
                {
                    if (TriggerPlaceOf(new RoomSector(room, x, z)) is { } place)
                        yield return place;
                }
            }
        }

        foreach (RoomCell deck in Space.Decks)
            yield return deck;
    }
}
