#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using TombLib.LevelData.Analysis.Spatial;
using TombLib.LevelData.SectorEnums;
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
/// trigger, a pad and the triggers of a stance fire when she gets there; anti triggers and dummies open nothing. An object sets off a heavy trigger, such as an enemy, a pushed
/// block or a static that breaks, and the check does not follow these. So the check first takes such a trigger as fired where Lara gets to it, and in the second run (below) as fired wherever she is. In the second run
/// she also sets off a plain trigger that she can jump over, and the beetle one on its way. The code bits of a sector are those of the trigger that sets it up, too.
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
/// The check starts with every flip map off, or with those on that the caller names (<see cref="PlayabilityAssumptions"/>). Where Lara sets off a trigger that turns a flip map (<see cref="FlipGroups"/>), she goes on from
/// there in the level with the other version of its rooms, a plan of its own (<see cref="PlayPlan"/>), and back again where a trigger turns it back. Doors that are open and items that she holds stay so in all of them, so
/// the check tells whether there is an order in which the level works, not whether the wrong order shuts her in. The objects of a base room are there in both versions. Bridges, trapdoors, drawbridges and floors that break are floors over their
/// sectors (<see cref="LevelSpace.Lay"/>): a trapdoor and a drawbridge open as a door does, by their code bits, and what a trigger does with them is not told in the report. Lara fires the triggers of a sector
/// from a bridge over it too. She swings along monkey swings, jumps to ropes and poles and off them again, and walks over tight ropes (<see cref="PlayPlan"/>). Pushable blocks and other moveables that change where Lara can go are not followed, nor are volumes, event sets and scripts that open doors; but a door that no
/// trigger opens and a script or an event set does (<see cref="ScriptedNames"/>) is taken as open, so that what lies behind it is still judged. A second run can take all of that as working (<see cref="LevelDoubts"/>),
/// and after that the holes whose item the level does not have as used, since Lara may get such an item in another way. A key is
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
    private readonly List<PlayPlan> _plans = [];

    // The same plans for another thread, which asks how far the check is.
    private volatile PlayPlan[] _countedPlans = [];
    private readonly FlipGroups _flips;
    private readonly CancellationToken _cancellation;
    private StepMemory? _memory;
    private int _step;
    private bool _leftFlipMapsOut;

    // What the check cannot judge, once the second run takes it as working.
    private LevelDoubts? _doubts;

    // Whether Lara has the items that the level does not have, from another level or by a way that the check does not know.
    private bool _hasMissingItems;

    private readonly Dictionary<uint, (PlayRole Role, string SlotName, DeckKind? Deck)> _roles = [];
    private readonly List<Spot> _spots = [];
    private readonly Dictionary<TriggerInstance, List<Spot>> _spotsOfTrigger = new(ReferenceEqualityComparer.Instance);
    private readonly Dictionary<MoveableInstance, List<Spot>> _spotsOfDevice = new(ReferenceEqualityComparer.Instance);
    private readonly Dictionary<MoveableInstance, PlayDoor> _doors = new(ReferenceEqualityComparer.Instance);
    private readonly Dictionary<MoveableInstance, ItemState> _items = new(ReferenceEqualityComparer.Instance);
    private readonly Dictionary<QuestItem, int> _held = [];
    private readonly Dictionary<(PlayPlan From, PlayPlan To), int> _wentOnAt = [];

    // The triggers for a flip map that kills Lara where she stands on them.
    private readonly HashSet<Spot> _deadly = [];
    private readonly HashSet<MoveableInstance> _moveables = new(ReferenceEqualityComparer.Instance);
    private IReadOnlyDictionary<RoomCell, int> _reached = new Dictionary<RoomCell, int>();

    /// <summary>Initializes a new instance of the <see cref="PlayabilityAnalysis"/> class, which <see cref="Play"/> starts.</summary>
    /// <param name="level">The level.</param>
    /// <param name="assumptions">The ways, the open doors and the flip maps that the check takes for granted.</param>
    /// <param name="maxPlaces">The number of places the check reaches at most.</param>
    /// <param name="cancellation">Stops the check.</param>
    internal PlayabilityAnalysis(Level level, PlayabilityAssumptions assumptions, int maxPlaces, CancellationToken cancellation = default)
    {
        _level = level;
        _game = level.Settings.GameVersion;
        _profile = MovementProfile.Of(level.Settings);
        _maxPlaces = maxPlaces;
        _assumptions = assumptions;
        _flips = new FlipGroups(level, assumptions.FlipMapsOn);
        _cancellation = cancellation;
    }

    // The most sets of flip maps that the check looks at: four of them that Lara turns one by one, in every combination.
    private const int MaxPlans = 16;

    /// <summary>Gets how many places Lara has reached so far, in all sets of flip maps. Another thread may ask while the check runs.</summary>
    internal int PlacesReached
        => _countedPlans.Sum(static plan => plan.Reached.Count);

    // The plan that Lara starts in.
    private PlayPlan Start => _plans[0];

    private bool IsExhausted
        => _plans.Any(static plan => plan.IsExhausted);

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

    /// <summary>Plays the level through once by the ways that the check knows.</summary>
    /// <exception cref="OperationCanceledException">The check was cancelled.</exception>
    /// <returns>The report.</returns>
    internal PlayabilityReport Play()
    {
        ReadTriggers();
        AddPlan(_assumptions.FlipMapsOn);
        OpenScriptedDoors();

        if (LaraPlace is { } start)
        {
            Start.Reach(start, 0);
            GoThrough();
        }

        return Report();
    }

    /// <summary>
    /// The second run: goes on from where <see cref="Play"/> ended, with what the check cannot judge taken as working. It only adds to what Lara gets to, so nothing has to be played again. The places of the first
    /// report grow with it.
    /// </summary>
    /// <param name="doubts">What the check cannot judge.</param>
    /// <exception cref="OperationCanceledException">The check was cancelled.</exception>
    /// <returns>The report.</returns>
    internal PlayabilityReport PlayOn(LevelDoubts doubts)
    {
        _doubts = doubts;

        if (LaraPlace is not null)
        {
            TakeScriptsAsWorking(doubts);
            _step++;

            foreach (PlayPlan plan in _plans)
                plan.Follow(doubts, _step);

            if (doubts.ReachEverything)
                Start.ReachAll(_step);

            GoThrough();
        }

        return Report();
    }

    // The place where Lara starts.
    private RoomCell? LaraPlace
        => LaraStart.Of(_level) is { } lara ? Start.PlaceOf(lara) : null;

    // Follows every way step by step, until nothing more opens.
    private void GoThrough()
    {
        while (true)
        {
            foreach (PlayPlan plan in _plans)
                plan.Flood(_step, _cancellation);

            // What Lara reached before the limit still fires, so the report judges it; what she did not reach is not judged.
            bool goesOn = Settle(_step);
            goesOn |= Flip(_step) | TakeOtherFlipMaps(_step);

            if (IsExhausted || (!goesOn || !_plans.Any(static plan => plan.HasMore)) && !TakeMissingItems())
                return;

            _step++;
        }
    }

    // With more sets of flip maps than the check looks at, she may get everywhere in the second run. Answers whether that led anywhere new.
    private bool TakeOtherFlipMaps(int step)
    {
        if (_doubts is null || !_leftFlipMapsOut || Start.Reached.Count >= Start.Places.Count)
            return false;

        Start.ReachAll(step + 1);
        return true;
    }

    // In the second run Lara gets the items that the level does not have, once nothing else leads her on, so that it shows which doors open without them. Answers whether that lets her use a hole.
    private bool TakeMissingItems()
    {
        if (_doubts is null || _hasMissingItems)
            return false;

        _hasMissingItems = true;

        return _spots.Any(spot => WaitsForMissingItem(spot) && SetsOff(spot));
    }

    // The level with a set of flip maps on: its bridges and trapdoors lie in the space, and its doors stand in their doorways.
    private PlayPlan AddPlan(IReadOnlySet<int> flipMapsOn)
    {
        _cancellation.ThrowIfCancellationRequested();
        var space = new LevelSpace(_level, flipMapsOn);

        // The objects of a base room stay when it turns.
        MoveableInstance[] moveables = [.. space.Rooms.SelectMany(static room => new[] { LevelSpace.BaseOf(room), room }.Distinct()).SelectMany(static room => room.Objects.OfType<MoveableInstance>())];

        foreach (MoveableInstance moveable in moveables)
            LayDecks(space, moveable);

        var plan = new PlayPlan(space, _profile, _assumptions.Links, _maxPlaces);
        _plans.Add(plan);
        _countedPlans = [.. _plans];

        if (_doubts is not null)
            plan.Follow(_doubts, _step);

        if (_flips.Changing.Count > 0)
            plan.Memory = _memory ??= new StepMemory(space, _flips.Changing, plan.FarthestStep);

        _moveables.UnionWith(moveables);

        plan.AddWays([.. moveables.Where(moveable => !IsMissing(moveable)).Select(moveable => (moveable, RoleOf(moveable).SlotName))]);

        foreach (MoveableInstance moveable in moveables)
            ReadObject(plan, moveable);

        foreach (Spot spot in _spots)
        {
            if (space.VersionOf(spot.Sector.Room) == spot.Sector.Room && plan.TriggerPlaceOf(spot.Sector) is { } place)
                spot.Places.Add((plan, place));
        }

        return plan;
    }

    // Turns the flip maps whose triggers Lara set off by a step: she goes on from where she was at the trigger, in the level with the other versions of the rooms. Answers whether that led anywhere new.
    private bool Flip(int step)
    {
        bool led = false;
        int bitsBefore;

        do
        {
            bitsBefore = _flips.BitsSet;

            foreach (Spot spot in _spots.Where(static spot => spot.Type != TriggerType.Dummy && spot.Actions.Any(static action => action.NamesFlipMap())))
            {
                _cancellation.ThrowIfCancellationRequested();

                if (!DeviceWorks(spot))
                    continue;

                foreach ((PlayPlan plan, RoomCell place) in spot.Places.Where(at => SetsOff(at.Plan, spot.Type, at.Place, step)).ToArray())
                {
                    foreach (TriggerInstance action in spot.Actions)
                    {
                        if (_flips.After(action, spot.Setup, plan.Flips) is { } flips && PlanWith(flips) is { } target)
                            led |= GoOn(plan, target, spot, place, step);
                    }
                }
            }
        }
        while (_flips.BitsSet != bitsBefore);

        return led | (_doubts is { TurnsFlipMaps: true } && FlipAnywhere(step));
    }

    // Lets Lara go on in another plan from a trigger that she set off, from the floor and from what she hung on over it. Answers whether that led anywhere new.
    private bool GoOn(PlayPlan plan, PlayPlan target, Spot spot, RoomCell place, int step)
    {
        TriggerType type = spot.Type;

        // An object sets it off, or she does it in a jump, and she can be anywhere then.
        if (TriggerInstance.IsHeavy(type) || _doubts is not null && IsSetOffOnlyFromElsewhere(spot, plan, place, step))
            return GoOnFromAnywhere(plan, target, step);

        bool led = false;

        if (Stands(plan, type, place, step))
        {
            foreach (RoomCell from in plan.StoodOver(place))
                led |= target.Arrive(from, step + 1);
        }

        if (Hangs(plan, type, place, step))
            led |= target.ArriveHanging(plan, place, step + 1);

        // Only a jump over the trigger saves her, which the second run takes from here.
        if (!target.Holds(place) && _deadly.Add(spot))
            led |= GoOn(plan, target, spot, place, step);

        return led;
    }

    // Turns every flip map wherever Lara is, for what turns them without a trigger.
    private bool FlipAnywhere(int step)
    {
        bool led = false;

        foreach (PlayPlan plan in _plans.ToArray())
        {
            foreach (int group in _flips.Changing)
            {
                if ((_flips.With(plan.Flips, group, isOn: true) ?? _flips.With(plan.Flips, group, isOn: false)) is not { } flips || PlanWith(flips) is not { } target)
                    continue;

                _cancellation.ThrowIfCancellationRequested();
                led |= GoOnFromAnywhere(plan, target, step);
            }
        }

        return led;
    }

    // Lets Lara go on in another plan from wherever she can be, once in each step. Answers whether that led anywhere new.
    private bool GoOnFromAnywhere(PlayPlan plan, PlayPlan target, int step)
    {
        int before = _wentOnAt.GetValueOrDefault((plan, target), -1);

        if (before == step)
            return false;

        _wentOnAt[(plan, target)] = step;
        bool led = false;

        // Those of the steps before went on already.
        foreach (RoomCell place in plan.Reached.Where(at => at.Value > before && at.Value <= step).Select(static at => at.Key))
            led |= target.Arrive(place, step + 1);

        // Not only the new ones: she can get over a sector in one way first and in another one later.
        foreach (RoomCell column in plan.Passed.Where(at => at.Value <= step).Select(static at => at.Key))
            led |= target.ArriveHanging(plan, column, step + 1);

        return led;
    }

    private PlayPlan? PlanWith(IReadOnlySet<int> flipMapsOn)
    {
        if (_plans.Find(plan => plan.Flips.SetEquals(flipMapsOn)) is { } known)
            return known;

        if (_plans.Count < MaxPlans)
            return AddPlan(flipMapsOn);

        _leftFlipMapsOut = true;
        return null;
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
                if (item.ReachedAt is null && !item.Missing && (item.ComesToLara || item.Visible && item.Places.Any(at => at.Plan.IsReached(at.Place, step))))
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
        return SetsOff(spot, step) && (OpensThings(spot) || ActsOnThings(spot)) && DeviceWorks(spot);
    }

    // Whether the object that a trigger waits for lets it fire: the game has it, and Lara holds what a hole takes.
    private bool DeviceWorks(Spot spot)
    {
        if (spot.Device is { } device && IsMissing(device))
            return false;

        return TakenBy(spot) is not { } item || Holds(item) || _hasMissingItems && !IsPlaced(item);
    }

    private bool WaitsForMissingItem(Spot spot)
        => TakenBy(spot) is { } item && !IsPlaced(item);

    // The item that the hole of a key trigger takes.
    private QuestItem? TakenBy(Spot spot)
        => spot.Type == TriggerType.Key && spot.Device is { } hole && QuestItem.Of(_game, hole.WadObjectId.TypeId) is { Role: QuestRole.Hole } quest ? quest.Taken : null;

    // Whether the level has an item, wherever it lies.
    private bool IsPlaced(QuestItem item)
        => CountOf(item, _items.Values.Where(static placed => !placed.Missing).Select(static placed => placed.Quest)) > 0;

    // Whether a trigger can have been set off by a step: by Lara where it needs her, or in the second run while she was elsewhere.
    private bool SetsOff(PlayPlan plan, TriggerType type, RoomCell place, int step)
        => IsAt(plan, type, place, step) || _doubts is not null && IsSetOffFromElsewhere(plan, type, place);

    // An object sets off a heavy trigger wherever it stands, falls or breaks, in every set of flip maps that Lara gets to. A plain one goes off under the beetle too, and under Lara in a jump.
    private static bool IsSetOffFromElsewhere(PlayPlan plan, TriggerType type, RoomCell place)
    {
        if (TriggerInstance.IsHeavy(type))
            return plan.Reached.Count > 0;

        return type is TriggerType.Trigger or TriggerType.Combat or TriggerType.Antitrigger or TriggerType.ConditionNg
            && (place.Sector.Flags.HasFlag(SectorFlags.Beetle) || plan.IsJumpedOver(place));
    }

    // Whether Lara was where the trigger of a sector needs her. A pad wants her on the floor, and the triggers of a swing and a tight rope want her there (M_TestSectorTrigger of TRX); any other one takes her
    // hanging over the sector too.
    private static bool IsAt(PlayPlan plan, TriggerType type, RoomCell place, int step)
        => Stands(plan, type, place, step) || Hangs(plan, type, place, step);

    private static bool Stands(PlayPlan plan, TriggerType type, RoomCell place, int step)
        => type is not (TriggerType.Monkey or TriggerType.TightRope) && plan.IsOver(place, step);

    private static bool Hangs(PlayPlan plan, TriggerType type, RoomCell place, int step)
        => type is not (TriggerType.Pad or TriggerType.Antipad) && plan.IsPassed(place, step);

    // A trigger that lies only in a version of its room that the check did not look at can be set off too.
    private bool SetsOff(Spot spot, int step = int.MaxValue)
        => spot.Places.Any(at => SetsOff(at.Plan, spot.Type, at.Place, step)) || _doubts is not null && _leftFlipMapsOut && spot.Places.Count == 0;

    // Whether a trigger can open a way, show an item, or be what the report asks for. What TRNG does with other things is for the doubts.
    private bool LeadsOn(Spot spot)
        => spot.Type != TriggerType.Dummy && spot.Actions.Any(action => action.NamesFlipMap() && _flips.Changing.Count > 0 || action.TargetType is TriggerTargetType.Secret or TriggerTargetType.FinishLevel
            || action.NamedMoveables().Any(target => _doors.ContainsKey(target) || _items.ContainsKey(target)));

    // Whether a trigger is set off only while Lara stands elsewhere, or else to her death.
    private bool IsSetOffOnlyFromElsewhere(Spot spot, PlayPlan plan, RoomCell place, int step = int.MaxValue)
        => (_deadly.Contains(spot) || !IsAt(plan, spot.Type, place, step)) && IsSetOffFromElsewhere(plan, spot.Type, place);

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
        bool hasMissingItem = WaitsForMissingItem(spot);

        if (OpensThings(spot))
        {
            foreach (PlayDoor door in Named(spot, TriggerNaming.Triggers))
            {
                door.NeedsMissingItem |= hasMissingItem && door.OpenedAt is null;
                door.Bits |= (byte)(spot.Setup.CodeBits & PlayDoor.AllCodeBits);

                if (door.Bits == PlayDoor.AllCodeBits)
                    opened |= Open(door, step);
            }
        }

        foreach (PlayDoor door in Named(spot, TriggerNaming.ActsOn))
        {
            door.NeedsMissingItem |= hasMissingItem && door.OpenedAt is null;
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

        foreach (PlayPlan plan in _plans)
            plan.Revisit(door);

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
                if (!_items.TryGetValue(moveable, out ItemState? item))
                    _items[moveable] = item = new ItemState(moveable, role, QuestItem.Of(_game, moveable.WadObjectId.TypeId), !moveable.Invisible, IsMissing(moveable));

                if (plan.PlaceOf(moveable) is { } place)
                    item.Places.Add((plan, place));

                break;

            case PlayRole.Door or PlayRole.InteractiveDoor:
                AddDoor(plan, moveable, role);
                break;
        }
    }

    private void AddDoor(PlayPlan plan, MoveableInstance moveable, PlayRole role)
    {
        if (!_doors.TryGetValue(moveable, out PlayDoor? door))
            _doors[moveable] = door = new PlayDoor(moveable, role, IsMissing(moveable));

        // The game does not have the door, so nothing stands in the doorway.
        if (door.Missing)
            return;

        // A door that starts open, that Lara opens herself, or that the caller says is open, never stands in her way.
        if (door.OpenedAt is not null)
            return;

        if (door.StartsOpen || role == PlayRole.InteractiveDoor || _assumptions.OpenDoors.Contains(moveable))
            door.Open(0);
        else
            plan.Shut(door);
    }

    private void ReadTriggers()
    {
        foreach (Room room in _level.ExistingRooms)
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
        PlayDoor[] unnamed = [.. _doors.Values.Where(door => !door.Missing && door.OpenedAt is null && !OpenersNaming(door.Door).Any())];

        if (unnamed.Length == 0)
            return;

        var names = new ScriptedNames(_level.Settings);

        foreach (PlayDoor door in unnamed)
        {
            door.ScriptedIn = names.PlaceOf(door.Door, _game);

            if (door.ScriptedIn is not null)
                door.Open(0);
        }
    }

    // In the second run a script opens every door that it names, and an item that something can bring to Lara is hers.
    private void TakeScriptsAsWorking(LevelDoubts doubts)
    {
        foreach (PlayDoor door in _doors.Values.Where(door => !door.Missing && door.OpenedAt is null && doubts.Names.PlaceOf(door.Door, _game) is not null))
            Open(door, _step);

        foreach ((MoveableInstance item, ItemState state) in _items)
            state.ComesToLara = doubts.WhatBrings(item) is not null;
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
        var spot = new Spot(new RoomSector(room, x, z), setup, device, actions);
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

    private PlayabilityReport Report()
    {
        RoomCell? start = LaraPlace;
        List<ItemReach> items = [.. _items.Values.Select(static item => item.ToReach())];
        _reached = _plans.Count == 1 ? Start.Reached : ReachedInAny();
        List<LockReach> locks = [.. LocksOf(items)];

        return new PlayabilityReport(
            LaraStart.Of(_level),
            start,
            _profile,
            _plans.Count == 1 ? Start.Places : [.. _plans.SelectMany(static plan => plan.Places).Distinct()],
            _reached,
            [.. RoomsOf(start)],
            items,
            [.. _doors.Values.Where(static door => door.Role != PlayRole.None).Select(DoorOf)],
            locks,
            [.. TriggersAiming(TriggerTargetType.Secret)],
            _doubts is { EndsLevel: true } ? [] : [.. TriggersAiming(TriggerTargetType.FinishLevel)],
            [.. Shortages(locks, items)],
            _step,
            IsExhausted)
        {
            LeftFlipMapsOut = _leftFlipMapsOut,
            FarTriggers = [.. _spots.Where(spot => LeadsOn(spot) && spot.Places.Any(at => IsSetOffOnlyFromElsewhere(spot, at.Plan, at.Place))).Select(static spot => (spot.Type, spot.Sector.Room)).Distinct()],
            HurtingFalls = [.. _plans.SelectMany(static plan => plan.HurtingFalls).Distinct()],
            DoorsOfMissingItems = [.. _doors.Values.Where(static door => door.NeedsMissingItem).Select(static door => door.Door)]
        };
    }

    // The places that Lara reaches with any flip maps on, each with its first step.
    private Dictionary<RoomCell, int> ReachedInAny()
    {
        var first = new Dictionary<RoomCell, int>(Start.Reached);

        foreach ((RoomCell place, int step) in _plans.Skip(1).SelectMany(static plan => plan.Reached))
        {
            if (!first.TryGetValue(place, out int at) || step < at)
                first[place] = step;
        }

        return first;
    }

    private IEnumerable<RoomReach> RoomsOf(RoomCell? start)
    {
        HashSet<Room> joined = start is { } from ? RoomConnections.JoinedTo(LevelSpace.BaseOf(from.Room), passableOnly: true) : [];

        ILookup<Room, int> reached = _reached.ToLookup(static at => at.Key.Room, static at => at.Value);

        foreach (IGrouping<Room, RoomCell> room in Start.Places.GroupBy(static place => place.Room))
        {
            // She was in the room when she was in one of its versions.
            int[] steps = [.. new[] { room.Key, room.Key.AlternateOpposite }.OfType<Room>().Select(version => reached[version].ToArray()).FirstOrDefault(static steps => steps.Length > 0) ?? []];

            yield return new RoomReach(room.Key, room.Count(), steps.Length, steps.Length > 0 ? steps.Min() : null, joined.Contains(LevelSpace.BaseOf(room.Key)));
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

        if (IsExhausted)
            return new DoorReach(door.Door, door.Role, false, openers, null, PlayProblem.NotJudged, null);

        if (openers.Any(static opener => opener.FiredAt is not null))
            return new DoorReach(door.Door, door.Role, false, openers, null, PlayProblem.CodeBitsMissing, null);

        if (openers.Any(opener => opener.ReachedSectors > 0 && opener.Device is { } device && IsMissing(device)))
            return new DoorReach(door.Door, door.Role, false, openers, null, PlayProblem.DeviceMissing, null);

        // A trigger that Lara reaches but that does not fire waits for a key or puzzle item that she lacks.
        OpenerReach? waiting = openers.FirstOrDefault(static opener => opener.ReachedSectors > 0 && opener.Type == TriggerType.Key);

        if (waiting?.Device is { } hole && QuestItem.Of(_game, hole.WadObjectId.TypeId) is { Role: QuestRole.Hole } quest)
        {
            return new DoorReach(door.Door, door.Role, false, openers, null, IsPlaced(quest.Taken) ? PlayProblem.ItemNotReached : PlayProblem.ItemMissing, quest.Taken);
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
            spots.Count(spot => SetsOff(spot)),
            fired.Length > 0 ? fired.Min() : null);
    }

    private IEnumerable<LockReach> LocksOf(List<ItemReach> items)
    {
        foreach (MoveableInstance hole in _moveables)
        {
            PlayRole role = RoleOf(hole).Role;

            if (role is PlayRole.KeyHole or PlayRole.PuzzleHole)
                yield return LockOf(hole, role, items);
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
        else if (takes is not null && !IsPlaced(takes))
            problem = PlayProblem.ItemMissing;
        else if (usedAt is not null)
            problem = PlayProblem.None;
        else if (IsExhausted)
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

            yield return new TriggerReach(trigger, number, first?.FiredAt, (first ?? acting[0]).Position);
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
    private sealed class Spot(RoomSector sector, TriggerInstance setup, MoveableInstance? device, IReadOnlyList<TriggerInstance> actions)
    {
        public RoomSector Sector { get; } = sector;

        public VectorInt2 Position => new(Sector.X, Sector.Z);

        // The sector in each plan that has its version of the room.
        public List<(PlayPlan Plan, RoomCell Place)> Places { get; } = [];

        public TriggerInstance Setup { get; } = setup;

        public TriggerType Type
            => Setup.TriggerType;

        public MoveableInstance? Device { get; } = device;

        public IReadOnlyList<TriggerInstance> Actions { get; } = actions;

        public int? FiredAt { get; set; }
    }

    private sealed class ItemState(MoveableInstance item, PlayRole role, QuestItem? quest, bool visible, bool missing)
    {
        public bool Missing { get; } = missing;

        public bool StartsHidden { get; } = !visible;

        public QuestItem? Quest { get; } = quest;

        // Where it lies in each plan.
        public List<(PlayPlan Plan, RoomCell Place)> Places { get; } = [];

        public bool Visible { get; set; } = visible;

        // Whether something can bring it to Lara, wherever it lies.
        public bool ComesToLara { get; set; }

        public int? ReachedAt { get; set; }

        public ItemReach ToReach()
            => new(item, role, Quest, Places.Count > 0 ? Places[0].Place : null, StartsHidden, ReachedAt, Missing);
    }
}
