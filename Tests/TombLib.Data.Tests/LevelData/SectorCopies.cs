using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Threading;
using TestSupport;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.IO;
using TombLib.LevelData.RoomEditing;
using TombLib.LevelData.SectorEnums;
using TombLib.Utils;

namespace TombLib.Data.Tests.LevelData;

/// <summary>
/// Everything in the level data that makes a sector out of another one, done to rooms with random shapes and textures (<see cref="RandomRooms"/>), as text: the shape of each sector that comes
/// out, its flags and its textures in their order.
/// </summary>
/// <remarks>The engine catalogs must be loaded.</remarks>
internal static class SectorCopies
{
    private const int Size = RandomRooms.Size;

    /// <summary>Does each way to copy, change or restore the sectors of a room to rooms of its own.</summary>
    /// <param name="seed">The seed of the rooms.</param>
    /// <returns>The name of each way and a line for each sector that comes out.</returns>
    public static IEnumerable<(string Way, IReadOnlyList<string> Sectors)> Run(int seed)
    {
        yield return Sectors(seed, "copy a sector", static (_, sector, _) => sector.Clone());
        yield return Sectors(seed, "a new sector takes over the geometry", static (rooms, sector, _) => ReplacedBy(new Sector(0, Room.DefaultHeight), rooms.Level, sector));
        yield return Sectors(seed, "a sector takes over the geometry of another", static (rooms, sector, other) => ReplacedBy(other, rooms.Level, sector));

        yield return Sectors(seed, "a sector takes over the geometry in a level that lacks a texture", static (rooms, sector, other) =>
        {
            rooms.Level.Settings.Textures.RemoveAt(1);
            Sector replaced = ReplacedBy(other, rooms.Level, sector);
            rooms.Level.Settings.Textures.Add((LevelTexture)rooms.Pictures[1]);
            return replaced;
        });

        yield return Sectors(seed, "a border wall takes over the geometry", static (rooms, sector, other) =>
        {
            other.Type = SectorType.BorderWall;
            return ReplacedBy(other, rooms.Level, sector);
        });

        yield return Sectors(seed, "copy a mirrored sector", static (_, sector, _) => Mirrored(sector).Clone());
        yield return Sectors(seed, "a new sector takes over the geometry of a mirrored one", static (rooms, sector, _) => ReplacedBy(new Sector(0, Room.DefaultHeight), rooms.Level, Mirrored(sector)));

        yield return Sectors(seed, "an edit is taken back", static (rooms, sector, other) =>
        {
            Sector before = sector.Clone();
            sector.ReplaceGeometry(rooms.Level, other);
            sector.ReplaceGeometry(rooms.Level, before);
            return sector;
        });

        foreach ((string name, RectTransformation transformation) in Transformations())
        {
            yield return Edit(seed, $"{name} a room", rooms => rooms.Level.TransformRooms([rooms.First], transformation));

            foreach (bool onlyFloor in new[] { true, false })
            {
                yield return Edit(seed, $"{name} the {(onlyFloor ? "floors" : "ceilings")}", rooms =>
                {
                    for (int x = 0; x < Size; x++)
                    {
                        for (int z = 0; z < Size; z++)
                            Transform(rooms.First, x, z, transformation, onlyFloor);
                    }

                    return [rooms.First];
                });
            }
        }

        yield return Edit(seed, "copy a room", static rooms => [RoomCopy.Create(rooms.First, rooms.Level)]);
        yield return Edit(seed, "copy a room as its flip room", static rooms => [RoomCopy.Create(rooms.First, rooms.Level, static instance => instance.CopyToAlternateRooms)]);

        foreach (RectangleInt2 area in new RectangleInt2[] { new(1, 1, 3, 4), new(-1, 0, 5, 4) })
        {
            yield return Edit(seed, $"resize a room to {area}", rooms =>
            {
                RoomArea.Resize(rooms.First, rooms.Level, area);
                return [rooms.First];
            });
        }

        foreach (RectangleInt2 area in new RectangleInt2[] { new(0, 0, 2, 4), new(2, 0, 4, 4), new(0, 0, 4, 2), new(0, 2, 4, 4), new(1, 1, 3, 3) })
            yield return Edit(seed, $"split a room at {area}", rooms => [rooms.First, RoomSplit.Split(rooms.First, rooms.Level, area)]);

        yield return Edit(seed, "a change of rooms is taken back", static rooms =>
        {
            RoomStructureSnapshot before = RoomStructureSnapshot.Capture(rooms.Level, [rooms.First]);

            for (int x = 0; x < Size; x++)
            {
                for (int z = 0; z < Size; z++)
                {
                    rooms.First.Sectors[x, z].ReplaceGeometry(rooms.Level, rooms.Second.Sectors[x, z]);
                    Transform(rooms.First, x, z, new RectTransformation { QuadrantRotation = 1 }, onlyFloor: null);
                }
            }

            before.Restore();
            return [rooms.First];
        });

        yield return Edit(seed, "save and load a level", static rooms =>
        {
            using var stream = new MemoryStream();
            Prj2Writer.SaveToPrj2(stream, rooms.Level);
            stream.Position = 0;

            Level loaded = Prj2Loader.LoadFromPrj2("copies.prj2", stream, new CollectingProgressReporter(), CancellationToken.None, new Prj2Loader.Settings());

            // The loaded level has pictures of its own.
            rooms.Pictures = loaded.Settings.Textures;
            return [.. loaded.ExistingRooms];
        });
    }

    private static (string Way, IReadOnlyList<string> Sectors) Sectors(int seed, string way, Func<Rooms, Sector, Sector, Sector> make)
    {
        Rooms rooms = Create(seed);

        return (way, [.. rooms.First.Sectors.Cast<Sector>().Zip(rooms.Second.Sectors.Cast<Sector>(), (sector, other) => Text(make(rooms, sector, other), rooms.Pictures)).ToArray()]);
    }

    private static (string Way, IReadOnlyList<string> Sectors) Edit(int seed, string way, Func<Rooms, IReadOnlyList<Room>> edit)
    {
        Rooms rooms = Create(seed);
        IReadOnlyList<Room> edited = edit(rooms);

        return (way, [.. edited.SelectMany(room => room.Sectors.Cast<Sector>()).Select(sector => Text(sector, rooms.Pictures))]);
    }

    private static Sector ReplacedBy(Sector sector, Level level, Sector replacement)
    {
        sector.ReplaceGeometry(level, replacement);
        return sector;
    }

    // The walls count as triangles, which makes of the texture of a whole square one that crosses itself.
    private static Sector Mirrored(Sector sector)
    {
        sector.Transform(new RectTransformation { MirrorX = true }, oldFaceIsTriangle: static _ => FaceShape.Triangle);
        return sector;
    }

    private static void Transform(Room room, int x, int z, RectTransformation transformation, bool? onlyFloor)
        => room.Sectors[x, z].Transform(transformation, onlyFloor, face => room.GetFaceShape(x, z, face), face => room.Plain.IsCutAlongXEqualsZ(x, z, face));

    private static IEnumerable<(string Name, RectTransformation Transformation)> Transformations()
    {
        for (int quarters = 1; quarters < 4; quarters++)
            yield return ($"turn {quarters * 90} degrees", new RectTransformation { QuadrantRotation = quarters });

        for (int quarters = 0; quarters < 4; quarters++)
            yield return ($"mirror and turn {quarters * 90} degrees", new RectTransformation { MirrorX = true, QuadrantRotation = quarters });
    }

    private static string Text(Sector sector, IReadOnlyList<Texture> pictures)
        => $"{SectorText.Describe(sector)}, flags {(int)sector.Flags}{(sector.ForceFloorSolid ? " solid" : string.Empty)}, textures {SectorText.DescribeTextures(sector, pictures)}";

    // Two rooms that stand apart, built once, so that their faces have shapes.
    private static Rooms Create(int seed)
    {
        Level level = Level.CreateSimpleLevel(TRVersion.Game.TR4);
        level.Rooms[0] = null;
        LevelTexture[] pictures = [new LevelTexture(level.Settings, "first.png"), new LevelTexture(level.Settings, "second.png")];
        level.Settings.Textures.AddRange(pictures);

        var random = new RandomRooms(seed, maxSplits: 2);
        Room first = random.Create(level, 10, 10);
        Room second = random.Create(level, 30, 10);

        foreach (Sector sector in first.Sectors.Cast<Sector>().Concat(second.Sectors.Cast<Sector>()))
        {
            sector.Flags = (SectorFlags)random.OneOf(0, 0, 1, 34, 68, 511);
            sector.ForceFloorSolid = random.OneOf(false, false, true);
            random.Texture(sector, pictures);
        }

        first.Rebuild(relight: false);
        second.Rebuild(relight: false);

        return new Rooms(level, first, second, pictures);
    }

    private sealed class Rooms(Level level, Room first, Room second, IReadOnlyList<Texture> pictures)
    {
        public Level Level { get; } = level;

        public Room First { get; } = first;

        public Room Second { get; } = second;

        public IReadOnlyList<Texture> Pictures { get; set; } = pictures;
    }
}
