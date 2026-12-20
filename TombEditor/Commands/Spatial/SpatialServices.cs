#nullable enable

using Nickelony.Toolkit.Commands;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Numerics;
using TombEditor.Commands.Objects;
using TombEditor.Composition;
using TombLib.LevelData;
using TombLib.LevelData.Analysis.Spatial;

namespace TombEditor.Commands.Spatial;

/// <summary>
/// The Queries of the Space group (<see cref="ISpatialServices"/>): thin answers over the spatial analysis of <c>TombLib.LevelData.Analysis.Spatial</c>.
/// The service holds no state: it reads the level of the editor when a query runs.
/// </summary>
/// <param name="editor">Gives the editor whose level the queries read.</param>
public sealed class SpatialServices(EditorAccessor editor) : ISpatialServices
{
    private const int MaxLegs = 100;

    /// <inheritdoc />
    public PointAnswer At(WorldPoint point)
    {
        Level level = editor.Current.Level;
        var space = new LevelSpace(level);
        var slots = new RoomSlots(level);
        PointProbe probe = space.Probe(new Vector3(point.X, point.Y, point.Z));

        RoomPoint Describe(RoomCell cell)
            => new(slots[cell.Room], cell.X, cell.Z, Units.Round(cell.FloorAt(probe.U, probe.V)), Units.Round(cell.CeilingAt(probe.U, probe.V)), cell.IsWater);

        SurfaceAt? Surface(RoomCell? cell, float? height)
            => cell is { } found && height is { } value ? new SurfaceAt(slots[found.Room], found.X, found.Z, Units.Round(value)) : null;

        ColumnSpan? span = probe.Span;

        var answer = new PointAnswer(
            probe.Place,
            probe.WorldSector.X,
            probe.WorldSector.Y,
            probe.Cell is { } cell ? Describe(cell) : null,
            span is { } open ? Units.Round(point.Y - open.Floor) : null,
            Surface(span?.FloorCell, span?.Floor),
            Surface(span?.CeilingCell, span?.Ceiling),
            [.. probe.Column.Select(Describe)],
            string.Empty);

        return answer with { Fingerprint = QueryFingerprint.Of(answer) };
    }

    /// <inheritdoc />
    public SectorAnswer Sector(SectorAddress sector)
    {
        Level level = editor.Current.Level;
        MovementRules rules = RulesOf(level);
        var slots = new RoomSlots(level);
        SectorReport report = SectorReport.Read(rules, CellOf(level, rules.Space, sector));

        var answer = new SectorAnswer(
            sector,
            PlaceInfo.Of(report.Place, slots),
            report.Stance,
            new HeightRange(Units.Round(report.FloorCenter), Units.Round(report.FloorLowest), Units.Round(report.FloorHighest)),
            new HeightRange(Units.Round(report.CeilingCenter), Units.Round(report.CeilingLowest), Units.Round(report.CeilingHighest)),
            Units.Round(report.Clearance),
            report.Slope,
            report.Deadly,
            [.. report.Sides.Concat(report.Vertical).Select(move => Describe(move, slots))],
            MovementLimits.Of(rules.Profile),
            string.Empty);

        return answer with { Fingerprint = QueryFingerprint.Of(answer) };
    }

    /// <inheritdoc />
    public ConnectionAnswer Connection(ConnectionArguments arguments)
    {
        Level level = editor.Current.Level;
        Room from = BaseRoomOf(level, arguments.From);
        Room to = BaseRoomOf(level, arguments.To);

        if (from == to)
            throw new CommandInvalidArgumentsException($"Both rooms are room {arguments.From}. Pass two different rooms.");

        var book = new ObjectAddressBook(level);
        var slots = new RoomSlots(level);
        RoomConnection connection = RoomConnections.Find(from, to);

        List<RoomHopInfo>? Hops(IReadOnlyList<RoomHop>? hops)
            => hops?.Select(hop => new RoomHopInfo(slots[hop.From], slots[hop.To], Portals(hop.Portals, book, level))).ToList();

        var answer = new ConnectionAnswer(
            connection.Route is not null,
            Portals(connection.Direct, book, level),
            Hops(connection.Route),
            Hops(connection.SolidRoute),
            string.Empty);

        return answer with { Fingerprint = QueryFingerprint.Of(answer) };
    }

    /// <inheritdoc />
    public RouteAnswer Route(RouteArguments arguments)
    {
        Level level = editor.Current.Level;
        MovementRules rules = RulesOf(level);
        var slots = new RoomSlots(level);
        RouteResult route = new RouteFinder(rules).Find(CellOf(level, rules.Space, arguments.From), CellOf(level, rules.Space, arguments.To));
        List<RouteLeg> legs = Legs(route.Steps, slots);

        var answer = new RouteAnswer(
            route.Found,
            PlaceInfo.Of(route.Start, slots),
            PlaceInfo.Of(route.Goal, slots),
            [.. legs.Take(MaxLegs)],
            Math.Max(legs.Count - MaxLegs, 0),
            route.Steps.Count,
            route.Explored,
            route.Exhausted,
            route.Closest is { } closest ? PlaceInfo.Of(closest, slots) : null,
            route.Closest is null ? null : Units.Round(route.ClosestDistance),
            MovementLimits.Of(rules.Profile),
            string.Empty);

        return answer with { Fingerprint = QueryFingerprint.Of(answer) };
    }

    /// <inheritdoc />
    public JumpAnswer Jump(JumpArguments arguments)
    {
        Level level = editor.Current.Level;
        MovementRules rules = RulesOf(level);
        var slots = new RoomSlots(level);
        RoomCell from = CellOf(level, rules.Space, arguments.From);
        RoomCell to = CellOf(level, rules.Space, arguments.To);

        if (from.WorldSector == to.WorldSector)
            throw new CommandInvalidArgumentsException("The take-off and the target are the same sector. Pass the sector Lara jumps to.");

        JumpResult jump = JumpReach.Judge(rules, rules.Space.Settle(from), to.WorldSector);
        MovementProfile profile = rules.Profile;

        var answer = new JumpAnswer(
            PlaceInfo.Of(jump.TakeOff, slots),
            arguments.To,
            jump.Target is { } target ? PlaceInfo.Of(target, slots) : null,
            jump.Outcome,
            jump.Obstacle,
            Units.Sectors(jump.Gap),
            Units.Sectors(jump.GapMargin),
            Units.Round(jump.Rise),
            Units.Round(jump.RiseMargin),
            jump.Hurts,
            jump.BlockedAt is { } blocked ? PlaceInfo.Of(blocked, slots) : null,
            Basis(profile),
            MovementLimits.Of(profile),
            string.Empty);

        return answer with { Fingerprint = QueryFingerprint.Of(answer) };
    }

    /// <inheritdoc />
    public SightAnswer LineOfSight(SightArguments arguments)
    {
        Level level = editor.Current.Level;
        var slots = new RoomSlots(level);
        SightResult sight = TombLib.LevelData.Analysis.Spatial.LineOfSight.Check(
            new LevelSpace(level),
            new Vector3(arguments.From.X, arguments.From.Y, arguments.From.Z),
            new Vector3(arguments.To.X, arguments.To.Y, arguments.To.Z));

        var answer = new SightAnswer(
            sight.Clear,
            sight.Block,
            sight.BlockedAt is { } point ? new WorldPoint(Units.Round(point.X), Units.Round(point.Y), Units.Round(point.Z)) : null,
            sight.BlockedIn is { } cell ? new SectorRef(slots[cell.Room], cell.X, cell.Z) : null,
            Units.Round(sight.Length),
            Units.Round(sight.ClearLength),
            [.. sight.Rooms.Select(room => slots[room])],
            string.Empty);

        return answer with { Fingerprint = QueryFingerprint.Of(answer) };
    }

    private static MovementRules RulesOf(Level level)
        => new(new LevelSpace(level), level.Settings.MovementProfile.ForGame(level.Settings.GameVersion));

    private static Room BaseRoomOf(Level level, int slot)
    {
        Room room = RoomLookup.Get(level, slot);

        if (room.AlternateBaseRoom is { } baseRoom)
        {
            int baseSlot = RoomLookup.GetSlot(level, baseRoom);

            throw new CommandInvalidArgumentsException(
                $"Room {slot} is the flip room of room {baseSlot}. The spatial queries read the level with every flip map off: pass room {baseSlot}.");
        }

        return room;
    }

    private static RoomCell CellOf(Level level, LevelSpace space, SectorAddress address)
    {
        Room room = BaseRoomOf(level, address.Room);

        if (room.CoordinateInvalid(address.X, address.Z))
        {
            throw new CommandInvalidArgumentsException(
                $"The sector ({address.X}, {address.Z}) is not inside room {address.Room}, which has the sectors (0, 0)-({room.NumXSectors - 1}, {room.NumZSectors - 1}).");
        }

        return space.CellOf(room, address.X, address.Z)
            ?? throw new CommandInvalidArgumentsException($"The sector ({address.X}, {address.Z}) of room {address.Room} is a wall. Pass an open sector; sectors.get tells the walls.");
    }

    private static SideMove Describe(Move move, RoomSlots slots)
        => new(Sides.Of(move.Direction), move.Kind, move.To is { } to ? PlaceInfo.Of(to, slots) : null, Units.Round(move.Rise), Units.Round(move.Opening));

    private static List<PortalEntry> Portals(IEnumerable<PortalInstance> portals, ObjectAddressBook book, Level level)
    {
        var entries = new List<PortalEntry>();

        foreach (PortalInstance portal in portals)
        {
            if (book.Find(portal) is { } entry)
                entries.Add(new PortalEntry(entry.Summary, entry.Fingerprint, ObjectDetailsReader.Portal(portal, level)));
        }

        return entries;
    }

    // Steps of one kind in one direction within one room are one leg; climbs, drops, ladders, jumps and the moves into and out of water are legs of their own.
    private static List<RouteLeg> Legs(IReadOnlyList<RouteStep> steps, RoomSlots slots)
    {
        var legs = new List<RouteLeg>();
        float legRise = 0.0f;

        foreach (RouteStep step in steps)
        {
            Move move = step.Move;

            if (move.To is not { } to)
                continue;

            PlaceInfo target = PlaceInfo.Of(to, slots);
            Side side = Sides.Of(move.Direction);

            if (legs.Count > 0 && legs[^1] is var last && IsRun(move.Kind) && last.Kind == move.Kind && last.Side == side && last.To.Room == target.Room
                && last.From.Room == target.Room)
            {
                legRise += move.Rise;
                legs[^1] = last with { To = target, Steps = last.Steps + 1, Rise = Units.Round(legRise) };
                continue;
            }

            legRise = move.Rise;
            legs.Add(new RouteLeg(
                move.Kind,
                side,
                PlaceInfo.Of(move.From, slots),
                target,
                1,
                Units.Round(move.Rise),
                step.Jump is { } jump ? Units.Sectors(jump.Gap) : null,
                step.Jump?.Outcome));
        }

        return legs;
    }

    private static bool IsRun(MoveKind kind)
        => kind is MoveKind.Walk or MoveKind.Crawl or MoveKind.Swim;

    private static string Basis(MovementProfile profile)
    {
        string landing = profile.LandingGap.ToString(CultureInfo.InvariantCulture);
        string grab = profile.GrabGap.ToString(CultureInfo.InvariantCulture);
        bool builderGaps = profile.LandingGap == MovementProfile.Default.LandingGap && profile.GrabGap == MovementProfile.Default.GrabGap;
        string source = builderGaps ? "The builders' rules of thumb, not a measurement" : "The movement setting of the level (rules.get), not a measurement by the editor";

        return $"{source}: Lara lands on her feet across a gap of {landing} sectors and grabs the edge across {grab}. "
            + "The exact reach from Lara's animations is slightly over 3 sectors with a grab, and a target lower than the take-off is reached a little further. "
            + "The rise limits are rules of thumb too, and the run-up is not checked.";
    }
}
