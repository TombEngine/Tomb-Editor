#nullable enable

using Nickelony.Toolkit.Commands;
using System;
using System.Collections.Generic;
using System.Linq;
using TombEditor.Commands.Spatial;
using TombEditor.Composition;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.Analysis.TextViews;
using TombLib.LevelData.Compilers.Pathfinding;
using TombLib.LevelData.Compilers.Pathfinding.Preview;

namespace TombEditor.Commands.EnemyPathfinding;

/// <summary>
/// The Queries of the Pathfinding group (<see cref="IPathfindingServices"/>): thin answers over <see cref="PathfindingPreview"/>, <see cref="EnemyZoneMap"/> and
/// <see cref="EnemyReach"/>, which check the arguments and give rooms by their slots. The pathfinding data is kept by a <see cref="PathfindingPreviewCache"/> until
/// the level changes, so the queries of one look at a level run the generator once.
/// </summary>
/// <param name="editor">Gives the editor whose level the queries read.</param>
public sealed class PathfindingServices(EditorAccessor editor) : IPathfindingServices
{
    /// <summary>The most zones of a kind that the summary lists.</summary>
    public const int MaxListedZones = 10;

    /// <summary>The most rooms that a zone lists.</summary>
    public const int MaxListedRooms = 20;

    /// <summary>The most warnings that the summary lists.</summary>
    public const int MaxListedWarnings = 20;

    /// <summary>The most overlaps that the answer of a sector lists.</summary>
    public const int MaxListedOverlaps = 50;

    // The grids of the map hold no heights, unlike most grids of rooms.map; the floors of its zones are absolute.
    private const string MapReading =
        "Seen from above, one cell per sector: north (+z) is up and east (+x) is right. The first row of a grid names the columns (x); every other row "
        + "starts with its z. The floors of the zones are in world units, Y up, absolute (not relative to the room).";

    private readonly PathfindingPreviewCache _cache = new();

    /// <inheritdoc />
    public PathfindingSummaryResult Summary(PathfindingSummaryArguments arguments)
    {
        Level level = editor.Current.Level;
        PathfindingPreview preview = _cache.Get(level);
        IReadOnlyList<EnemyZone> kinds = KindsOf(preview, arguments.Kinds);
        var slots = new RoomSlots(level);
        bool flipped = arguments.Flipped;
        EnemyPlace? lara = EnemyReach.LaraOf(level);

        PathfindingKindSummary[] summaries = [.. kinds.Select(kind => SummaryOf(preview, slots, kind, flipped, lara))];

        PathfindingSummaryResult result = new(
            preview.GameVersion,
            flipped,
            preview.Data.Boxes.Count,
            preview.Data.Overlaps.Count,
            preview.BoxLimitReached,
            preview.OverlapLimitReached,
            [.. preview.Warnings.Take(MaxListedWarnings)],
            Math.Max(0, preview.Warnings.Count - MaxListedWarnings),
            lara is null ? null : InfoOf(lara, flipped, slots),
            summaries,
            string.Empty);

        return result with { Fingerprint = QueryFingerprint.Of(result) };
    }

    /// <inheritdoc />
    public PathfindingMapResult Map(PathfindingMapArguments arguments)
    {
        Level level = editor.Current.Level;
        Room room = RoomLookup.Get(level, arguments.Room);
        bool flipped = FlipStateOf(level, room, arguments.Room, arguments.Flipped);
        Room readRoom = PathfindingPreview.RoomIn(room, flipped);
        RectangleInt2? window = arguments.Area?.ToArea(arguments.Room, readRoom);
        PathfindingPreview preview = _cache.Get(level);
        IReadOnlyList<EnemyZone> kinds = KindsOf(preview, arguments.Kinds);
        var slots = new RoomSlots(level);
        EnemyPlace? lara = EnemyReach.LaraOf(level);

        RoomMapView plan = RoomTextMap.Render(readRoom, window, [RoomMapLayer.Plan]);
        PathfindingMapLayer[] layers = [.. kinds.Select(kind => LayerOf(preview, slots, readRoom, window, kind, flipped, lara))];

        PathfindingMapResult result = new(
            arguments.Room,
            slots[readRoom],
            readRoom.Name,
            flipped,
            SectorRect.From(plan.Area),
            plan.Cut,
            MapReading,
            plan.Layers[0],
            layers,
            string.Empty);

        return result with { Fingerprint = QueryFingerprint.Of(result) };
    }

    /// <inheritdoc />
    public PathfindingSectorResult Sector(PathfindingSectorArguments arguments)
    {
        Level level = editor.Current.Level;
        Room room = RoomLookup.Get(level, arguments.Room);
        bool flipped = FlipStateOf(level, room, arguments.Room, arguments.Flipped);
        Room readRoom = PathfindingPreview.RoomIn(room, flipped);
        PathfindingPreview preview = _cache.Get(level);
        var slots = new RoomSlots(level);

        CheckSector(arguments.Room, readRoom, arguments.X, arguments.Z);

        int box = preview.BoxAt(readRoom, arguments.X, arguments.Z);
        PathfindingBoxInfo? boxInfo = null;
        PathfindingKindZone[] zones = [];
        PathfindingOverlapInfo[] overlaps = [];
        int overlapsLeft = 0;

        if (box != PathfindingData.NoBox && preview.Exists(box, flipped))
        {
            boxInfo = BoxInfoOf(preview, slots, box);
            zones = [.. preview.Zones.Select(kind => new PathfindingKindZone(kind, preview.ZoneOf(kind, flipped, box)))];

            PathfindingOverlap[] all = [.. preview.OverlapsOf(box).Where(overlap => preview.Exists(overlap.Box, flipped))];
            int floor = boxInfo.Floor;

            overlaps = [.. all.Take(MaxListedOverlaps).Select(overlap =>
            {
                PathfindingBoxInfo target = BoxInfoOf(preview, slots, overlap.Box);
                EnemyZone[] sameZone = [.. preview.Zones.Where(kind => preview.ZoneOf(kind, flipped, box) == preview.ZoneOf(kind, flipped, overlap.Box))];

                return new PathfindingOverlapInfo(target, target.Floor - floor, overlap.Jump, overlap.Monkey, sameZone);
            })];

            overlapsLeft = all.Length - overlaps.Length;
        }

        PathfindingSectorResult result = new(
            arguments.Room,
            slots[readRoom],
            arguments.X,
            arguments.Z,
            flipped,
            boxInfo,
            zones,
            overlaps,
            overlapsLeft,
            string.Empty);

        return result with { Fingerprint = QueryFingerprint.Of(result) };
    }

    /// <inheritdoc />
    public PathfindingReachResult Reach(PathfindingReachArguments arguments)
    {
        Level level = editor.Current.Level;
        bool flipped = arguments.Flipped;
        EnemyPlace from = PlaceOf(level, arguments.From, flipped, "from");
        EnemyPlace to;
        bool toIsLara = arguments.To is null;

        if (arguments.To is { } goal)
        {
            to = PlaceOf(level, goal, flipped, "to");
        }
        else
        {
            to = EnemyReach.LaraOf(level)
                ?? throw new CommandInvalidArgumentsException("No Lara is placed in the level, so there is no place of Lara to reach: pass to.");
        }

        PathfindingPreview preview = _cache.Get(level);

        if (!preview.Supports(arguments.Kind))
            throw UnsupportedKind(preview, arguments.Kind);

        if (EnemySearches.Of(preview.GameVersion, arguments.Kind) == EnemySearch.NoEnemy)
        {
            throw new CommandInvalidArgumentsException(
                $"No enemy of {preview.GameVersion} searches the {arguments.Kind.ToString().ToLowerInvariant()} zone, so it says nothing about where an enemy goes: "
                + EnemyZoneNotes.Engine(preview.GameVersion, arguments.Kind) + " Ask for the kind whose zone the enemy searches (pathfinding.summary, engine).");
        }

        var slots = new RoomSlots(level);
        EnemyReachResult reach = EnemyReach.Find(preview, arguments.Kind, flipped, from, to);

        PathfindingReachResult result = new(
            arguments.Kind,
            flipped,
            reach.Search,
            reach.Outcome == EnemyReachOutcome.Reachable,
            reach.Outcome,
            MessageOf(reach, arguments.Kind, preview.GameVersion, slots, toIsLara),
            EndOf(reach.From, slots),
            EndOf(reach.To, slots),
            toIsLara,
            [.. reach.Path.Select(step => new PathfindingPathStep(step.Box, slots[step.Data.Room], SectorsOf(step.Data), step.Floor, step.Rise, step.Jump, step.Monkey))],
            reach.PathLeft,
            reach.PathKeepsToZoneRule,
            reach.MaxRise,
            reach.MaxDrop,
            reach.Jumps,
            reach.MonkeySwings,
            EnemyZoneNotes.Rule(preview.GameVersion, arguments.Kind),
            EnemyZoneNotes.Engine(preview.GameVersion, arguments.Kind),
            string.Empty);

        return result with { Fingerprint = QueryFingerprint.Of(result) };
    }

    private static PathfindingKindSummary SummaryOf(PathfindingPreview preview, RoomSlots slots, EnemyZone kind, bool flipped, EnemyPlace? lara)
    {
        IReadOnlyList<EnemyArea> areas = EnemyArea.Of(preview, kind, flipped);
        int? laraZone = lara is null ? null : EnemyReach.Locate(preview, kind, flipped, lara).Zone;

        // The largest zones first; Lara's zone is listed whatever its size, because it is the one that enemies hunt her in.
        List<EnemyArea> listed = [.. areas.OrderByDescending(static area => area.Sectors).ThenBy(static area => area.Zone).Take(MaxListedZones)];

        if (laraZone is int number && listed.All(area => area.Zone != number) && areas.FirstOrDefault(area => area.Zone == number) is { } laraArea)
            listed[^1] = laraArea;

        return new PathfindingKindSummary(
            kind,
            EnemySearches.Of(preview.GameVersion, kind),
            EnemyZoneNotes.Rule(preview.GameVersion, kind),
            EnemyZoneNotes.Engine(preview.GameVersion, kind),
            areas.Count,
            laraZone,
            [.. listed.Select(area => ZoneInfoOf(area, slots, laraZone))],
            areas.Count - listed.Count);
    }

    private static PathfindingZoneInfo ZoneInfoOf(EnemyArea area, RoomSlots slots, int? laraZone)
    {
        return new PathfindingZoneInfo(
            area.Zone,
            area.Boxes,
            area.Sectors,
            [.. area.Rooms.Take(MaxListedRooms).Select(room => slots[room])],
            area.Rooms.Count - Math.Min(area.Rooms.Count, MaxListedRooms),
            area.Zone == laraZone);
    }

    private static PathfindingMapLayer LayerOf(PathfindingPreview preview, RoomSlots slots, Room room, RectangleInt2? window, EnemyZone kind, bool flipped, EnemyPlace? lara)
    {
        int? laraZone = lara is null ? null : EnemyReach.Locate(preview, kind, flipped, lara).Zone;
        EnemyZoneMapView view = EnemyZoneMap.Render(preview, room, window, kind, flipped, laraZone);
        Dictionary<int, EnemyArea> level = EnemyArea.Of(preview, kind, flipped).ToDictionary(static area => area.Zone);

        PathfindingMapZone[] zones = [.. view.Areas.Where(static area => area.Symbol != EnemyZoneMap.More).Select(area => new PathfindingMapZone(
            area.Symbol.ToString(),
            area.Zone,
            [.. area.Sectors.Select(SectorRect.From)],
            area.SectorCount,
            area.LowestFloor,
            area.HighestFloor,
            area.Slope,
            area.Water,
            area.Lara,
            level.TryGetValue(area.Zone, out EnemyArea? whole) ? whole.Sectors : area.SectorCount,
            whole is null ? [] : [.. whole.Rooms.Take(MaxListedRooms).Select(levelRoom => slots[levelRoom])],
            whole is null ? 0 : Math.Max(0, whole.Rooms.Count - MaxListedRooms)))];

        return new PathfindingMapLayer(kind, EnemySearches.Of(preview.GameVersion, kind), view.Layer, zones, view.Areas.Count - zones.Length);
    }

    private static PathfindingBoxInfo BoxInfoOf(PathfindingPreview preview, RoomSlots slots, int index)
    {
        PathfindingBox box = preview.Data.Boxes[index];

        return new PathfindingBoxInfo(index, slots[box.Room], SectorsOf(box), preview.FloorOf(box), box.Slope, box.Water, box.Shallow, box.Monkey, box.Blockable);
    }

    // The bounds of a box are world sectors with the maximum ones exclusive.
    private static SectorRect SectorsOf(PathfindingBox box)
        => new(box.Xmin - box.Room.Position.X, box.Zmin - box.Room.Position.Z, box.Xmax - 1 - box.Room.Position.X, box.Zmax - 1 - box.Room.Position.Z);

    private static PathfindingPlaceInfo InfoOf(EnemyPlace place, bool flipped, RoomSlots slots)
        => new(slots[PathfindingPreview.RoomIn(place.Room, flipped)], place.X, place.Z);

    private static PathfindingReachEnd EndOf(EnemyReachEnd end, RoomSlots slots)
        => new(slots[end.Room], end.X, end.Z, end.Box == PathfindingData.NoBox ? null : end.Box, end.Zone, end.Floor);

    private static string MessageOf(EnemyReachResult reach, EnemyZone kind, TRVersion.Game version, RoomSlots slots, bool toIsLara)
    {
        string enemy = kind.ToString().ToLowerInvariant();
        string from = $"room {slots[reach.From.Room]} ({reach.From.X}, {reach.From.Z})";
        string to = (toIsLara ? "Lara's sector, " : string.Empty) + $"room {slots[reach.To.Room]} ({reach.To.X}, {reach.To.Z})";
        const string NoBox = "it is in no box (a wall, a border sector, a floor not walkable for enemies, a room without pathfinding or a dry floor too steep for the engine)";

        return reach.Outcome switch
        {
            EnemyReachOutcome.StartInNoBox => $"No enemy stands at {from}: {NoBox}.",
            EnemyReachOutcome.GoalInNoBox => $"No enemy stands at {to}: {NoBox}.",
            EnemyReachOutcome.NotConnected => $"A {enemy} enemy at {from} cannot get to {to}: the engine of {version} ignores the {enemy} zone and searches every box, "
                + "but no chain of overlaps without jumps joins the two boxes. Join the rooms by a portal, or the boxes by floors next to each other.",
            EnemyReachOutcome.Reachable when reach.Search == EnemySearch.EveryBox => $"A {enemy} enemy at {from} can get to {to}: the engine of {version} ignores the "
                + $"{enemy} zone (the zones {reach.From.Zone} and {reach.To.Zone} of the answer do not limit it) and searches every box over the overlaps that are not jumps. "
                + $"The path steps up at most {reach.MaxRise} units and down at most {reach.MaxDrop}; see engine for what keeps the enemy in its element.",
            EnemyReachOutcome.OtherZone => $"A {enemy} enemy at {from} cannot get to {to}: the first is in zone {reach.From.Zone} and the second in zone {reach.To.Zone} of the {enemy} enemies. "
                + "pathfinding.map shows where each zone runs; to join them, build a way that the rule of the zone takes, such as lower steps or a ramp that is not steep.",
            _ => $"A {enemy} enemy at {from} can get to {to}: both are in zone {reach.From.Zone} of the {enemy} enemies. The path steps up at most {reach.MaxRise} units and down at most "
                + $"{reach.MaxDrop}, with {reach.Jumps} jumps and {reach.MonkeySwings} monkey swings; the engine checks each step against the limits of the enemy (see engine)."
        };
    }

    private static EnemyPlace PlaceOf(Level level, PathfindingPlace place, bool flipped, string name)
    {
        Room room = RoomLookup.Get(level, place.Room);

        FlipStateOf(level, room, place.Room, flipped);
        CheckSector(place.Room, room, place.X, place.Z, name);
        return new EnemyPlace(room, place.X, place.Z);
    }

    private static void CheckSector(int slot, Room room, int x, int z, string? name = null)
    {
        if (x >= 0 && z >= 0 && x < room.NumXSectors && z < room.NumZSectors)
            return;

        string what = name is null ? "The sector" : $"The sector of {name}";
        throw new CommandInvalidArgumentsException($"{what} ({x}, {z}) is not inside room {slot}, which has the sectors (0, 0)-({room.NumXSectors - 1}, {room.NumZSectors - 1}).");
    }

    // A flip room stands in the level only while the flip maps are on.
    private static bool FlipStateOf(Level level, Room room, int slot, bool? flipped)
    {
        if (room.AlternateBaseRoom is not { } baseRoom)
            return flipped ?? false;

        if (flipped == false)
        {
            throw new CommandInvalidArgumentsException(
                $"Room {slot} is the flip room of room {RoomLookup.GetSlot(level, baseRoom)}: its sectors exist only while the flip maps are on. Pass flipped true, or the base room.");
        }

        return true;
    }

    private static IReadOnlyList<EnemyZone> KindsOf(PathfindingPreview preview, IReadOnlyList<EnemyZone>? kinds)
    {
        if (kinds is null)
            return preview.Zones;

        if (kinds.Count == 0)
            throw new CommandInvalidArgumentsException("The list of kinds is empty. Name at least one kind of enemy, or leave kinds out for every kind of the engine.");

        foreach (EnemyZone kind in kinds)
        {
            if (!preview.Supports(kind))
                throw UnsupportedKind(preview, kind);
        }

        return [.. preview.Zones.Where(kinds.Contains)];
    }

    private static CommandInvalidArgumentsException UnsupportedKind(PathfindingPreview preview, EnemyZone kind)
    {
        string engine = preview.GameVersion == TRVersion.Game.TombEngine ? "TombEngine has" : "The classic engines (TR1 to TR5) have";
        string kinds = string.Join(", ", preview.Zones.Select(static zone => zone.ToString().ToLowerInvariant()));

        return new CommandInvalidArgumentsException($"{engine} no {kind.ToString().ToLowerInvariant()} zone; the kinds of enemy of this level ({preview.GameVersion}) are {kinds}.");
    }
}
