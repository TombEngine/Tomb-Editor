using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using TestSupport;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.Analysis;
using TombLib.LevelData.RoomEditing;
using TombLib.LevelData.SectorEditing;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorStructs;
using TombLib.Utils;
using TombLib.Wad;

namespace TombLib.Data.Tests.LevelData;

/// <summary>
/// What the level data makes of edits of ordinary rooms, as text: heights of sectors that are moved, stepped, joined and turned, whole rooms that are turned, mirrored, resized, split and
/// copied, the baked light of rooms, and the answers about slopes, neighbors and portals. The rooms have slopes, extra splits, walls, textures, portals and objects, and no diagonal splits.
/// </summary>
/// <remarks>The engine catalogs must be loaded. The same rooms are made on every machine; colors are written with three decimals, because a sine can differ in its last bit.</remarks>
internal static class RoomOperations
{
    private const int Click = Level.FullClickHeight;
    private const int Size = 8;
    private const int RoomsPerOperation = 3;

    // More than an edit moves, so that a split is never level with the floor or the ceiling.
    private const int SplitDistance = 5;

    private static readonly SectorVerticalPart[] s_parts = [SectorVerticalPart.QA, SectorVerticalPart.WS, SectorVerticalPart.Floor2, SectorVerticalPart.Ceiling2];
    private static readonly SectorEdge[] s_corners = [SectorEdge.XnZp, SectorEdge.XpZp, SectorEdge.XpZn, SectorEdge.XnZn];

    private static readonly SectorFace[] s_faces =
    [
        SectorFace.Floor, SectorFace.Floor_Triangle2, SectorFace.Ceiling, SectorFace.Ceiling_Triangle2,
        SectorFace.Wall_PositiveX_QA, SectorFace.Wall_PositiveX_Middle, SectorFace.Wall_PositiveX_WS, SectorFace.Wall_PositiveX_Floor2, SectorFace.Wall_PositiveX_Ceiling2,
        SectorFace.Wall_NegativeX_QA, SectorFace.Wall_NegativeX_Middle, SectorFace.Wall_NegativeX_WS, SectorFace.Wall_NegativeX_Floor2, SectorFace.Wall_NegativeX_Ceiling2,
        SectorFace.Wall_PositiveZ_QA, SectorFace.Wall_PositiveZ_Middle, SectorFace.Wall_PositiveZ_WS, SectorFace.Wall_PositiveZ_Floor2, SectorFace.Wall_PositiveZ_Ceiling2,
        SectorFace.Wall_NegativeZ_QA, SectorFace.Wall_NegativeZ_Middle, SectorFace.Wall_NegativeZ_WS, SectorFace.Wall_NegativeZ_Floor2, SectorFace.Wall_NegativeZ_Ceiling2
    ];

    /// <summary>Runs every operation on rooms of its own and writes a line for each.</summary>
    public static string Describe()
        => string.Join("\n", SectorEdits().Concat(RoomEdits()).Concat(Light()).Append(Answers()));

    private static IEnumerable<string> SectorEdits()
    {
        foreach (SectorVerticalPart part in s_parts)
        {
            foreach (int clicks in new[] { 1, -1, 3 })
            {
                yield return ForParts($"move {part} by {clicks} clicks", part, (room, x, z) => SectorHeights.Raise(room, x, z, part, clicks * Click));
                yield return ForParts($"move {part} by {clicks} clicks as a step", part, (room, x, z) => SectorHeights.RaiseStepWise(room, x, z, part, false, clicks * Click));

                foreach (SectorEdge corner in s_corners)
                    yield return ForParts($"move the corner {corner} of {part} by {clicks} clicks", part, (room, x, z) => SectorHeights.ChangeCorner(room, x, z, part, corner, clicks * Click));
            }
        }

        yield return ForSectors("join heights that cross", (room, x, z) =>
        {
            room.Sectors[x, z].SetHeight(SectorVerticalPart.QA, SectorEdge.XpZp, 20 * Click);
            room.Sectors[x, z].SetHeight(SectorVerticalPart.WS, SectorEdge.XnZn, -2 * Click);
            room.Sectors[x, z].FixHeights();
        });

        yield return ForSectors("join one corner of the floor", (room, x, z) =>
        {
            room.Sectors[x, z].SetHeight(SectorVerticalPart.QA, SectorEdge.XnZp, 20 * Click);
            room.Sectors[x, z].FixHeight(SectorEdge.XnZp, SectorVerticalPart.QA, Click);
        });

        yield return ForSectors("add splits that are level with the floor and the ceiling in a corner", (room, x, z) =>
        {
            foreach (SectorVerticalPart part in new[] { SectorVerticalPart.Floor2, SectorVerticalPart.Ceiling2 })
            {
                if (room.Sectors[x, z].IsValidNextSplit(part))
                    room.Sectors[x, z].SetHeight(part, SectorEdge.XnZn, room.Sectors[x, z].GetHeight(part == SectorVerticalPart.Floor2 ? SectorVerticalPart.QA : SectorVerticalPart.WS, SectorEdge.XnZn));
            }
        });

        foreach (bool? onlyFloor in new bool?[] { null, true, false })
        {
            foreach ((string name, RectTransformation turn) in Turns())
                yield return ForSectors($"{name} {(onlyFloor is null ? "sectors" : onlyFloor.Value ? "floors" : "ceilings")}",
                    (room, x, z) => room.Sectors[x, z].Transform(turn, onlyFloor, face => room.GetFaceShape(x, z, face)));
        }

        yield return ForRooms("take over the sectors of another room", (level, room, other) =>
        {
            foreach ((int x, int z) in Inside(room))
                room.Sectors[x, z].ReplaceGeometry(level, other.Sectors[z, x]);

            return [room];
        });

        yield return ForRooms("move floors and ceilings through portals", (_, room, other) =>
        {
            for (int z = 1; z < Size - 1; z++)
            {
                SectorHeights.ChangeGridPoint(room, Size - 1, z, SectorVerticalPart.QA, Click, new RectangleInt2(1, 1, 2, 2));
                SectorHeights.ChangeGridPoint(room, Size - 1, z, SectorVerticalPart.WS, -Click, new RectangleInt2(1, 1, 2, 2));
            }

            return [room, other];
        });
    }

    private static IEnumerable<string> RoomEdits()
    {
        foreach ((string name, RectTransformation turn) in Turns())
        {
            yield return ForRooms(name + " one room", (level, room, _) => level.TransformRooms([room], turn));
            yield return ForRooms(name + " two rooms", (level, room, other) => level.TransformRooms([room, other], turn));
        }

        (string Name, RectangleInt2 Area, bool? UseFloor)[] sizes =
        [
            ("cut a room", new RectangleInt2(1, 2, 5, 6), false), ("cut a room and keep the floor", new RectangleInt2(1, 2, 5, 6), true),
            ("enlarge a room", new RectangleInt2(-2, -1, 9, 8), true), ("enlarge a room with walls", new RectangleInt2(0, 0, 10, 7), false),
        ];

        foreach (var (name, area, useFloor) in sizes)
        {
            yield return ForRooms(name, (level, room, _) =>
            {
                RoomArea.Resize(room, level, area, Click, 14 * Click, useFloor);
                return [room];
            });
        }

        RectangleInt2[] halves = [new(0, 0, 4, 7), new(3, 0, 7, 7), new(0, 0, 7, 4), new(0, 3, 7, 7), new(2, 2, 5, 5)];

        foreach (RectangleInt2 area in halves)
            yield return ForRooms($"split a room at {area.X0} {area.Y0} {area.X1} {area.Y1}", (level, room, _) => [room, RoomSplit.Split(room, level, area)]);

        yield return ForRooms("copy a room", (level, room, _) => [RoomCopy.Create(room, level)]);
        yield return ForRooms("move a room to its floor", (_, room, _) =>
        {
            foreach ((int x, int z) in Inside(room))
                SectorHeights.Raise(room, x, z, SectorVerticalPart.QA, 2 * Click);

            room.NormalizeRoomY();
            return [room];
        });
    }

    private static IEnumerable<string> Light()
    {
        foreach (LightType type in new[] { LightType.Point, LightType.Shadow, LightType.Spot, LightType.Sun, LightType.Effect, LightType.FogBulb })
        {
            foreach (bool highQuality in new[] { false, true })
            {
                yield return ForRooms($"light a room by {type}{(highQuality ? " in high quality" : string.Empty)}", (level, room, other) =>
                {
                    AddLight(level, room, type);
                    AddLight(level, other, type);
                    room.Rebuild(relight: true, highQuality);
                    other.Rebuild(relight: true, highQuality);
                    return [room, other];
                }, withColors: true);
            }
        }
    }

    private static void AddLight(Level level, Room room, LightType type)
        => room.AddObject(level, new LightInstance(type)
        {
            Position = new Vector3(3.5f, 9.0f, 2.5f) * new Vector3(Level.SectorSizeUnit, Click, Level.SectorSizeUnit),
            Color = new Vector3(1.0f, 0.8f, 0.6f),
            Intensity = type == LightType.Shadow ? -0.7f : 0.7f,
            Quality = LightQuality.High,
            InnerRange = 1.0f,
            OuterRange = 4.0f,
            InnerAngle = 30.0f,
            OuterAngle = 60.0f,
            RotationX = 50.0f,
            RotationY = 70.0f
        });

    // What the rooms answer about their shape, for every sector.
    private static string Answers()
    {
        var lines = new List<string>();

        for (int seed = 0; seed < RoomsPerOperation; seed++)
        {
            (_, Room room, _) = Create(seed);

            foreach ((int x, int z) in Inside(room))
            {
                RoomConnectionInfo floor = PortalConnections.OfFloor(room, new VectorInt2(x, z));
                RoomConnectionInfo ceiling = PortalConnections.OfCeiling(room, new VectorInt2(x, z));
                RoomSectorPair lowest = room.ProbeLowestSector(x, z);
                RoomSectorPair behind = room.GetSectorTryThroughPortal(x + 1, z);
                var area = new RectangleInt2(x, z, x, z);

                lines.Add(string.Join(" ", x, z, IllegalSlopes.IsAt(room, x, z), room.GetHighestCorner(area), room.GetLowestCorner(area), ExtraSplits.GetHighestNeighborCeiling(room, x, z), ExtraSplits.GetLowestNeighborFloor(room, x, z),
                    floor.AnyType, floor.TraversableType, ceiling.AnyType, ceiling.TraversableType, lowest.SectorPosition, behind.SectorPosition,
                    string.Join(",", ExtraSplits.GetValidFloorSplits(room, x, z)), string.Join(",", ExtraSplits.GetValidCeilingSplits(room, x, z)),
                    string.Join(",", room.Sectors[x, z].GetFloorTriangleNormals().Select(Text))));
            }
        }

        return "answers about sectors: " + TextChecksum.OfLines(lines);
    }

    private static IEnumerable<(string Name, RectTransformation Turn)> Turns()
    {
        for (int quarters = 1; quarters < 4; quarters++)
            yield return ($"turn by {quarters * 90} degrees", new RectTransformation { QuadrantRotation = quarters });

        yield return ("mirror", new RectTransformation { MirrorX = true });
        yield return ("mirror and turn by 180 degrees", new RectTransformation { MirrorX = true, QuadrantRotation = 2 });
    }

    // Runs an edit of a floor, a ceiling or a split. A sector without the split is left out, because the edit would make one that is level with the floor or the ceiling.
    private static string ForParts(string name, SectorVerticalPart part, Action<Room, int, int> edit)
        => ForSectors(name, (room, x, z) =>
        {
            Sector sector = room.Sectors[x, z];
            bool hasPart = part switch { SectorVerticalPart.Floor2 => sector.ExtraFloorSplits.Count > 0, SectorVerticalPart.Ceiling2 => sector.ExtraCeilingSplits.Count > 0, _ => true };

            if (hasPart)
                edit(room, x, z);
        });

    private static string ForSectors(string name, Action<Room, int, int> edit)
        => ForRooms(name, (_, room, _) =>
        {
            foreach ((int x, int z) in Inside(room))
                edit(room, x, z);

            return [room];
        });

    private static string ForRooms(string name, Func<Level, Room, Room, IReadOnlyList<Room>> edit, bool withColors = false)
    {
        var sectors = new List<string>();
        var faces = new List<string>();
        var objects = new List<string>();

        for (int seed = 0; seed < RoomsPerOperation; seed++)
        {
            (Level level, Room room, Room other) = Create(seed);

            foreach (Room result in edit(level, room, other))
            {
                // An edit that lights the rooms has built them already.
                if (!withColors)
                    result.Rebuild(relight: false);

                sectors.Add(FormattableString.Invariant($"{result.Position} {result.NumXSectors} {result.NumZSectors}"));

                for (int x = 0; x < result.NumXSectors; x++)
                {
                    for (int z = 0; z < result.NumZSectors; z++)
                        sectors.Add(Text(result.Sectors[x, z]));
                }

                faces.AddRange(Faces(result, withColors));
                objects.AddRange(result.AnyObjects.Select(Text).OrderBy(static line => line, StringComparer.Ordinal));
            }
        }

        return $"{name}: sectors {TextChecksum.OfLines(sectors)}, faces {TextChecksum.OfLines(faces)}, objects {TextChecksum.OfLines(objects)}";
    }

    private static IEnumerable<string> Faces(Room room, bool withColors)
    {
        RoomFaces faces = room.Drawn;

        foreach (RoomFace face in faces.SortedFaces)
        {
            SectorFaceIdentity identity = face.SectorFace();

            for (int i = face.FirstVertex; i < face.FirstVertex + face.VertexCount; i++)
            {
                string color = withColors ? Text(faces.Colors[i]) : string.Empty;
                Vector2 uv = faces.EditorCoordinates[i];

                yield return FormattableString.Invariant($"{identity.Position} {identity.Face} {Text(faces.Positions[i])} {uv.X:0.###} {uv.Y:0.###} {color}");
            }
        }
    }

    // Two rooms side by side, joined by a portal, with random slopes, splits, walls and textures that are the same for the same seed.
    private static (Level Level, Room Room, Room Other) Create(int seed)
    {
        var random = new Random(seed);
        Level level = Level.CreateSimpleLevel(TRVersion.Game.TR4);
        level.Rooms[0] = null;
        var texture = new LevelTexture(level.Settings, string.Empty);

        Room room = CreateRoom(level, random, texture, new VectorInt3(10, 0, 10));
        Room other = CreateRoom(level, random, texture, new VectorInt3(10 + Size - 2, Click, 10));
        Room below = CreateRoom(level, random, texture, new VectorInt3(10, -16 * Click, 10));

        // A hole with a level edge, so that the portal in it is open.
        for (int x = 2; x <= 3; x++)
        {
            for (int z = 2; z <= 4; z++)
            {
                room.Sectors[x, z].Type = SectorType.Floor;
                below.Sectors[x, z].Type = SectorType.Floor;
                room.Sectors[x, z].Floor.SetHeight(0);
                below.Sectors[x, z].Ceiling.SetHeight(16 * Click);
                room.Sectors[x, z].ExtraFloorSplits.Clear();
                below.Sectors[x, z].ExtraCeilingSplits.Clear();
            }
        }

        room.AddObject(level, new PortalInstance(new RectangleInt2(Size - 1, 1, Size - 1, 4), PortalDirection.WallPositiveX, other));
        room.AddObject(level, new PortalInstance(new RectangleInt2(2, 2, 3, 4), PortalDirection.Floor, below));

        var statue = new StaticInstance { WadObjectId = new WadStaticId(3), Position = new Vector3(2100.0f, 256.0f, 4000.0f), RotationY = 30.0f };
        room.AddObject(level, statue);
        room.AddObject(level, new TriggerInstance(new RectangleInt2(4, 1, 6, 2)) { TriggerType = TriggerType.Pad, TargetType = TriggerTargetType.FlipMap, Target = new TriggerParameterUshort(1), Timer = new TriggerParameterUshort(0) });

        foreach (Room made in level.ExistingRooms)
            made.Rebuild(relight: false);

        return (level, room, other);
    }

    private static Room CreateRoom(Level level, Random random, Texture texture, VectorInt3 position)
    {
        var room = new Room(level, Size, Size, new Vector3(0.4f, 0.5f, 0.6f)) { Position = position };
        level.AssignRoomToFree(room);

        for (int x = 0; x < Size; x++)
        {
            for (int z = 0; z < Size; z++)
            {
                Sector sector = room.Sectors[x, z];

                if (sector.Type != SectorType.BorderWall && random.Next(6) == 0)
                    sector.Type = SectorType.Wall;

                int floor = random.Next(5);
                int ceiling = 11 + random.Next(5);

                foreach (SectorEdge corner in s_corners)
                {
                    sector.Floor.SetHeight(corner, (floor + random.Next(3)) * Click);
                    sector.Ceiling.SetHeight(corner, (ceiling - random.Next(3)) * Click);
                }

                sector.Floor.SplitDirectionToggled = random.Next(2) == 0;
                sector.Ceiling.SplitDirectionToggled = random.Next(2) == 0;

                if (random.Next(2) == 0)
                    sector.ExtraFloorSplits.Add(new SectorSplit((floor - SplitDistance) * Click));

                if (random.Next(2) == 0)
                    sector.ExtraCeilingSplits.Add(new SectorSplit((ceiling + SplitDistance) * Click));

                sector.Flags = (SectorFlags)(random.Next(4) == 0 ? random.Next(1, 64) : 0);
                sector.FixHeights();
                TextureFaces(sector, random, texture);
            }
        }

        return room;
    }

    private static void TextureFaces(Sector sector, Random random, Texture texture)
    {
        foreach (SectorFace face in s_faces)
        {
            var start = new Vector2(random.Next(4), random.Next(4)) * 64.0f;

            sector.SetFaceTexture(face, new TextureArea
            {
                Texture = texture,
                TexCoord0 = start + new Vector2(0.0f, 64.0f),
                TexCoord1 = start,
                TexCoord2 = start + new Vector2(64.0f, 0.0f),
                TexCoord3 = start + new Vector2(64.0f, 64.0f),
                DoubleSided = random.Next(8) == 0
            });
        }
    }

    private static IEnumerable<(int X, int Z)> Inside(Room room)
    {
        for (int x = 1; x < room.NumXSectors - 1; x++)
        {
            for (int z = 1; z < room.NumZSectors - 1; z++)
                yield return (x, z);
        }
    }

    private static string Text(Sector sector)
    {
        IEnumerable<string> heights = sector.GetVerticals().Select(part => part + "=" + string.Join(",", s_corners.Select(corner => sector.GetHeight(part, corner))));

        IEnumerable<string> textures = sector.GetFaceTextures().OrderBy(static entry => entry.Key)
            .Select(static entry => $"{entry.Key}:{Text(entry.Value.TexCoord0)}{Text(entry.Value.TexCoord1)}{Text(entry.Value.TexCoord2)}{Text(entry.Value.TexCoord3)}{entry.Value.DoubleSided}");

        return $"{sector.Type} {(int)sector.Flags} {sector.Floor.DiagonalSplit} {sector.Ceiling.DiagonalSplit} {sector.Floor.SplitDirectionToggled} {sector.Ceiling.SplitDirectionToggled} "
            + string.Join(" ", heights.Concat(textures));
    }

    private static string Text(ObjectInstance instance)
    {
        string text = instance.GetType().Name;

        if (instance is SectorBasedObjectInstance area)
            text += FormattableString.Invariant($" {area.Area.X0} {area.Area.Y0} {area.Area.X1} {area.Area.Y1}");

        if (instance is PortalInstance portal)
            text += " " + portal.Direction;

        if (instance is PositionBasedObjectInstance placed)
            text += " " + Text(placed.Position);

        if (instance is IRotateableY turned)
            text += FormattableString.Invariant($" {turned.RotationY:0.###}");

        return text;
    }

    private static string Text(Vector3 value)
        => FormattableString.Invariant($"({value.X:0.###} {value.Y:0.###} {value.Z:0.###})");

    private static string Text(Vector2 value)
        => FormattableString.Invariant($"({value.X:0.###} {value.Y:0.###})");
}
