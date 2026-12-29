#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using TombLib.LevelData.Analysis.Spatial;
using TombLib.LevelData.Triggers;

namespace TombLib.LevelData.Analysis.Playability;

/// <summary>
/// Plays a level through from Lara's start: which places she reaches by the route rules (<see cref="RouteFinder.StepsFrom"/>, with the movement limits of the level), and in which
/// order the doors open and the holes are used as she reaches their switches, keys, puzzle items and triggers.
/// </summary>
/// <remarks>
/// <para>
/// A closed door is a wall in the sectors that it shuts (<see cref="DoorBlock"/>). Lara reaches what she can; then every trigger sector she reaches fires, a key trigger only when she
/// holds the item its hole takes, and the doors whose code bits are then all set open (<c>Item_IsTriggerActive</c> in TRX <c>game/items/utils.c</c>). She goes on from the doors that
/// opened, round after round, until nothing more opens. The type of the trigger that sets up a sector decides how it fires (<c>M_TestSectorTrigger</c> in TRX
/// <c>game/rooms/floor_data.c</c>): a switch, key or pickup trigger waits for its object, which is the target of that trigger, and fires the other triggers of the sector; a plain
/// trigger, a pad and the triggers of a stance fire when she gets there; anti triggers and dummies open nothing. A heavy trigger fires for an object such as an enemy or a pushed
/// block, which the check does not follow, so it is taken to fire when Lara reaches it. The code bits of a sector are those of the trigger that sets it up, too.
/// </para>
/// <para>
/// What a TRNG action, flip effect or timer field does with a door or an item that it names is not known here. It is taken to open the door and to show the item, whatever the code bits
/// are, and the report says so of the door. The game runs them on the sector of an anti trigger as well, since only the triggers of objects look at the type of the sector.
/// </para>
/// <para>
/// The check plays the level that the compiler writes: a trigger that the engine of the level does not have is left out, and an object that no loaded wad has is not in the game, so it is
/// never reached, opened or used, shuts no doorway, and no trigger that waits for it fires.
/// </para>
/// <para>
/// The check reads the level with every flip map off, as the spatial queries do, or with those on that the caller names (<see cref="PlayabilityAssumptions"/>): the other version of a
/// room, and its triggers and objects, are not followed. Monkey swings, ropes, poles (<see cref="PlayabilityReport.Unfollowed"/>), pushable blocks, bridges and other moveables that change where Lara can go are not followed either, nor are volumes, event sets and scripts that open doors; but a door that no
/// trigger opens and a script or an event set does (<see cref="ScriptedNames"/>) is taken as open, so that what lies behind it is still judged. A key is
/// taken as kept after use; <see cref="PlayabilityReport.Shortages"/> tells where holes take more items than the level has.
/// </para>
/// </remarks>
public sealed class PlayabilityAnalysis
{
    /// <summary>The number of places the check reaches at most by default: more than the places of a large level, so a check of the editor thread ends in a few seconds.</summary>
    public const int DefaultMaxPlaces = 100_000;

    private const byte AllCodeBits = 0x1F;

    private readonly Level _level;
    private readonly TRVersion.Game _game;
    private readonly LevelSpace _space;
    private readonly MovementRules _rules;
    private readonly RouteFinder _finder;
    private readonly int _maxPlaces;

    private readonly Dictionary<uint, PlayRole> _roles = [];
    private readonly Dictionary<RoomCell, int> _reached = [];
    private readonly Queue<RoomCell> _queue = new();
    private readonly Queue<RoomCell> _takeOffs = new();
    private readonly List<RoomCell> _places;
    private readonly Dictionary<VectorInt2, int> _unreachedAt;
    private readonly List<Spot> _spots = [];
    private readonly Dictionary<TriggerInstance, List<Spot>> _spotsOfTrigger = new(ReferenceEqualityComparer.Instance);
    private readonly Dictionary<MoveableInstance, List<Spot>> _spotsOfDevice = new(ReferenceEqualityComparer.Instance);
    private readonly Dictionary<MoveableInstance, DoorState> _doors = new(ReferenceEqualityComparer.Instance);
    private readonly Dictionary<RoomSector, DoorState> _shut = [];
    private readonly Dictionary<MoveableInstance, ItemState> _items = new(ReferenceEqualityComparer.Instance);
    private readonly Dictionary<QuestItem, int> _held = [];
    private readonly PlayabilityAssumptions _assumptions;
    private readonly ILookup<RoomCell, RoomCell> _links;
    private bool _exhausted;

    private PlayabilityAnalysis(Level level, PlayabilityAssumptions assumptions, int maxPlaces)
    {
        _level = level;
        _game = level.Settings.GameVersion;
        _space = new LevelSpace(level, assumptions.FlipMapsOn);
        _rules = new MovementRules(_space, MovementProfile.Of(level.Settings));
        _finder = new RouteFinder(_rules);
        _maxPlaces = maxPlaces;
        _assumptions = assumptions;
        _links = assumptions.Links.ToLookup(link => _space.Settle(link.From), link => _space.Settle(link.To));
        _places = [.. AllPlaces()];
        _unreachedAt = _places.GroupBy(static place => place.WorldSector).ToDictionary(static places => places.Key, static places => places.Count());
    }

    /// <summary>Plays a level through from Lara's start.</summary>
    /// <param name="level">The level, which the check reads and does not change. Its reachability limits decide the moves.</param>
    /// <param name="maxPlaces">The number of places the check reaches at most.</param>
    /// <returns>The report.</returns>
    public static PlayabilityReport Run(Level level, int maxPlaces = DefaultMaxPlaces)
        => Run(level, PlayabilityAssumptions.None, maxPlaces);

    /// <summary>Plays a level through from Lara's start, with what the caller vouches for.</summary>
    /// <param name="level">The level, which the check reads and does not change. Its reachability limits decide the moves.</param>
    /// <param name="assumptions">The ways, the open doors and the flip maps that the check takes for granted.</param>
    /// <param name="maxPlaces">The number of places the check reaches at most.</param>
    /// <returns>The report.</returns>
    public static PlayabilityReport Run(Level level, PlayabilityAssumptions assumptions, int maxPlaces = DefaultMaxPlaces)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(maxPlaces, 1);

        return new PlayabilityAnalysis(level, assumptions, maxPlaces).Play();
    }

    private PlayabilityReport Play()
    {
        ReadObjects();
        ReadTriggers();
        OpenScriptedDoors();

        MoveableInstance? lara = LaraStart.Of(_level);
        RoomCell? start = lara is null ? null : StartOf(lara);
        int step = 0;

        if (start is { } from)
        {
            Enter(from, 0);

            while (true)
            {
                Flood(step);

                // What Lara reached before the limit still fires, so the report judges it; what she did not reach is not judged.
                if (!Settle(step) || _exhausted || _queue.Count == 0)
                    break;

                step++;
            }
        }

        return Report(lara, start, step);
    }

    // Reaches every place that Lara gets to from the queue without opening a door; a move into a shut door waits at the door. She jumps last, and only toward the sectors with a place that she does not
    // get to on foot, so that few of the jumps have to be judged.
    private void Flood(int step)
    {
        while (true)
        {
            while (_queue.TryDequeue(out RoomCell place))
            {
                if (!Take(place, _finder.MovesFrom(place), step))
                    return;

                foreach (RoomCell next in _links[place])
                {
                    if (!_reached.ContainsKey(next) && !Reach(next, step))
                        return;
                }

                _takeOffs.Enqueue(place);
            }

            if (!_takeOffs.TryDequeue(out RoomCell takeOff))
                return;

            if (!Take(takeOff, _finder.JumpsFrom(takeOff, sector => _unreachedAt.GetValueOrDefault(sector) > 0), step))
                return;
        }
    }

    // Reaches the places that the steps from a place lead to. Answers whether the check may go on.
    private bool Take(RoomCell place, IEnumerable<RouteStep> steps, int step)
    {
        foreach (RouteStep routeStep in steps)
        {
            if (routeStep.Move.To is not { } next || _reached.ContainsKey(next))
                continue;

            if (ShutBy(place, routeStep) is { } door)
                door.Waiting.Add(next);
            else if (!Reach(next, step))
                return false;
        }

        return true;
    }

    // Counts a place as reached, to go on from there. Answers whether the check may go on.
    private bool Reach(RoomCell place, int step)
    {
        Enter(place, step);
        _exhausted = _reached.Count >= _maxPlaces;

        return !_exhausted;
    }

    private void Enter(RoomCell place, int step)
    {
        _reached[place] = step;
        _queue.Enqueue(place);
        _unreachedAt[place.WorldSector] = _unreachedAt.GetValueOrDefault(place.WorldSector) - 1;
    }

    // Picks up the items and fires the triggers that Lara reaches by a step, over and over, since a trigger can show an item and an item can let a key trigger fire. Answers whether a
    // door opened, which lets the places that waited at it into the next step: those places count from the next step on, so what lies on them waits for that step too.
    private bool Settle(int step)
    {
        bool opened = false;
        bool changed;

        do
        {
            changed = false;

            foreach (ItemState item in _items.Values)
            {
                if (item.ReachedAt is null && !item.Missing && item.Visible && item.Place is { } place && ReachedBy(place, step))
                {
                    item.ReachedAt = step;
                    changed = true;

                    if (item.Quest is { } quest)
                        _held[quest] = _held.GetValueOrDefault(quest) + 1;
                }
            }

            foreach (Spot spot in _spots)
            {
                if (spot.FiredAt is not null || !CanFire(spot, step))
                    continue;

                spot.FiredAt = step;
                changed = true;
                opened |= Fire(spot, step);
            }
        }
        while (changed);

        return opened;
    }

    private bool ReachedBy(RoomCell place, int step)
        => _reached.TryGetValue(place, out int at) && at <= step;

    private bool CanFire(Spot spot, int step)
    {
        if (spot.Place is not { } place || !ReachedBy(place, step))
            return false;

        if (!(OpensThings(spot) || ActsOnThings(spot)) || (spot.Device is { } device && IsMissing(device)))
            return false;

        if (spot.Type == TriggerType.Key && spot.Device is { } hole && QuestItem.Of(_game, hole.WadObjectId.TypeId) is { Role: QuestRole.Hole } quest)
            return Holds(quest.Taken);

        return true;
    }

    private static bool OpensThings(Spot spot)
        => spot.Type is not (TriggerType.Antipad or TriggerType.Antitrigger or TriggerType.HeavyAntitrigger or TriggerType.Dummy);

    // A sector that opens nothing by its type, but whose TRNG triggers run all the same. A dummy runs nothing.
    private static bool ActsOnThings(Spot spot)
        => spot.Type != TriggerType.Dummy && spot.Actions.Any(static action => action.NamedMoveables().Any(target => action.NamingOf(target) == TriggerNaming.ActsOn));

    private bool IsMissing(MoveableInstance moveable)
        => MissingObjects.IsMissing(moveable, _level.Settings);

    private bool Holds(QuestItem item)
    {
        if (_held.GetValueOrDefault(item) > 0)
            return true;

        return _held.GetValueOrDefault(item with { Role = QuestRole.Piece, Piece = 1 }) > 0 && _held.GetValueOrDefault(item with { Role = QuestRole.Piece, Piece = 2 }) > 0;
    }

    // Applies the actions of a sector that fired: it sets the code bits of the doors it names, shows the items it names, and opens the doors that its TRNG triggers name. Answers whether
    // a door opened. What is known of a door goes first, so a door that its code bits open is not told as one that the check only assumes to be open.
    private bool Fire(Spot spot, int step)
    {
        bool opened = false;

        if (OpensThings(spot))
        {
            foreach (DoorState door in Named(spot, TriggerNaming.Triggers))
            {
                door.Bits |= (byte)(spot.Setup.CodeBits & AllCodeBits);

                if (door.Bits == AllCodeBits)
                    opened |= Open(door, step);
            }
        }

        foreach (DoorState door in Named(spot, TriggerNaming.ActsOn))
        {
            door.IsAssumed |= door.OpenedAt is null;
            opened |= Open(door, step);
        }

        return opened;
    }

    // The doors of the game that the actions of a sector name in one way; the items that they name so are shown.
    private List<DoorState> Named(Spot spot, TriggerNaming naming)
    {
        var doors = new List<DoorState>();

        foreach (TriggerInstance action in spot.Actions)
        {
            foreach (MoveableInstance target in action.NamedMoveables().Where(target => action.NamingOf(target) == naming))
            {
                if (_items.TryGetValue(target, out ItemState? item))
                    item.Visible = true;

                if (_doors.TryGetValue(target, out DoorState? door) && !door.Missing)
                    doors.Add(door);
            }
        }

        return doors;
    }

    // Opens a door for the next step, which lets in the places that waited at it. Answers whether it was shut.
    private bool Open(DoorState door, int step)
    {
        if (door.OpenedAt is not null)
            return false;

        door.OpenedAt = step + 1;

        foreach (RoomCell waiting in door.Waiting)
        {
            if (!_reached.ContainsKey(waiting) && !Reach(waiting, step + 1))
                break;
        }

        return true;
    }

    // The shut door that a step of Lara runs into, or none: the sector she moves into is shut, or for a move across the side of her sector every way to the place crosses a shut
    // sector, or for a jump a sector along its line is shut.
    private DoorState? ShutBy(RoomCell place, RouteStep routeStep)
    {
        if (_shut.Count == 0 || routeStep.Move.To is not { } next)
            return null;

        if (Shut(next.Room, next.X, next.Z) is { } onTarget)
            return onTarget;

        if (routeStep.Jump is { } jump)
        {
            RoomCell current = place;

            foreach (SectorEnums.Direction direction in jump.Path)
            {
                VectorInt2 along = LevelSpace.OffsetOf(direction);

                if (Shut(current.Room, current.X + along.X, current.Z + along.Y) is { } inTheWay)
                    return inTheWay;

                if (_space.Step(current, direction) is not { } ahead)
                    return null;

                current = ahead;
            }

            return null;
        }

        Move move = routeStep.Move;

        if (move.Direction == SectorEnums.Direction.None)
            return null;

        VectorInt2 offset = LevelSpace.OffsetOf(move.Direction);
        DoorState? door = null;

        foreach (RoomCell cell in _space.Stack(place))
        {
            if (_space.Step(cell, move.Direction) is not { } ahead || _space.Settle(ahead) != next)
                continue;

            if (Shut(cell.Room, cell.X + offset.X, cell.Z + offset.Y) is not { } across)
                return null;

            door ??= across;
        }

        return door;
    }

    private DoorState? Shut(Room room, int x, int z)
        => _shut.TryGetValue(new RoomSector(room, x, z), out DoorState? door) && door.OpenedAt is null ? door : null;

    private void ReadObjects()
    {
        foreach (Room room in _space.Rooms)
        {
            foreach (MoveableInstance moveable in room.Objects.OfType<MoveableInstance>())
            {
                PlayRole role = RoleOf(moveable);

                switch (role)
                {
                    case PlayRole.Pickup or PlayRole.KeyItem or PlayRole.PuzzleItem:
                        _items[moveable] = new ItemState(moveable, role, QuestItem.Of(_game, moveable.WadObjectId.TypeId), PlaceOf(moveable), !moveable.Invisible, IsMissing(moveable));
                        break;

                    case PlayRole.Door or PlayRole.InteractiveDoor:
                        AddDoor(moveable, role);
                        break;
                }
            }
        }
    }

    private void AddDoor(MoveableInstance moveable, PlayRole role)
    {
        bool missing = IsMissing(moveable);
        bool startsOpen = !missing && (moveable.CodeBits & AllCodeBits) == AllCodeBits;
        var door = new DoorState(moveable, role, startsOpen, (byte)(moveable.CodeBits & AllCodeBits), missing);

        _doors[moveable] = door;

        // The game does not have the door, so nothing stands in the doorway.
        if (missing)
            return;

        // A door that starts open, that Lara opens herself, or that the caller says is open, never stands in her way.
        if (startsOpen || role == PlayRole.InteractiveDoor || _assumptions.OpenDoors.Contains(moveable))
            door.OpenedAt = 0;

        if (door.OpenedAt is not null)
            return;

        foreach (RoomSector sector in DoorBlock.SectorsOf(moveable, _space))
            _shut.TryAdd(sector, door);
    }

    private void ReadTriggers()
    {
        foreach (Room room in _space.Rooms)
        {
            for (int x = 0; x < room.NumXSectors; x++)
            {
                for (int z = 0; z < room.NumZSectors; z++)
                {
                    if (room.Sectors[x, z].Triggers.Count > 0)
                        AddSpot(room, x, z);
                }
            }
        }
    }

    private void OpenScriptedDoors()
    {
        DoorState[] unnamed = [.. _doors.Values.Where(door => !door.Missing && door.OpenedAt is null && !string.IsNullOrEmpty(door.Door.LuaName) && !OpenersNaming(door.Door).Any())];

        if (unnamed.Length == 0)
            return;

        var names = new ScriptedNames(_level.Settings);

        foreach (DoorState door in unnamed)
        {
            door.ScriptedIn = names.PlaceOf(door.Door.LuaName);

            if (door.ScriptedIn is not null)
                door.OpenedAt = 0;
        }
    }

    private void AddSpot(Room room, int x, int z)
    {
        Sector sector = room.Sectors[x, z];
        SectorTriggerChain chain = SectorTriggerChain.Of(_level.Settings, sector);

        if (chain.Setup is not { } setup)
            return;

        // A switch, key or pickup trigger spends its target on the object it waits for; alone it has nothing to fire, and the compilers leave it out.
        MoveableInstance? device = chain.WaitsForObject ? setup.Target as MoveableInstance : null;
        IReadOnlyList<TriggerInstance> actions = [.. chain.Actions];
        RoomCell? place = null;

        if (sector.WallPortal is null && !sector.IsFullWall)
        {
            var cell = new RoomCell(room, x, z);

            if (_space.Settle(cell) == cell)
                place = cell;
        }

        var spot = new Spot(new VectorInt2(x, z), place, setup, device, actions);
        _spots.Add(spot);

        foreach (TriggerInstance trigger in chain.Triggers)
        {
            if (!_spotsOfTrigger.TryGetValue(trigger, out List<Spot>? spots))
                _spotsOfTrigger[trigger] = spots = [];

            spots.Add(spot);
        }

        if (device is not null)
        {
            if (!_spotsOfDevice.TryGetValue(device, out List<Spot>? spots))
                _spotsOfDevice[device] = spots = [];

            spots.Add(spot);
        }
    }

    private PlayRole RoleOf(MoveableInstance moveable)
    {
        uint id = moveable.WadObjectId.TypeId;

        if (!_roles.TryGetValue(id, out PlayRole role))
            _roles[id] = role = PlayRoles.Of(_game, id);

        return role;
    }

    // The place of an object: where Lara stands or swims at its sector, in its room; none in a wall.
    private RoomCell? PlaceOf(PositionBasedObjectInstance instance)
    {
        if (instance.Room is not { } room)
            return null;

        VectorInt2 sector = instance.SectorPosition;

        return _space.CellOf(room, sector.X, sector.Y) is { } cell ? _space.Settle(cell) : null;
    }

    // The place where Lara starts, in the version of her room that the check reads.
    private RoomCell? StartOf(MoveableInstance lara)
    {
        if (lara.Room is not { } room)
            return null;

        VectorInt2 sector = lara.SectorPosition;

        return _space.CellOf(_space.VersionOf(room), sector.X, sector.Y) is { } cell ? _space.Settle(cell) : null;
    }

    private PlayabilityReport Report(MoveableInstance? lara, RoomCell? start, int step)
    {
        List<ItemReach> items = [.. _items.Values.Select(static item => item.ToReach())];
        List<LockReach> locks = [.. LocksOf(items)];

        return new PlayabilityReport(
            lara,
            start,
            _rules.Profile,
            _places,
            _reached,
            [.. RoomsOf(_places, start)],
            items,
            [.. _doors.Values.Select(DoorOf)],
            locks,
            [.. TriggersAiming(TriggerTargetType.Secret)],
            [.. TriggersAiming(TriggerTargetType.FinishLevel)],
            [.. Shortages(locks, items)],
            start is null ? 0 : step,
            _exhausted,
            [.. UnfollowedWays.Of(_space, _reached.Keys, _assumptions.Links)]);
    }

    private IEnumerable<RoomCell> AllPlaces()
    {
        foreach (Room room in _space.Rooms)
        {
            for (int x = 0; x < room.NumXSectors; x++)
            {
                for (int z = 0; z < room.NumZSectors; z++)
                {
                    Sector sector = room.Sectors[x, z];

                    if (sector.WallPortal is not null || sector.IsFullWall)
                        continue;

                    var cell = new RoomCell(room, x, z);

                    if (_space.Settle(cell) == cell)
                        yield return cell;
                }
            }
        }
    }

    private IEnumerable<RoomReach> RoomsOf(List<RoomCell> places, RoomCell? start)
    {
        HashSet<Room> joined = start is { } from ? RoomConnections.JoinedTo(from.Room, passableOnly: true) : [];

        foreach (IGrouping<Room, RoomCell> room in places.GroupBy(static place => place.Room))
        {
            int[] steps = [.. room.Where(_reached.ContainsKey).Select(place => _reached[place])];

            yield return new RoomReach(room.Key, room.Count(), steps.Length, steps.Length > 0 ? steps.Min() : null, joined.Contains(room.Key));
        }
    }

    private DoorReach DoorOf(DoorState door)
    {
        List<OpenerReach> openers = [.. OpenersNaming(door.Door)];

        if (door.Missing)
            return new DoorReach(door.Door, door.Role, false, openers, null, PlayProblem.Missing, null);

        if (door.OpenedAt is not null)
            return new DoorReach(door.Door, door.Role, door.StartsOpen, openers, door.OpenedAt, PlayProblem.None, null, door.ScriptedIn, door.IsAssumed);

        if (openers.Count == 0)
            return new DoorReach(door.Door, door.Role, false, openers, null, PlayProblem.NoTrigger, null, Mentions: [.. TriggersNaming(door.Door, static (_, _) => true)]);

        if (_exhausted)
            return new DoorReach(door.Door, door.Role, false, openers, null, PlayProblem.NotJudged, null);

        if (openers.Any(static opener => opener.FiredAt is not null))
            return new DoorReach(door.Door, door.Role, false, openers, null, PlayProblem.CodeBitsMissing, null);

        if (openers.Any(opener => opener.ReachedSectors > 0 && opener.Device is { } device && IsMissing(device)))
            return new DoorReach(door.Door, door.Role, false, openers, null, PlayProblem.DeviceMissing, null);

        // A trigger that Lara reaches but that does not fire waits for a key or puzzle item that she lacks.
        OpenerReach? waiting = openers.FirstOrDefault(static opener => opener.ReachedSectors > 0 && opener.Type == TriggerType.Key);

        if (waiting?.Device is { } hole && QuestItem.Of(_game, hole.WadObjectId.TypeId) is { Role: QuestRole.Hole } quest)
        {
            bool placed = CountOf(quest.Taken, _items.Values.Where(static item => !item.Missing).Select(static item => item.Quest)) > 0;

            return new DoorReach(door.Door, door.Role, false, openers, null, placed ? PlayProblem.ItemNotReached : PlayProblem.ItemMissing, quest.Taken);
        }

        return new DoorReach(door.Door, door.Role, false, openers, null, PlayProblem.TriggerNotReached, null);
    }

    // The triggers that name an object and can open it, each with the sectors where it fires; anti triggers and dummies close or do nothing, so they are left out, and a condition only
    // tests what it names.
    private IEnumerable<OpenerReach> OpenersNaming(MoveableInstance target)
    {
        return TriggersNaming(target, static (naming, spot) => naming switch
        {
            TriggerNaming.Triggers => OpensThings(spot),
            TriggerNaming.ActsOn => ActsOnThings(spot),
            _ => false
        });
    }

    private IEnumerable<OpenerReach> TriggersNaming(MoveableInstance target, Func<TriggerNaming, Spot, bool> acts)
    {
        foreach ((TriggerInstance trigger, List<Spot> spots) in _spotsOfTrigger)
        {
            TriggerNaming naming = trigger.NamingOf(target);

            if (naming == TriggerNaming.None)
                continue;

            Spot[] acting = [.. spots.Where(spot => spot.Actions.Contains(trigger) && acts(naming, spot))];

            if (acting.Length > 0)
                yield return Opener(trigger, acting) with { IsAssumed = naming == TriggerNaming.ActsOn };
        }
    }

    private OpenerReach Opener(TriggerInstance trigger, IReadOnlyList<Spot> spots)
    {
        int?[] fired = [.. spots.Select(static spot => spot.FiredAt).Where(static at => at is not null)];

        return new OpenerReach(
            trigger,
            spots[0].Type,
            spots[0].Device,
            spots.Count,
            spots.Count(spot => spot.Place is { } place && _reached.ContainsKey(place)),
            fired.Length > 0 ? fired.Min() : null);
    }

    private IEnumerable<LockReach> LocksOf(List<ItemReach> items)
    {
        foreach (Room room in _space.Rooms)
        {
            foreach (MoveableInstance hole in room.Objects.OfType<MoveableInstance>())
            {
                PlayRole role = RoleOf(hole);

                if (role is PlayRole.KeyHole or PlayRole.PuzzleHole)
                    yield return LockOf(hole, role, items);
            }
        }
    }

    private LockReach LockOf(MoveableInstance hole, PlayRole role, List<ItemReach> items)
    {
        QuestItem? takes = QuestItem.Of(_game, hole.WadObjectId.TypeId) is { Role: QuestRole.Hole } quest ? quest.Taken : null;
        List<Spot> spots = _spotsOfDevice.GetValueOrDefault(hole) ?? [];

        // The key triggers of the hole: its sectors, grouped by the trigger that sets them up and names the hole.
        List<OpenerReach> openers = [.. spots.GroupBy(static spot => spot.Setup).Select(group => Opener(group.Key, [.. group]))];

        List<ItemReach> taken = takes is null ? [] : [.. items.Where(item => !item.Missing && item.Quest is { } held && held.Taken == takes)];
        int?[] fired = [.. openers.Select(static opener => opener.FiredAt).Where(static at => at is not null)];
        int? usedAt = fired.Length > 0 ? fired.Min() : null;

        PlayProblem problem;

        // A hole that the catalogs pair with no item fires once Lara gets to its trigger, which says nothing about whether she holds what it takes.
        if (IsMissing(hole))
            problem = PlayProblem.Missing;
        else if (openers.Count == 0)
            problem = PlayProblem.NoTrigger;
        else if (takes is null && usedAt is not null)
            problem = PlayProblem.NotJudged;
        else if (usedAt is not null)
            problem = PlayProblem.None;
        else if (takes is not null && CountOf(takes, taken.Select(static item => item.Quest)) == 0)
            problem = PlayProblem.ItemMissing;
        else if (_exhausted)
            problem = PlayProblem.NotJudged;
        else if (openers.All(static opener => opener.ReachedSectors == 0))
            problem = PlayProblem.TriggerNotReached;
        else
            problem = PlayProblem.ItemNotReached;

        return new LockReach(hole, role, takes, openers, usedAt, problem, taken);
    }

    private IEnumerable<TriggerReach> TriggersAiming(TriggerTargetType targetType)
    {
        foreach ((TriggerInstance trigger, List<Spot> spots) in _spotsOfTrigger)
        {
            if (trigger.TargetType != targetType)
                continue;

            Spot[] acting = [.. spots.Where(spot => spot.Actions.Contains(trigger))];

            if (acting.Length == 0)
                continue;

            Spot? first = acting.Where(static spot => spot.FiredAt is not null).MinBy(static spot => spot.FiredAt);
            int? number = targetType == TriggerTargetType.Secret && trigger.Target is TriggerParameterUshort secret ? secret.Key : null;

            yield return new TriggerReach(trigger, number, first?.FiredAt, (first ?? acting[0]).Sector);
        }
    }

    // The items that more holes with key triggers take than the level has: a hole spends the item it takes.
    private static IEnumerable<ItemShortage> Shortages(List<LockReach> locks, List<ItemReach> items)
    {
        foreach (IGrouping<QuestItem, LockReach> holes in locks.Where(static hole => hole.Problem != PlayProblem.Missing && hole.Takes is not null && hole.Openers.Count > 0).GroupBy(static hole => hole.Takes!))
        {
            QuestItem item = holes.Key;
            int count = CountOf(item, items.Where(static reach => !reach.Missing).Select(static reach => reach.Quest));
            int needed = holes.Count();

            if (count > 0 && count < needed)
                yield return new ItemShortage(item, needed, count, holes.First().Hole);
        }
    }

    // The number of an item that the level has: those placed, and those that two pieces make.
    private static int CountOf(QuestItem item, IEnumerable<QuestItem?> quests)
    {
        QuestItem?[] all = [.. quests];
        int whole = all.Count(quest => quest == item);
        int first = all.Count(quest => quest == item with { Role = QuestRole.Piece, Piece = 1 });
        int second = all.Count(quest => quest == item with { Role = QuestRole.Piece, Piece = 2 });

        return whole + Math.Min(first, second);
    }

    // A sector with triggers: the trigger that sets it up, the object it waits for, and the triggers that it fires.
    private sealed class Spot(VectorInt2 sector, RoomCell? place, TriggerInstance setup, MoveableInstance? device, IReadOnlyList<TriggerInstance> actions)
    {
        public VectorInt2 Sector { get; } = sector;

        public RoomCell? Place { get; } = place;

        public TriggerInstance Setup { get; } = setup;

        public TriggerType Type
            => Setup.TriggerType;

        public MoveableInstance? Device { get; } = device;

        public IReadOnlyList<TriggerInstance> Actions { get; } = actions;

        public int? FiredAt { get; set; }
    }

    private sealed class DoorState(MoveableInstance door, PlayRole role, bool startsOpen, byte bits, bool missing)
    {
        public MoveableInstance Door { get; } = door;

        public PlayRole Role { get; } = role;

        public bool StartsOpen { get; } = startsOpen;

        public bool Missing { get; } = missing;

        public byte Bits { get; set; } = bits;

        public int? OpenedAt { get; set; }

        // Whether only a TRNG trigger opened it, of which the check does not know what it does.
        public bool IsAssumed { get; set; }

        // What names the door, when no trigger opens it.
        public FindingText? ScriptedIn { get; set; }

        public HashSet<RoomCell> Waiting { get; } = [];
    }

    private sealed class ItemState(MoveableInstance item, PlayRole role, QuestItem? quest, RoomCell? place, bool visible, bool missing)
    {
        public bool Missing { get; } = missing;

        public bool StartsHidden { get; } = !visible;

        public QuestItem? Quest { get; } = quest;

        public RoomCell? Place { get; } = place;

        public bool Visible { get; set; } = visible;

        public int? ReachedAt { get; set; }

        public ItemReach ToReach()
            => new(item, role, Quest, Place, StartsHidden, ReachedAt, Missing);
    }
}
