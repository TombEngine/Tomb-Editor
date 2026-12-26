#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using TombLib.LevelData.Analysis.Flybys;
using TombLib.LevelData.Analysis.Placeables;
using TombLib.LevelData.Analysis.Spatial;
using TombLib.LevelData.Analysis.Texturing;
using TombLib.LevelData.SectorEnums;
using TombLib.Utils;

namespace TombLib.LevelData.Analysis.Statistics;

/// <summary>
/// Measures the proportions of a level (<see cref="LevelMeasure"/>): how large its rooms are, how narrow and how high its places, how its floors and ceilings are broken up, and how it is
/// textured and lit. The numbers judge nothing; they are held against the levels of a style (<see cref="StyleNumbers"/>).
/// </summary>
/// <remarks>
/// The level is read with every flip map off. A new number is a member of <see cref="LevelMeasure"/> and a line in <see cref="Measure"/>. The numbers of the styles are measured with
/// this class, so a change of how something is counted asks for them again.
/// </remarks>
public static class LevelProportions
{
    /// <summary>The least floor, in sectors, of a room that counts: a shaft or a doorway of one sector is no room.</summary>
    public const int SmallestRoom = 2;

    /// <summary>A room with more sectors of floor than this is large.</summary>
    public const int LargeRoom = 40;

    /// <summary>The largest width, in sectors, of a narrow place.</summary>
    public const int NarrowWidth = 2;

    /// <summary>The least width, in sectors, of an open place.</summary>
    public const int OpenWidth = 5;

    /// <summary>The least width, in sectors, of a wide place.</summary>
    public const int WideWidth = 10;

    // The tile that a shifted texture wraps in matters only for the fixes that the check offers, which are not asked for here.
    private const int AnyTileSize = 64;

    // Each pair of neighbors is met once, from the side with the lower X or Z.
    private static readonly Direction[] s_onward = [Direction.PositiveX, Direction.PositiveZ];

    private static readonly TextureCheckOptions s_edgesOnly = new(Stretched: false, Scale: false, Turned: false);

    /// <summary>Measures a level.</summary>
    /// <param name="level">The level, with the geometry of its rooms built.</param>
    /// <returns>The numbers.</returns>
    public static LevelNumbers Measure(Level level)
    {
        var space = new LevelSpace(level);
        var places = new FloorPlaces(space);
        ILookup<Room, FloorPlace> floors = places.All.ToLookup(static place => place.Room);
        RoomNumber[] sizes = [.. floors.Where(static floor => floor.Count() >= SmallestRoom).Select(static floor => new RoomNumber(floor.Key, floor.Count(), 1.0))];
        Dictionary<FloorPlace, int> widths = places.All.ToDictionary(static place => place, places.WidthOf);
        (FloorPlace First, FloorPlace Second)[] pairs = [.. places.All.SelectMany(place => PairsOf(places, place))];
        Dictionary<Room, IReadOnlyList<TexturedFace>> faces = space.Rooms.ToDictionary(static room => room, static room => TexturedFaces.Of(room));

        return new LevelNumbers(sizes.Length, level.ExistingRooms.Count(static room => room.AlternateBaseRoom is not null), places.All.Count,
        [
            new(LevelMeasure.UsualRoom, Median(sizes.Select(static room => room.Value)), sizes),
            new(LevelMeasure.LargeRooms, Percent(sizes.Count(static room => room.Value > LargeRoom), sizes.Length), sizes) { RoomLimit = LargeRoom },
            Peak(LevelMeasure.LargestRoom, sizes),
            Share(LevelMeasure.NarrowPlaces, places.All, static place => place.Room, place => widths[place] <= NarrowWidth),
            Share(LevelMeasure.WidePlaces, places.All, static place => place.Room, place => widths[place] >= WideWidth),
            Headroom(LevelMeasure.NarrowHeadroom, places.All.Where(place => widths[place] <= NarrowWidth)),
            Headroom(LevelMeasure.OpenHeadroom, places.All.Where(place => widths[place] >= OpenWidth)),
            Peak(LevelMeasure.LongestWall, places.Walls().Select(static wall => new RoomNumber(wall.Place.Room, wall.Length, 1.0))),
            Share(LevelMeasure.FloorSteps, pairs, static pair => pair.First.Room, static pair => IsStep(pair.First.Column.Floor, pair.Second.Column.Floor)),
            Share(LevelMeasure.CeilingSteps, pairs, static pair => pair.First.Room, static pair => IsStep(pair.First.Column.Ceiling, pair.Second.Column.Ceiling)),
            Pieces(LevelMeasure.LevelFloor, places.LevelPieces(ofCeiling: false)),
            Pieces(LevelMeasure.LevelCeiling, places.LevelPieces(ofCeiling: true)),
            Platforms(places, floors),
            TexturePieces(faces),
            TextureBreaks(faces),
            Lights(level, space, floors, places.All.Count),
            Count(LevelMeasure.AudioTriggers, space, static room => TriggersOf(room, TriggerTargetType.PlayAudio).Count()),
            Count(LevelMeasure.FixedCameras, space, static room => TriggersOf(room, TriggerTargetType.Camera).Count()),
            Whole(LevelMeasure.Flybys, space, FlybySequences.Of(level).Count),
            Count(LevelMeasure.Enemies, space, room => CountOf(room, level.Settings.GameVersion, PlaceableCategory.Enemy)),
            Count(LevelMeasure.Supplies, space, room => CountOf(room, level.Settings.GameVersion, PlaceableCategory.Pickup)),
            Whole(LevelMeasure.Secrets, space, SecretsOf(space).Distinct().Count())
        ]);
    }

    private static IEnumerable<(FloorPlace First, FloorPlace Second)> PairsOf(FloorPlaces places, FloorPlace place)
    {
        foreach (Direction direction in s_onward)
        {
            if (places.Beside(place, direction) is { IsFloor: true } next)
                yield return (place, next);
        }
    }

    // Less than half a click is the slope of a floor and no step.
    private static bool IsStep(float first, float second)
        => Math.Abs(first - second) >= Level.FullClickHeight / 2.0f;

    // The share of the items that something is true of, for the level and for the rooms that the items are in.
    private static LevelNumber Share<T>(LevelMeasure measure, IReadOnlyCollection<T> items, Func<T, Room> roomOf, Func<T, bool> isCounted)
    {
        IEnumerable<RoomNumber> rooms = items.GroupBy(roomOf).Select(room => new RoomNumber(room.Key, Percent(room.Count(isCounted), room.Count()) ?? 0.0, room.Count()));

        return new LevelNumber(measure, Percent(items.Count(isCounted), items.Count), [.. rooms]);
    }

    private static LevelNumber Headroom(LevelMeasure measure, IEnumerable<FloorPlace> places)
    {
        FloorPlace[] all = [.. places];
        IEnumerable<RoomNumber> rooms = all.GroupBy(static place => place.Room).Select(static room => new RoomNumber(room.Key, Median(room.Select(static place => place.Headroom)) ?? 0.0, room.Count()));

        return new LevelNumber(measure, Median(all.Select(static place => place.Headroom)), [.. rooms]);
    }

    // The most that any room has; of several numbers of a room the largest counts.
    private static LevelNumber Peak(LevelMeasure measure, IEnumerable<RoomNumber> numbers)
    {
        RoomNumber[] rooms = [.. numbers.GroupBy(static number => number.Room).Select(static room => room.MaxBy(static number => number.Value)).OfType<RoomNumber>()];

        return new LevelNumber(measure, rooms.Length == 0 ? null : rooms.Max(static room => room.Value), rooms);
    }

    // Half of the area lies in pieces of at most the answered size. A piece over several rooms counts for the room with the most of it.
    private static LevelNumber Pieces(LevelMeasure measure, IEnumerable<IReadOnlyList<FloorPlace>> pieces)
    {
        IReadOnlyList<FloorPlace>[] all = [.. pieces.OrderBy(static piece => piece.Count)];
        int half = (all.Sum(static piece => piece.Count) + 1) / 2;
        int counted = 0;
        double? middle = null;

        foreach (IReadOnlyList<FloorPlace> piece in all)
        {
            counted += piece.Count;

            if (counted < half)
                continue;

            middle = piece.Count;
            break;
        }

        return Peak(measure, all.Select(static piece => new RoomNumber(piece.GroupBy(static place => place.Room).OrderByDescending(static room => room.Count()).First().Key, piece.Count, 1.0)))
            with { Value = middle };
    }

    private static LevelNumber Platforms(FloorPlaces places, ILookup<Room, FloorPlace> floors)
    {
        HashSet<FloorPlace> platforms = [.. places.Platforms()];

        return new LevelNumber(LevelMeasure.Platforms, Percent(platforms.Count, places.All.Count),
            [.. floors.Select(floor => new RoomNumber(floor.Key, Percent(floor.Count(platforms.Contains), floor.Count()) ?? 0.0, floor.Count()))]);
    }

    private static LevelNumber TexturePieces(Dictionary<Room, IReadOnlyList<TexturedFace>> faces)
    {
        int all = Count(faces.Values.SelectMany(static room => room));

        return new LevelNumber(LevelMeasure.TexturePieces, all == 0 ? null : all, [.. faces.Where(static room => room.Value.Count > 0).Select(static room => new RoomNumber(room.Key, Count(room.Value), 1.0))]);

        // Whole pixels: older levels show a piece a fraction of a pixel smaller than it is.
        static int Count(IEnumerable<TexturedFace> shown) => shown.Select(static face =>
        {
            Rectangle2 bounds = face.GetTextureBounds();

            return (face.Texture, MathF.Round(bounds.X0), MathF.Round(bounds.Y0), MathF.Round(bounds.X1), MathF.Round(bounds.Y1));
        }).Distinct().Count();
    }

    // Room by room: an edge between two rooms is left out.
    private static LevelNumber TextureBreaks(Dictionary<Room, IReadOnlyList<TexturedFace>> faces)
    {
        int broken = 0;
        int compared = 0;
        var rooms = new List<RoomNumber>();

        foreach ((Room room, IReadOnlyList<TexturedFace> shown) in faces)
        {
            if (TextureConsistencyCheck.Run(shown, s_edgesOnly, static _ => AnyTileSize).Edges is not { } edges || edges.Count == edges.Uncompared)
                continue;

            int comparedHere = edges.Count - edges.Uncompared;

            broken += comparedHere - edges.Seamless;
            compared += comparedHere;
            rooms.Add(new RoomNumber(room, Percent(comparedHere - edges.Seamless, comparedHere) ?? 0.0, comparedHere));
        }

        return new LevelNumber(LevelMeasure.TextureBreaks, Percent(broken, compared), rooms);
    }

    private static LevelNumber Lights(Level level, LevelSpace space, ILookup<Room, FloorPlace> floors, int floorSectors)
    {
        Dictionary<Room, int> lights = space.Rooms.ToDictionary(static room => room, room => ObjectCounts.Of(room, level.Settings.GameVersion).Lights);

        return new LevelNumber(LevelMeasure.Lights, Percent(lights.Values.Sum(), floorSectors),
            [.. floors.Select(floor => new RoomNumber(floor.Key, Percent(lights[floor.Key], floor.Count()) ?? 0.0, floor.Count()))]);
    }

    // A count over all rooms. No single room makes it large or small, so none is named.
    private static LevelNumber Count(LevelMeasure measure, LevelSpace space, Func<Room, int> countOf)
        => Whole(measure, space, space.Rooms.Sum(countOf));

    private static LevelNumber Whole(LevelMeasure measure, LevelSpace space, int count)
        => new(measure, space.Rooms.Count == 0 ? null : count, []);

    private static IEnumerable<TriggerInstance> TriggersOf(Room room, TriggerTargetType target)
        => room.Triggers.Where(trigger => trigger.TargetType == target);

    private static int CountOf(Room room, TRVersion.Game game, PlaceableCategory category)
        => room.Objects.OfType<MoveableInstance>().Count(moveable => PlaceableCategories.OfMoveable(game, moveable.WadObjectId.TypeId) == category);

    // Several triggers can find one secret, which its number tells.
    private static IEnumerable<ushort> SecretsOf(LevelSpace space)
        => space.Rooms.SelectMany(static room => TriggersOf(room, TriggerTargetType.Secret)).Select(static trigger => trigger.Target).OfType<TriggerParameterUshort>().Select(static secret => secret.Key);

    private static double? Percent(int part, int whole)
        => whole == 0 ? null : Math.Round(100.0 * part / whole, 1);

    private static double? Median(IEnumerable<double> values)
    {
        double[] sorted = [.. values.Order()];

        return sorted.Length == 0 ? null : Math.Round((sorted[(sorted.Length - 1) / 2] + sorted[sorted.Length / 2]) / 2.0, 1);
    }
}
