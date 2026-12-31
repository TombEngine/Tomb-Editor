#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using TombLib.LevelData.Engines;
using TombLib.LevelData.LevelOptions;
using TombLib.Utils;
using TombLib.Wad.Catalog;

namespace TombLib.LevelData.Compilers.Pathfinding.Preview;

/// <summary>
/// The enemy pathfinding data of a level as the compiler of its engine would build it, made on demand without a compile: the generator of the compilers
/// (<see cref="PathfindingGenerator"/>) runs on the rooms of the level in the order that compiler numbers them, with the rules of its engine, so the boxes,
/// overlaps and zones are the ones the level file would get.
/// </summary>
/// <remarks>
/// The preview keeps no link to later changes of the level. Where the level goes on changing during the build, a <see cref="PathfindingSnapshot"/> builds it on another thread.
/// Box heights are read in world units with Y up (<see cref="FloorOf"/>), whatever unit the engine stores.
/// </remarks>
public sealed class PathfindingPreview
{
    private static readonly EnemyZone[] s_classicZones = [EnemyZone.Skeleton, EnemyZone.Basic, EnemyZone.Crocodile, EnemyZone.Human, EnemyZone.Flyer];
    private static readonly EnemyZone[] s_tombEngineZones = [EnemyZone.Skeleton, EnemyZone.Basic, EnemyZone.Water, EnemyZone.Amphibious, EnemyZone.Human, EnemyZone.Flyer];

    private readonly PathfindingRules _rules;
    private readonly HashSet<Room> _generatedRooms;
    private readonly bool[][] _inWater;
    private readonly Lazy<ILookup<int, PathfindingOverlap>> _overlapsTo;

    // The rooms and the data are those of the level, not of the copy that the data was built from; which boxes are in water comes from the copy.
    private PathfindingPreview(TRVersion.Game gameVersion, ulong stamp, IReadOnlyList<Room?> rooms, PathfindingRules rules, PathfindingData data, bool[][] inWater, IReadOnlyList<PathfindingWarning> warnings)
    {
        GameVersion = gameVersion;
        Stamp = stamp;
        Rooms = rooms;
        _rules = rules;
        Data = data;
        Zones = HasWaterZones(gameVersion) ? s_tombEngineZones : s_classicZones;
        _generatedRooms = new HashSet<Room>(data.Rooms, ReferenceEqualityComparer.Instance);
        _inWater = inWater;
        Warnings = warnings;
        _overlapsTo = new Lazy<ILookup<int, PathfindingOverlap>>(() => data.Overlaps.ToLookup(static overlap => overlap.Box));
    }

    /// <summary>Gets the game version the data was built for.</summary>
    public TRVersion.Game GameVersion { get; }

    /// <summary>Gets the stamp of what the data was built from (<see cref="PathfindingInputStamp"/>).</summary>
    internal ulong Stamp { get; }

    /// <summary>Gets the rooms in the order the compiler numbers them, empty slots included; the order decides the box numbers.</summary>
    internal IReadOnlyList<Room?> Rooms { get; }

    /// <summary>Gets the boxes, overlaps and zones.</summary>
    public PathfindingData Data { get; }

    /// <summary>Gets the kinds of enemy that get zones in the engine of the level, in the order the level stores them.</summary>
    public IReadOnlyList<EnemyZone> Zones { get; }

    /// <summary>
    /// Gets a value that says whether the boxes reached the box limit of the engine; the generator then stops and builds no overlaps, every box has a zone of its own, and no box is marked for the
    /// flipped state. In TR3 to TR5 the last box is lost besides: its number means no box in the level file, so its sectors have none in the game.
    /// </summary>
    public bool BoxLimitReached
        => Data.Boxes.Count >= _rules.BoxLimit;

    /// <summary>Gets a value that says whether the overlaps reached the overlap limit of the engine; the generator then stops adding them.</summary>
    public bool OverlapLimitReached
        => Data.Overlaps.Count >= _rules.OverlapLimit;

    /// <summary>Gets what is wrong with the data, for which the level compilers have warnings of their own. Enemies do not find their ways there, or the game can crash.</summary>
    public IReadOnlyList<PathfindingWarning> Warnings { get; }

    /// <summary>Builds the pathfinding data of a level. Nothing may change the level meanwhile; <see cref="PathfindingSnapshot"/> is the way to build it where something can.</summary>
    /// <param name="level">The level.</param>
    /// <returns>The data, as the compiler of the engine of the level would build it.</returns>
    public static PathfindingPreview Build(Level level)
        => PathfindingSnapshot.Take(level).Build();

    /// <summary>Gets the rooms of a level in the order the compiler of its engine numbers them: rearranged for the classic engines, as they are for TombEngine.</summary>
    /// <param name="level">The level.</param>
    internal static IReadOnlyList<Room?> RoomsInEngineOrder(Level level)
        => level.Settings.Engine.Options.IsUsed(LevelOption.RearrangeVerticalRooms) ? level.GetRearrangedRooms() : level.Rooms;

    /// <summary>
    /// Gets the room whose sectors stand at the place of a room while the flip maps are off or on: the flip room of a base room while they are on, the base
    /// room of a flip room while they are off, otherwise the room itself.
    /// </summary>
    /// <param name="room">The base room or flip room.</param>
    /// <param name="flipped">Whether the flip maps are on.</param>
    public static Room RoomIn(Room room, bool flipped)
    {
        if (flipped && room.AlternateRoom is not null)
            return room.AlternateRoom;

        if (!flipped && room.AlternateBaseRoom is not null)
            return room.AlternateBaseRoom;

        return room;
    }

    /// <summary>
    /// Gets the zone of a box for a kind of enemy. An enemy that keeps to its zone never gets to a box with another zone; whether it gets to a box with the same one, its own limits decide
    /// (<see cref="EnemyReach"/>). Zones start at 1.
    /// </summary>
    /// <param name="zone">The kind of enemy, one of <see cref="Zones"/>.</param>
    /// <param name="flipped">Whether the flip maps are on.</param>
    /// <param name="box">The index of the box.</param>
    /// <exception cref="ArgumentOutOfRangeException">The engine of the level has no zone for that kind of enemy.</exception>
    public int ZoneOf(EnemyZone zone, bool flipped, int box)
        => Data.Zone(EngineIndexOf(zone), flipped, box);

    /// <summary>
    /// Gets the box of a sector, or <see cref="PathfindingData.NoBox"/> when the sector is in no box, or when the room was not in the level or had another size when the preview was built.
    /// </summary>
    /// <param name="room">The room, as it stands in the level (a flip room has sectors of its own).</param>
    /// <param name="x">The sector on X, in the room.</param>
    /// <param name="z">The sector on Z, in the room.</param>
    public int BoxAt(Room room, int x, int z)
    {
        if (!_generatedRooms.Contains(room) || Data.SizeOf(room) != (room.NumXSectors, room.NumZSectors))
            return PathfindingData.NoBox;

        if (x < 0 || z < 0 || x >= room.NumXSectors || z >= room.NumZSectors)
            return PathfindingData.NoBox;

        return Data.SectorBox(room, x, z);
    }

    /// <summary>Gets the floor of a box in world units, Y up.</summary>
    /// <param name="box">The box.</param>
    public int FloorOf(PathfindingBox box)
        => _rules.WorldUnits(box.Height);

    /// <summary>Gets a value that says whether a box exists while the flip maps are off or on.</summary>
    /// <param name="box">The index of the box.</param>
    /// <param name="flipped">Whether the flip maps are on.</param>
    public bool Exists(int box, bool flipped)
        => flipped ? Data.Boxes[box].Flipped : Data.Boxes[box].Unflipped;

    /// <summary>
    /// Gets a value that says whether an enemy that stands in a box is in water: in a water room, and in TombEngine only where the water is not shallow. <see cref="PathfindingBox.Water"/> does not
    /// say it for the classic engines, whose boxes at the bottom of a pool can count for the dry room above.
    /// </summary>
    /// <param name="box">The index of the box.</param>
    /// <param name="flipped">Whether the flip maps are on.</param>
    public bool IsInWater(int box, bool flipped)
        => _inWater[flipped ? 1 : 0][box];

    /// <summary>Gets the overlaps that lead to a box: the boxes they belong to are those that an enemy can step into from it.</summary>
    /// <param name="box">The index of the box.</param>
    public IEnumerable<PathfindingOverlap> OverlapsTo(int box)
        => _overlapsTo.Value[box];

    /// <summary>Gets the overlaps of a box: the boxes they lead to are those that an enemy can step into it from.</summary>
    /// <param name="box">The index of the box.</param>
    public IEnumerable<PathfindingOverlap> OverlapsOf(int box)
    {
        int first = Data.Boxes[box].OverlapIndex;

        if (first == PathfindingBox.NoOverlaps)
            yield break;

        for (int index = first; index < Data.Overlaps.Count; index++)
        {
            yield return Data.Overlaps[index];

            if (Data.Overlaps[index].End)
                yield break;
        }
    }

    /// <summary>Builds the pathfinding data from copies of the rooms of a level.</summary>
    /// <param name="version">The game version of the level.</param>
    /// <param name="stamp">The stamp of the copies.</param>
    /// <param name="copies">The copies in the order the engine numbers the rooms.</param>
    /// <param name="roomOf">Gets the room of the level for each copy.</param>
    /// <param name="cancellationToken">Ends the build early.</param>
    internal static PathfindingPreview Build(TRVersion.Game version, ulong stamp, IReadOnlyList<Room?> copies, IReadOnlyDictionary<Room, Room> roomOf, CancellationToken cancellationToken)
    {
        PathfindingRules rules = PathfindingRules.ForGame(version);
        PathfindingData data = PathfindingGenerator.Generate(copies, rules, new SilentReporter(), cancellationToken);
        bool leavesOutShallow = HasWaterZones(version);
        bool[][] inWater = [BoxesInWater(data, flipped: false, leavesOutShallow), BoxesInWater(data, flipped: true, leavesOutShallow)];
        Room?[] rooms = [.. copies.Select(copy => copy is null ? null : roomOf[copy])];

        PathfindingWarning[] warnings = [.. FindWarnings(version, rules, data).Select(warning => warning with { Room = warning.Room is null ? null : roomOf[warning.Room] })];

        return new PathfindingPreview(version, stamp, rooms, rules, data.For(roomOf), inWater, warnings);
    }

    private static IEnumerable<PathfindingWarning> FindWarnings(TRVersion.Game version, PathfindingRules rules, PathfindingData data)
    {
        foreach (PathfindingPortalLoop loop in data.PortalLoops)
            yield return new PathfindingWarning(PathfindingWarningKind.PortalLoop, loop.Room, loop.Sector);

        foreach (Room room in data.Rooms.Where(static room => room.Position.X < 0 || room.Position.Z < 0))
            yield return new PathfindingWarning(PathfindingWarningKind.RoomOutsideMap, room);

        if (data.Boxes.Count < EngineSpec.OfOrUnknown(version).LimitOf(Limit.BoxMinCount))
            yield return new PathfindingWarning(PathfindingWarningKind.TooFewBoxes);

        if (data.Boxes.Count >= rules.BoxLimit)
            yield return new PathfindingWarning(PathfindingWarningKind.TooManyBoxes);

        if (data.Overlaps.Count >= rules.OverlapLimit)
            yield return new PathfindingWarning(PathfindingWarningKind.TooManyOverlaps);
    }

    private static bool HasWaterZones(TRVersion.Game version)
        => EngineSpec.OfOrUnknown(version).Enemies.HasWaterZones;

    private static bool[] BoxesInWater(PathfindingData data, bool flipped, bool leavesOutShallow)
    {
        var inWater = new bool[data.Boxes.Count];

        foreach (Room room in data.Rooms.Where(room => room.Properties.Type == RoomType.Water && RoomIn(room, flipped) == room))
        {
            for (int x = 0; x < room.NumXSectors; x++)
            {
                for (int z = 0; z < room.NumZSectors; z++)
                {
                    int box = data.SectorBox(room, x, z);

                    if (box != PathfindingData.NoBox && (data.Boxes[box].Water || !leavesOutShallow))
                        inWater[box] = true;
                }
            }
        }

        return inWater;
    }

    private int EngineIndexOf(EnemyZone zone)
    {
        for (int index = 0; index < Zones.Count; index++)
        {
            if (Zones[index] == zone)
                return index;
        }

        throw new ArgumentOutOfRangeException(nameof(zone), zone, $"The engine of {GameVersion} has no {zone} zone; its zones are {string.Join(", ", Zones)}.");
    }

    // The compiler reports the portals that the generator cannot follow; a preview is built too often for that.
    private sealed class SilentReporter : IProgressReporter
    {
        public void ReportWarn(string message) { }

        public void ReportInfo(string message) { }

        public void ReportProgress(float progress, string message) { }

        public void RaiseDialog(IDialogDescription description) { }
    }
}
