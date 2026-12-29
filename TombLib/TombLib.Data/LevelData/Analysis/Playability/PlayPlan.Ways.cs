#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using TombLib.LevelData.Analysis.Spatial;
using TombLib.LevelData.SectorEnums;

namespace TombLib.LevelData.Analysis.Playability;

/// <content>The ways on which Lara does not stand: ropes, poles, tight ropes and monkey swings.</content>
/// <remarks>
/// <para>
/// Ropes and poles: she catches one as she grabs an edge in a running jump, or from below it, and gets from it to every edge within the distance of the movement limits
/// (<see cref="MovementProfile.RopeGap"/>, <see cref="MovementProfile.PoleGap"/>) that is not above its end, with nothing but open rooms between. The swing itself is not followed, nor whether a trigger starts the rope.
/// </para>
/// <para>
/// Monkey swings: the flag of a sector holds for the ceiling over it (<c>game/lara/state/monkey.c</c> of TRX looks it up on the floor below her). She catches it from the floor, from a climbable wall or in a
/// running jump, swings from sector to sector where the ceilings differ by a click at most and there is room for her legs, and lets go where the fall does not hurt her.
/// </para>
/// </remarks>
internal sealed partial class PlayPlan
{
    // The farthest sector that a jump of the longest gap of a profile gets to.
    private const int MaxSwingJump = (int)MovementProfile.MaxGap + 1;

    // How high above the floor of a place she passes on her way to a rope, a pole or a swing.
    private const float FlightHeight = Level.FullClickHeight;

    // M_MONKEY_HEIGHT of game/lara/state/monkey.c in TRX: the room that she takes below the ceiling. TombEngine takes more (LARA_HEIGHT_MONKEY, 850).
    private const float MonkeyHeight = 600.0f;

    // How much the ceilings of two sectors of a swing differ at most. TRX and TombEngine take 384 and 320 units, so a click in both.
    private const float MonkeyStep = Level.FullClickHeight;

    private readonly List<Perch> _perches = [];
    private readonly Queue<Perch> _perchQueue = new();
    private readonly Dictionary<RoomCell, float> _swings = [];
    private readonly HashSet<RoomCell> _swung = [];
    private ILookup<VectorInt2, RoomCell> _swingsAt = Array.Empty<RoomCell>().ToLookup(static swing => swing.WorldSector);
    private readonly Queue<RoomCell> _swingQueue = new();
    private readonly Dictionary<RoomCell, int> _passed = [];

    // The tight ropes that she walked along over a sector, each with the sector of the room that it is in there.
    private readonly Dictionary<RoomCell, List<(TightRope Rope, RoomCell Over)>> _ropesOver = [];
    private readonly Queue<(TightRope Rope, RoomCell From)> _ropeQueue = new();
    private ILookup<RoomCell, TightRope>? _tightRopes;
    private ILookup<VectorInt2, RoomCell>? _placesAt;

    /// <summary>Adds the ropes, the poles and the tight ropes of the level.</summary>
    /// <param name="moveables">The objects of the space, with the names of their slots.</param>
    public void AddWays(IReadOnlyList<(MoveableInstance Moveable, string SlotName)> moveables)
    {
        _perches.AddRange(Perch.Read(Space, moveables, _rules.Profile));
        _tightRopes = TightRope.Read(moveables, PlaceOf).ToLookup(static rope => rope.From);
    }

    /// <summary>Gets the sectors that Lara hung or walked over, each with its step.</summary>
    public IReadOnlyDictionary<RoomCell, int> Passed
        => _passed;

    /// <summary>Tells whether Lara hung or walked over a sector by a step: on a monkey swing, a rope, a pole or a tight rope.</summary>
    /// <param name="column">The place on the floor of the sector.</param>
    /// <param name="step">The step.</param>
    /// <returns><see langword="true"/> when she did.</returns>
    public bool IsPassed(RoomCell column, int step = int.MaxValue)
        => _passed.TryGetValue(column, out int at) && at <= step;

    /// <summary>
    /// Lets Lara go on in this plan from a monkey swing, a rope, a pole or a tight rope that she was on in another one, when a flip map turned the rooms around her. She stays on it when it is there in this plan too, and
    /// falls to what is below it when it is not.
    /// </summary>
    /// <param name="before">The other plan.</param>
    /// <param name="column">The place on the floor of the sector in the other plan that she was over.</param>
    /// <param name="step">The step.</param>
    /// <returns>Whether that led to a new place or a new way.</returns>
    public bool ArriveHanging(PlayPlan before, RoomCell column, int step)
    {
        if (IsExhausted)
            return false;

        bool led = false;

        if (before._swung.Contains(column))
        {
            float ceiling = before._swings[column];
            RoomCell[] swings = [.. _swingsAt[column.WorldSector].Where(swing => Math.Abs(_swings[swing] - ceiling) <= MonkeyStep)];

            led |= swings.Length > 0 ? swings.Count(swing => CatchSwingAt(swing, step)) > 0 : DropFrom(before, column, ceiling - _rules.Profile.Headroom, step);
        }

        foreach (Perch perch in before._perches.Where(perch => perch.IsReached && before.Space.Settle(perch.Cell) == column))
        {
            // She can be anywhere on it, and what is around its lower end can be filled now.
            if (_perches.Find(perch.Meets) is not { } same)
                led |= DropFrom(before, perch.Cell, perch.Bottom, step) | DropFrom(before, perch.Cell, perch.Top, step);
            else if (!same.IsReached)
                led |= Catch(same, step);
        }

        foreach ((TightRope rope, RoomCell over) in before._ropesOver.GetValueOrDefault(column) ?? [])
        {
            TightRope[] along = [.. _tightRopes!.SelectMany(static ropes => ropes).Where(rope.IsAlong)];

            if (along.Length == 0)
            {
                led |= DropFrom(before, over, rope.From.FloorAt(0.5f, 0.5f), step);
            }
            else if (CellNow(over) is { } cell)
            {
                foreach (TightRope same in along)
                {
                    if (!Pass(cell, same, step))
                        continue;

                    _ropeQueue.Enqueue((same, cell));
                    led = true;
                }
            }
        }

        return led;
    }

    // The sector of another plan in the version of its room that is there now, or null when a wall fills it.
    private RoomCell? CellNow(RoomCell cell)
        => Space.CellOf(Space.VersionOf(cell.Room), cell.X, cell.Z);

    // Lets her fall from a height over a sector of another plan, in the room that she was in at that height, whatever is in the rooms below it now. Answers whether that led to a new place.
    private bool DropFrom(PlayPlan before, RoomCell column, float height, int step)
        => CellNow(before.Space.Locate(column with { Deck = null }, 0.5f, 0.5f, height) ?? column) is { } cell && DropTo(cell, height, column.Room, step);

    // Lets her fall from a height onto what is below it now. Answers whether that led to a new place.
    private bool DropTo(RoomCell cell, float height, Room from, int step)
    {
        int before = _reached.Count + _falls.Count;

        if ((SupportBelow(cell, height + ItemTolerance) ?? Space.Settle(cell)) is var below && (below.IsWater || !MovementRules.IsDeadly(below)))
            Fall(below, height - below.FloorAt(0.5f, 0.5f), from, step);

        return _reached.Count + _falls.Count > before;
    }

    // Takes a fall to a place: at once when it does not hurt her, after all other ways when she survives it. Answers whether the search may go on.
    private bool Fall(RoomCell place, float height, Room from, int step)
    {
        if (place.IsWater || height <= _rules.Profile.SafeDropHeight)
            return Reach(place, step);

        if (height <= MovementRules.SurvivedFall && !_reached.ContainsKey(place))
            _falls.TryAdd(place, from);

        return true;
    }

    private void GetOnTightRopes(RoomCell place)
    {
        foreach (TightRope rope in _tightRopes?[place] ?? [])
            _ropeQueue.Enqueue((rope, place));
    }

    // Walks to the end of a tight rope, or as far as nothing is in the way.
    private void WalkOn(TightRope rope, RoomCell from, int step)
    {
        if (Look(from, rope.To.WorldSector - from.WorldSector, rope.From.FloorAt(0.5f, 0.5f) + FlightHeight, over => Pass(over, rope, step)) is not null)
            Reach(rope.To, step);
    }

    // Counts the sector of a cell that she walks through on a tight rope as passed. Answers whether she was not there on this rope before.
    private bool Pass(RoomCell over, TightRope rope, int step)
    {
        RoomCell column = Space.Settle(over);
        _passed.TryAdd(column, step);

        if (!_ropesOver.TryGetValue(column, out List<(TightRope, RoomCell)>? ropes))
            _ropesOver[column] = ropes = [];

        if (ropes.Contains((rope, over)))
            return false;

        ropes.Add((rope, over));
        return true;
    }

    // Catches the ropes and the poles within a running jump from a place, and those over it, and the sectors of a monkey swing within a jump.
    private void JumpToWays(RoomCell place, int step)
    {
        if (place.IsWater || _perches.Count + _swings.Count == 0)
            return;

        VectorInt2 from = place.WorldSector;
        float floor = place.FloorAt(0.5f, 0.5f);

        foreach (Perch perch in _perches)
        {
            if (perch.IsReached)
                continue;

            float gap = perch.DistanceTo(from);
            VectorInt2 delta = perch.Cell.WorldSector - from;

            // The lowest part of it that is not below her feet, or its end when it is too short for that.
            float rise = Math.Clamp(0.0f, perch.Bottom - floor, Math.Max(perch.Top - floor, perch.Bottom - floor));
            bool isWithin = delta is { X: 0, Y: 0 } ? rise <= _rules.Profile.ClimbHeight && perch.Top > floor : gap <= _rules.Jumps.Grab(rise);

            if (isWithin && Look(place, delta, floor + FlightHeight) is { } arrival && Space.Settle(arrival) == Space.Settle(perch.Cell))
                Catch(perch, step);
        }

        foreach ((RoomCell swing, float ceiling) in _swings)
        {
            VectorInt2 delta = swing.WorldSector - from;

            if (Math.Max(Math.Abs(delta.X), Math.Abs(delta.Y)) is 0 or > MaxSwingJump || _swung.Contains(swing) || !(JumpReach.GapOf(delta) <= _rules.Jumps.Swing(ceiling - floor)))
                continue;

            if (Look(place, delta, floor + FlightHeight) is { } arrival && Space.Settle(arrival) == swing)
                CatchSwingAt(swing, step);
        }
    }

    // Answers true, since that is always a new way.
    private bool Catch(Perch perch, int step)
    {
        perch.IsReached = true;
        _perchQueue.Enqueue(perch);
        _passed.TryAdd(Space.Settle(perch.Cell), step);

        return true;
    }

    // Gets off a rope or a pole to every place within its distance, and to the other ropes and poles.
    private void LeavePerch(Perch perch, int step)
    {
        _placesAt ??= Places.ToLookup(static place => place.WorldSector);

        int farthest = (int)MathF.Ceiling(perch.Gap) + 1;
        VectorInt2 from = perch.Cell.WorldSector;

        for (int x = -farthest; x <= farthest; x++)
        {
            for (int z = -farthest; z <= farthest; z++)
            {
                var delta = new VectorInt2(x, z);

                if (_unreachedAt.GetValueOrDefault(from + delta) <= 0 || perch.DistanceTo(from + delta) > perch.Gap)
                    continue;

                foreach (RoomCell place in _placesAt[from + delta])
                {
                    if (!_reached.ContainsKey(place) && GetsOff(perch, delta, place) is { } fall && !Fall(place, fall, perch.Cell.Room, step))
                        return;
                }
            }
        }

        foreach (Perch other in _perches)
        {
            if (other.IsReached || perch.DistanceTo(other) > perch.Gap || other.Bottom > perch.Top || other.Top < perch.Bottom)
                continue;

            float height = Math.Max(perch.Bottom, other.Bottom) + FlightHeight;

            if (Look(perch.Cell, other.Cell.WorldSector - from, height) is { } arrival && Space.Settle(arrival) == Space.Settle(other.Cell))
                Catch(other, step);
        }
    }

    // How far she falls when she gets from a rope or a pole to a place: from the lowest height on it that is over the place, or from any height above that when something is in the way. Null when she does not get there.
    private float? GetsOff(Perch perch, VectorInt2 delta, RoomCell place)
    {
        float level;

        if (place.IsWater)
        {
            // Into water she falls from any height, where it has an open surface.
            if (Space.Stack(place).Count == 1)
                return null;

            level = place.CeilingAt(0.5f, 0.5f);
        }
        else
        {
            (float u, float v) = perch.NearestPointOf(place.WorldSector);
            level = place.FloorAt(u, v);

            if (MovementRules.IsDeadly(place) || _rules.Clearance(place) < _rules.Profile.LeastHeight)
                return null;
        }

        if (level > perch.Top)
            return null;

        for (float height = Math.Clamp(level + 0.5f * FlightHeight, perch.Bottom, perch.Top); height <= perch.Top; height += FlightHeight)
        {
            if (Look(perch.Cell, delta, height) is { } arrival && SupportBelow(arrival, height) == place)
                return perch.Bottom - level;
        }

        return null;
    }

    private void FindSwings()
    {
        foreach (Room room in Space.Rooms)
        {
            for (int x = 0; x < room.NumXSectors; x++)
            {
                for (int z = 0; z < room.NumZSectors; z++)
                {
                    if (room.Sectors[x, z] is not { IsFullWall: false, WallPortal: null } sector || (sector.Flags & SectorFlags.Monkey) == 0)
                        continue;

                    RoomCell place = Space.Settle(new RoomCell(room, x, z));
                    _swings[place] = Space.ColumnAt(place, 0.5f, 0.5f).Ceiling;
                }
            }
        }

        _swingsAt = _swings.Keys.ToLookup(static swing => swing.WorldSector);
    }

    // Catches the monkey swing over a place from the floor, or from a climbable wall.
    private void CatchSwing(RoomCell place, int step)
    {
        if (_swings.Count == 0 || place.IsWater || ColumnOf(place) is var column && (_swung.Contains(column) || !_swings.ContainsKey(column)))
            return;

        float ceiling = _swings[column];
        float height = ceiling - place.FloorAt(0.5f, 0.5f);
        bool isWithin = height <= _rules.Profile.ClimbHeight || LevelSpace.AxisDirections.Any(direction => MovementRules.HasClimbableWall(place, direction));

        if (isWithin && height >= MonkeyHeight && _rules.HeightsAt(place, new(0.5f, 0.5f)).Ceiling >= ceiling)
            CatchSwingAt(column, step);
    }

    // Answers whether she was not on it before.
    private bool CatchSwingAt(RoomCell swing, int step)
    {
        if (!_swung.Add(swing))
            return false;

        _swingQueue.Enqueue(swing);
        _passed.TryAdd(swing, step);

        return true;
    }

    // Swings on from a sector, and lets go over it, or beside it to catch an edge there.
    private void SwingFrom(RoomCell swing, int step)
    {
        float ceiling = _swings[swing];
        float legs = ceiling - MonkeyHeight;

        if (SupportBelow(swing, ceiling) is { } below && !(LevelSpace.AxisDirections.Any(direction => MovementRules.HasClimbableWall(below, direction)) ? Reach(below, step) : LetGo(ceiling, below, swing.Room, step)))
            return;

        foreach (Direction direction in LevelSpace.AxisDirections)
        {
            if (Look(swing, LevelSpace.OffsetOf(direction), legs) is not { } next)
                continue;

            RoomCell column = Space.Settle(next);

            if (_swings.TryGetValue(column, out float nextCeiling) && Math.Abs(nextCeiling - ceiling) <= MonkeyStep && Space.OpeningAt(next, 0.5f, 0.5f, legs).Floor <= nextCeiling - MonkeyHeight)
                CatchSwingAt(column, step);

            if (SupportBelow(next, ceiling) is { } beside && !LetGo(ceiling, beside, swing.Room, step))
                return;
        }
    }

    // Lets go of a ceiling over a place, unless she cannot be there. Answers whether the search may go on.
    private bool LetGo(float ceiling, RoomCell place, Room from, int step)
    {
        if (!place.IsWater && (MovementRules.IsDeadly(place) || _rules.Clearance(place) < _rules.Profile.LeastHeight))
            return true;

        return Fall(place, ceiling - _rules.Profile.Headroom - place.FloorAt(0.5f, 0.5f), from, step);
    }

    // The highest floor or water below a height in the column of a sector.
    private RoomCell? SupportBelow(RoomCell cell, float height)
    {
        RoomCell? highest = null;

        foreach (RoomCell place in Space.SupportsOf(cell with { Deck = null }))
        {
            float floor = place.FloorAt(0.5f, 0.5f);

            if (floor <= height && (highest is not { } other || floor > other.FloorAt(0.5f, 0.5f)))
                highest = place;
        }

        return highest;
    }

    // Looks along a straight line at a height, through open rooms and past the doors that are not shut. Answers the sector at its end, or null when something is in the way.
    private RoomCell? Look(RoomCell start, VectorInt2 delta, float height, Action<RoomCell>? passing = null)
    {
        IReadOnlyList<Direction> path = JumpReach.Path(delta);

        if (LookAlong(start, path, height, passing) is { } end)
            return end;

        IReadOnlyList<Direction> other = JumpReach.Path(delta, zFirst: true);
        return other.SequenceEqual(path) ? null : LookAlong(start, other, height, passing);
    }

    private RoomCell? LookAlong(RoomCell start, IReadOnlyList<Direction> path, float height, Action<RoomCell>? passing)
    {
        if (Space.Locate(start with { Deck = null }, 0.5f, 0.5f, height) is not { } current)
            return null;

        foreach (Direction direction in path)
        {
            VectorInt2 offset = LevelSpace.OffsetOf(direction);

            if (IsShut(current.Room, current.X + offset.X, current.Z + offset.Y) || Space.Step(current, direction) is not { } next
                || Space.Locate(next, 0.5f, 0.5f, height) is not { } open || Space.OpeningAt(open, 0.5f, 0.5f, height).Floor > height)
            {
                return null;
            }

            current = open;
            passing?.Invoke(current);
        }

        return current;
    }
}
