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
/// room, and its triggers and objects, are not followed. Bridges, trapdoors, drawbridges and floors that break are floors over their
/// sectors (<see cref="LevelSpace.Lay"/>): a trapdoor and a drawbridge open as a door does, by their code bits, and what a trigger does with them is not told in the report. Lara fires the triggers of a sector
/// from a bridge over it too. She swings along monkey swings, jumps to ropes and poles and off them again, and walks over tight ropes (<see cref="PlayPlan"/>). Pushable blocks and other moveables that change where Lara can go are not followed, nor are volumes, event sets and scripts that open doors; but a door that no
/// trigger opens and a script or an event set does (<see cref="ScriptedNames"/>) is taken as open, so that what lies behind it is still judged. A key is
/// taken as kept after use; <see cref="PlayabilityReport.Shortages"/> tells where holes take more items than the level has.
/// </para>
/// </remarks>
public sealed class PlayabilityAnalysis
{
    /// <summary>The number of places the check reaches at most by default: more than the places of a large level, so a check of the editor thread ends in a few seconds.</summary>
    public const int DefaultMaxPlaces = 100_000;

    private readonly Level _level;
    private readonly TRVersion.Game _game;
    private readonly MovementProfile _profile;
    private readonly int _maxPlaces;
    private readonly PlayabilityAssumptions _assumptions;
    private readonly PlayPlan _plan;

    private readonly Dictionary<uint, (PlayRole Role, string SlotName, DeckKind? Deck)> _roles = [];
    private readonly List<Spot> _spots = [];
    private readonly Dictionary<TriggerInstance, List<Spot>> _spotsOfTrigger = new(ReferenceEqualityComparer.Instance);
    private readonly Dictionary<MoveableInstance, List<Spot>> _spotsOfDevice = new(ReferenceEqualityComparer.Instance);
    private readonly Dictionary<MoveableInstance, PlayDoor> _doors = new(ReferenceEqualityComparer.Instance);
    private readonly Dictionary<MoveableInstance, ItemState> _items = new(ReferenceEqualityComparer.Instance);
    private readonly Dictionary<QuestItem, int> _held = [];

    private PlayabilityAnalysis(Level level, PlayabilityAssumptions assumptions, int maxPlaces)
    {
        _level = level;
        _game = level.Settings.GameVersion;
        _profile = MovementProfile.Of(level.Settings);
        _maxPlaces = maxPlaces;
        _assumptions = assumptions;
        _plan = MakePlan(assumptions.FlipMapsOn);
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
        ReadTriggers();
        OpenScriptedDoors();

        MoveableInstance? lara = LaraStart.Of(_level);
        RoomCell? start = lara is null ? null : _plan.PlaceOf(lara);
        int step = 0;

        if (start is { } from)
        {
            _plan.Reach(from, 0);

            while (true)
            {
                _plan.Flood(step);

                // What Lara reached before the limit still fires, so the report judges it; what she did not reach is not judged.
                if (!Settle(step) || _plan.IsExhausted || !_plan.HasMore)
                    break;

                step++;
            }
        }

        return Report(lara, start, step);
    }

    // The level with a set of flip maps on: its bridges and trapdoors lie in the space, and its doors stand in their doorways.
    private PlayPlan MakePlan(IReadOnlySet<int> flipMapsOn)
    {
        var space = new LevelSpace(_level, flipMapsOn);
        MoveableInstance[] moveables = [.. space.Rooms.SelectMany(static room => room.Objects.OfType<MoveableInstance>())];

        foreach (MoveableInstance moveable in moveables)
            LayDecks(space, moveable);

        var plan = new PlayPlan(space, _profile, _assumptions.Links, _maxPlaces);

        plan.AddWays([.. moveables.Where(moveable => !IsMissing(moveable)).Select(moveable => (moveable, RoleOf(moveable).SlotName))]);

        foreach (MoveableInstance moveable in moveables)
            ReadObject(plan, moveable);

        return plan;
    }

    // Picks up the items and fires the triggers that Lara reaches by a step, over and over, since a trigger can show an item and an item can let a key trigger fire. Answers whether a
    // door opened, which lets her go on through it in the next step: the places behind it count from then on, so what lies on them waits for that step too.
    private bool Settle(int step)
    {
        bool opened = false;
        bool changed;

        do
        {
            changed = false;

            foreach (ItemState item in _items.Values)
            {
                if (item.ReachedAt is null && !item.Missing && item.Visible && item.Place is { } place && _plan.IsReached(place, step))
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

    private bool CanFire(Spot spot, int step)
    {
        if (spot.Place is not { } place || !SetsOff(spot, place, step))
            return false;

        if (!(OpensThings(spot) || ActsOnThings(spot)) || (spot.Device is { } device && IsMissing(device)))
            return false;

        if (spot.Type == TriggerType.Key && spot.Device is { } hole && QuestItem.Of(_game, hole.WadObjectId.TypeId) is { Role: QuestRole.Hole } quest)
            return Holds(quest.Taken);

        return true;
    }

    // Whether Lara was where the trigger of a sector needs her. A pad wants her on the floor, and the triggers of a swing and a tight rope want her there (M_TestSectorTrigger of TRX); any other one takes her
    // hanging over the sector too.
    private bool SetsOff(Spot spot, RoomCell place, int step = int.MaxValue) => spot.Type switch
    {
        TriggerType.Monkey or TriggerType.TightRope => _plan.IsPassed(place, step),
        TriggerType.Pad or TriggerType.Antipad => _plan.IsOver(place, step),
        _ => _plan.IsOver(place, step) || _plan.IsPassed(place, step)
    };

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
            foreach (PlayDoor door in Named(spot, TriggerNaming.Triggers))
            {
                door.Bits |= (byte)(spot.Setup.CodeBits & PlayDoor.AllCodeBits);

                if (door.Bits == PlayDoor.AllCodeBits)
                    opened |= Open(door, step);
            }
        }

        foreach (PlayDoor door in Named(spot, TriggerNaming.ActsOn))
        {
            door.IsAssumed |= door.OpenedAt is null;
            opened |= Open(door, step);
        }

        return opened;
    }

    // The doors of the game that the actions of a sector name in one way; the items that they name so are shown.
    private List<PlayDoor> Named(Spot spot, TriggerNaming naming)
    {
        var doors = new List<PlayDoor>();

        foreach (TriggerInstance action in spot.Actions)
        {
            foreach (MoveableInstance target in action.NamedMoveables().Where(target => action.NamingOf(target) == naming))
            {
                if (_items.TryGetValue(target, out ItemState? item))
                    item.Visible = true;

                if (_doors.TryGetValue(target, out PlayDoor? door) && !door.Missing)
                    doors.Add(door);
            }
        }

        return doors;
    }

    // Opens a door for the next step, in which Lara goes on from the places around it. Answers whether it was shut.
    private bool Open(PlayDoor door, int step)
    {
        if (door.OpenedAt is not null)
            return false;

        door.Open(step + 1);
        _plan.Revisit(door);

        return true;
    }

    private void LayDecks(LevelSpace space, MoveableInstance moveable)
    {
        (_, string slotName, DeckKind? deckKind) = RoleOf(moveable);

        if (deckKind is not { } kind || IsMissing(moveable))
            return;

        // Nothing opens a bridge, and Lara gets through a floor that breaks once she has been on it.
        PlayDoor? trapdoor = kind is DeckKind.Bridge or DeckKind.Breaking ? null : TrapdoorOf(moveable, kind);

        foreach (Deck deck in DeckObjects.Lay(space, moveable, kind, slotName))
        {
            deck.CanPass = kind == DeckKind.Breaking;
            trapdoor?.Add(deck, isDrawbridge: kind == DeckKind.Drawbridge);
        }
    }

    private PlayDoor TrapdoorOf(MoveableInstance moveable, DeckKind kind)
    {
        if (_doors.TryGetValue(moveable, out PlayDoor? known))
            return known;

        var trapdoor = new PlayDoor(moveable, PlayRole.None, missing: false);

        if (trapdoor.StartsOpen || kind == DeckKind.OwnTrapdoor || _assumptions.OpenDoors.Contains(moveable))
            trapdoor.Open(0);

        _doors[moveable] = trapdoor;
        return trapdoor;
    }

    private void ReadObject(PlayPlan plan, MoveableInstance moveable)
    {
        PlayRole role = RoleOf(moveable).Role;

        switch (role)
        {
            case PlayRole.Pickup or PlayRole.KeyItem or PlayRole.PuzzleItem:
                _items[moveable] = new ItemState(moveable, role, QuestItem.Of(_game, moveable.WadObjectId.TypeId), plan.PlaceOf(moveable), !moveable.Invisible, IsMissing(moveable));
                break;

            case PlayRole.Door or PlayRole.InteractiveDoor:
                AddDoor(plan, moveable, role);
                break;
        }
    }

    private void AddDoor(PlayPlan plan, MoveableInstance moveable, PlayRole role)
    {
        var door = new PlayDoor(moveable, role, IsMissing(moveable));
        _doors[moveable] = door;

        // The game does not have the door, so nothing stands in the doorway.
        if (door.Missing)
            return;

        // A door that starts open, that Lara opens herself, or that the caller says is open, never stands in her way.
        if (door.StartsOpen || role == PlayRole.InteractiveDoor || _assumptions.OpenDoors.Contains(moveable))
            door.Open(0);
        else
            plan.Shut(door);
    }

    private void ReadTriggers()
    {
        foreach (Room room in _plan.Space.Rooms)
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
        PlayDoor[] unnamed = [.. _doors.Values.Where(door => !door.Missing && door.OpenedAt is null && !string.IsNullOrEmpty(door.Door.LuaName) && !OpenersNaming(door.Door).Any())];

        if (unnamed.Length == 0)
            return;

        var names = new ScriptedNames(_level.Settings);

        foreach (PlayDoor door in unnamed)
        {
            door.ScriptedIn = names.PlaceOf(door.Door.LuaName);

            if (door.ScriptedIn is not null)
                door.Open(0);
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
        var spot = new Spot(new VectorInt2(x, z), _plan.TriggerPlaceOf(new RoomSector(room, x, z)), setup, device, actions);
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

    private (PlayRole Role, string SlotName, DeckKind? Deck) RoleOf(MoveableInstance moveable)
    {
        uint id = moveable.WadObjectId.TypeId;

        if (!_roles.TryGetValue(id, out (PlayRole, string, DeckKind?) role))
        {
            string slotName = PlayRoles.SlotName(_game, id);
            _roles[id] = role = (PlayRoles.Of(_game, id), slotName, DeckObjects.KindOf(slotName));
        }

        return role;
    }

    private PlayabilityReport Report(MoveableInstance? lara, RoomCell? start, int step)
    {
        List<ItemReach> items = [.. _items.Values.Select(static item => item.ToReach())];
        List<LockReach> locks = [.. LocksOf(items)];

        return new PlayabilityReport(
            lara,
            start,
            _profile,
            _plan.Places,
            _plan.Reached,
            [.. RoomsOf(start)],
            items,
            [.. _doors.Values.Where(static door => door.Role != PlayRole.None).Select(DoorOf)],
            locks,
            [.. TriggersAiming(TriggerTargetType.Secret)],
            [.. TriggersAiming(TriggerTargetType.FinishLevel)],
            [.. Shortages(locks, items)],
            start is null ? 0 : step,
            _plan.IsExhausted);
    }

    private IEnumerable<RoomReach> RoomsOf(RoomCell? start)
    {
        HashSet<Room> joined = start is { } from ? RoomConnections.JoinedTo(from.Room, passableOnly: true) : [];

        foreach (IGrouping<Room, RoomCell> room in _plan.Places.GroupBy(static place => place.Room))
        {
            int[] steps = [.. room.Where(_plan.Reached.ContainsKey).Select(place => _plan.Reached[place])];

            yield return new RoomReach(room.Key, room.Count(), steps.Length, steps.Length > 0 ? steps.Min() : null, joined.Contains(room.Key));
        }
    }

    private DoorReach DoorOf(PlayDoor door)
    {
        List<OpenerReach> openers = [.. OpenersNaming(door.Door)];

        if (door.Missing)
            return new DoorReach(door.Door, door.Role, false, openers, null, PlayProblem.Missing, null);

        if (door.OpenedAt is not null)
            return new DoorReach(door.Door, door.Role, door.StartsOpen, openers, door.OpenedAt, PlayProblem.None, null, door.ScriptedIn, door.IsAssumed);

        if (openers.Count == 0)
            return new DoorReach(door.Door, door.Role, false, openers, null, PlayProblem.NoTrigger, null, Mentions: [.. TriggersNaming(door.Door, static (_, _) => true)]);

        if (_plan.IsExhausted)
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
            spots.Count(spot => spot.Place is { } place && SetsOff(spot, place)),
            fired.Length > 0 ? fired.Min() : null);
    }

    private IEnumerable<LockReach> LocksOf(List<ItemReach> items)
    {
        foreach (Room room in _plan.Space.Rooms)
        {
            foreach (MoveableInstance hole in room.Objects.OfType<MoveableInstance>())
            {
                PlayRole role = RoleOf(hole).Role;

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
        else if (_plan.IsExhausted)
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
