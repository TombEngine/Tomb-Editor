#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using TombLib.LevelData.Engines;
using TombLib.LevelData.LevelOptions;
using TombLib.Utils;

namespace TombLib.LevelData.Compilers.Pathfinding.Preview;

/// <summary>
/// The enemy pathfinding data of a level as the compiler of its engine would build it, made on demand without a compile: the generator of the compilers
/// (<see cref="PathfindingGenerator"/>) runs on the rooms of the level in the order that compiler numbers them, with the rules of its engine, so the boxes,
/// overlaps and zones are the ones the level file would get.
/// </summary>
/// <remarks>
/// The preview reads the level when it is built and keeps no link to later changes: <see cref="PathfindingPreviewCache"/> builds it again when the level changes.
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

    private PathfindingPreview(TRVersion.Game gameVersion, IReadOnlyList<Room?> rooms, PathfindingRules rules, PathfindingData data)
    {
        GameVersion = gameVersion;
        Rooms = rooms;
        _rules = rules;
        Data = data;
        bool hasWaterZones = EngineSpec.OfOrUnknown(gameVersion).Enemies.HasWaterZones;
        Zones = hasWaterZones ? s_tombEngineZones : s_classicZones;
        _generatedRooms = new HashSet<Room>(data.Rooms, ReferenceEqualityComparer.Instance);
        _inWater = [BoxesInWater(flipped: false, hasWaterZones), BoxesInWater(flipped: true, hasWaterZones)];
        _overlapsTo = new Lazy<ILookup<int, PathfindingOverlap>>(() => data.Overlaps.ToLookup(static overlap => overlap.Box));
    }

    /// <summary>Gets the game version the data was built for.</summary>
    public TRVersion.Game GameVersion { get; }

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

    /// <summary>Builds the pathfinding data of a level.</summary>
    /// <param name="level">The level.</param>
    /// <returns>The data, as the compiler of the engine of the level would build it.</returns>
    public static PathfindingPreview Build(Level level)
        => Build(level, RoomsInEngineOrder(level));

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

    /// <summary>Builds the pathfinding data of a level from its rooms in the order the engine numbers them.</summary>
    internal static PathfindingPreview Build(Level level, IReadOnlyList<Room?> rooms)
    {
        // The rooms are copied: the list of the level is the array the level keeps, and it changes with the level.
        Room?[] order = [.. rooms];
        TRVersion.Game version = level.Settings.GameVersion;
        PathfindingRules rules = PathfindingRules.ForGame(version);
        PathfindingData data = PathfindingGenerator.Generate(order, rules, new SilentReporter());

        return new PathfindingPreview(version, order, rules, data);
    }

    private bool[] BoxesInWater(bool flipped, bool leavesOutShallow)
    {
        var inWater = new bool[Data.Boxes.Count];

        foreach (Room room in _generatedRooms.Where(room => room.Properties.Type == RoomType.Water && RoomIn(room, flipped) == room))
        {
            for (int x = 0; x < room.NumXSectors; x++)
            {
                for (int z = 0; z < room.NumZSectors; z++)
                {
                    int box = Data.SectorBox(room, x, z);

                    if (box != PathfindingData.NoBox && (Data.Boxes[box].Water || !leavesOutShallow))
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
