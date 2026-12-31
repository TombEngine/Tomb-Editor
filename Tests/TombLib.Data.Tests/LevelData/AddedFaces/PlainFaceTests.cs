using System.Numerics;
using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.AddedFaces;
using TombLib.LevelData.RoomEditing;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorStructs;
using TombLib.Utils;

namespace TombLib.Data.Tests.LevelData.AddedFaces;

/// <summary>Where the places of added faces are on the faces of rooms with random slopes, folds, splits, walls and diagonal steps.</summary>
[TestClass]
public sealed class PlainFaceTests
{
    private const int Seeds = 40;
    private const int Size = AddedFaceCorner.PlaceSize;

    [ClassInitialize]
    public static void LoadCatalogs(TestContext _)
        => CatalogSetup.EnsureLoaded();

    // Without an offset a corner of an added face at a corner of the plain one is exactly there.
    [TestMethod]
    public void ThePlacesAtTheCornersOfAFaceAreItsCorners()
    {
        int walls = 0, triangles = 0, halves = 0, whole = 0;

        foreach ((Room room, _, AddedFaceTarget target, PlainFace face) in RandomFaces())
        {
            Vector3[] corners = [.. face.Vertices.Select(vertex => room.Plain.Positions[vertex]).Distinct()];

            if (corners.Any(static corner => !IsWhole(corner)))
                continue;

            AddedFaceCorner[] places = [.. GetEdgePlaces([0, Size]).Where(place => face.Contains(place))];

            CollectionAssert.AreEquivalent(corners, places.Select(place => face.GetPosition(place)).Distinct().ToArray(), target.ToString());

            walls += target.IsWall ? 1 : 0;
            triangles += target.IsWall && corners.Length == 3 ? 1 : 0;
            halves += target.Half is null ? 0 : 1;
            whole += !target.IsWall && corners.Length == 4 ? 1 : 0;
        }

        Assert.IsTrue(walls > 500 && triangles > 100 && halves > 100 && whole > 200, $"{walls} walls, {triangles} triangular, {halves} halves, {whole} whole surfaces");
    }

    // Along an edge that faces have in common, each has the same point at the same part of the edge, whichever way it runs in the face.
    [TestMethod]
    public void FacesWithACommonEdgeMeetAtEveryPlaceOfIt()
    {
        int[] parts = [0, 1, 3, 100, 341, 512, 777, 1023, Size];
        int common = 0;

        foreach (var faces in RandomFaces().GroupBy(static face => face.Room))
        {
            var known = new Dictionary<(Vector3, Vector3), Vector3[]>();

            foreach ((_, _, AddedFaceTarget target, PlainFace face) in faces)
            {
                Func<int, AddedFaceCorner>[] edges = target.IsWall
                    ? [static part => Place(part, 0), static part => Place(part, Size)]
                    : [static part => Place(part, 0), static part => Place(part, Size), static part => Place(0, part), static part => Place(Size, part)];

                foreach (Func<int, AddedFaceCorner> edge in edges)
                {
                    if (!face.Contains(edge(0)) || !face.Contains(edge(Size)))
                        continue;

                    Vector3[] points = [.. parts.Concat(parts.Select(static part => Size - part)).Select(part => face.GetPosition(edge(part)))];

                    if (points[0] == points[parts.Length - 1] || !points.Take(1).All(IsWhole))
                        continue;

                    Vector3[] reversed = [.. points.Skip(parts.Length), .. points.Take(parts.Length)];

                    if (known.TryGetValue((points[0], points[parts.Length - 1]), out Vector3[]? other))
                    {
                        CollectionAssert.AreEqual(other, points, target.ToString());
                        common++;
                    }

                    known[(points[0], points[parts.Length - 1])] = points;
                    known[(points[parts.Length - 1], points[0])] = reversed;
                }
            }
        }

        Assert.IsTrue(common > 1000, $"{common} common edges");
    }

    // The way back from a point to its place. Points are rounded to whole units, so on a low wall the place can be another one with nearly the same point.
    [TestMethod]
    public void APointOfAFaceLeadsBackToItsPlace()
    {
        var random = new Random(5);
        int compared = 0;

        foreach ((Room room, _, AddedFaceTarget target, PlainFace face) in RandomFaces())
        {
            for (int i = 0; i < 5; i++)
            {
                AddedFaceCorner place = Place(random.Next(Size + 1), random.Next(Size + 1));

                if (!face.Contains(place))
                    continue;

                Vector3 position = face.GetPosition(place);
                RoomFace drawn = face.Locate(place).Face;
                Vector2 found = PlainFace.Of(room.Plain, drawn)!.FindPlace(position);

                Assert.IsTrue(found is { X: >= 0.0f and <= Size, Y: >= 0.0f and <= Size });

                if (target.IsWall)
                    Assert.IsTrue(Vector3.Distance(position, face.GetPosition(Place((int)MathF.Round(found.X), (int)MathF.Round(found.Y)))) < 4.0f, $"{target}: {place} and {found}");
                else
                    Assert.AreEqual(new Vector2(place.Along, place.Up), found, target.ToString());

                compared++;
            }
        }

        Assert.IsTrue(compared > 5000, $"{compared} places");
    }

    // The left side of a wall is the left one for who stands in front of it, and up is up.
    [TestMethod]
    public void AWallRunsFromLeftToRightAsTheRoomSeesIt()
    {
        Level level = Level.CreateSimpleLevel();
        Room room = level.Rooms[0]!;
        int last = room.NumXSectors - 1;

        (SectorFace Face, int X, int Z, Vector3 Right)[] walls =
        [
            (SectorFace.Wall_PositiveZ_Middle, 2, 0, -Vector3.UnitX), (SectorFace.Wall_NegativeZ_Middle, 2, last, Vector3.UnitX),
            (SectorFace.Wall_PositiveX_Middle, 0, 2, Vector3.UnitZ), (SectorFace.Wall_NegativeX_Middle, last, 2, -Vector3.UnitZ)
        ];

        foreach ((SectorFace wall, int x, int z, Vector3 right) in walls)
        {
            PlainFace face = PlainFace.Find(room, x, z, new AddedFaceTarget(wall))!;

            Assert.AreEqual(right * Size, face.GetPosition(Place(Size, 0)) - face.GetPosition(Place(0, 0)), wall.ToString());
            Assert.AreEqual(Vector3.UnitY * Room.DefaultHeight, face.GetPosition(Place(0, Size)) - face.GetPosition(Place(0, 0)), wall.ToString());
        }
    }

    // An added face on the border of the face of the sector is one that a neighbor can meet. The fold is no border.
    [TestMethod]
    public void OnlyTheOuterEdgesAreTheBorder()
    {
        foreach ((_, _, AddedFaceTarget target, PlainFace face) in RandomFaces())
        {
            if (target.Half is not null)
                continue;

            foreach (AddedFaceCorner place in GetEdgePlaces([0, 256, 512, 1000, Size]).Where(place => face.Contains(place)))
            {
                bool isOuter = place.Along is 0 or Size || place.Up is 0 or Size;

                Assert.AreEqual(isOuter || IsWithoutHeight(face, place), face.Locate(place).IsOnBorder, $"{target} at {place.Along}, {place.Up}");
            }
        }

        // The upper and the lower edge of a triangular wall meet.
        static bool IsWithoutHeight(PlainFace face, AddedFaceCorner place)
            => face.GetPosition(place with { Up = 0 }) == face.GetPosition(place with { Up = Size });
    }

    [TestMethod]
    public void TheWholeSurfaceIsGoneWithADiagonalStep_AndItsHalvesWithoutOne()
    {
        Level level = Level.CreateSimpleLevel();
        Room room = level.Rooms[0]!;
        AddedFaceTarget whole = new(SectorFace.Floor);
        AddedFaceTarget main = new(SectorFace.Floor, SurfaceHalf.Main);
        AddedFaceTarget step = new(SectorFace.Floor, SurfaceHalf.Step);

        Assert.IsNotNull(PlainFace.Find(room, 2, 2, whole));
        Assert.IsNull(PlainFace.Find(room, 2, 2, main));
        Assert.IsNull(PlainFace.Find(room, 2, 2, step));

        room.Sectors[2, 2].Floor.DiagonalSplit = DiagonalSplit.XpZp;
        room.BuildGeometry();

        Assert.IsNull(PlainFace.Find(room, 2, 2, whole));
        Assert.IsTrue(PlainFace.Find(room, 2, 2, main)!.Contains(Place(Size, Size)));
        Assert.IsFalse(PlainFace.Find(room, 2, 2, main)!.Contains(Place(500, 500)));
        Assert.IsTrue(PlainFace.Find(room, 2, 2, main)!.Contains(Place(512, 512)));
        Assert.IsTrue(PlainFace.Find(room, 2, 2, step)!.Contains(Place(0, 0)));
        Assert.IsFalse(PlainFace.Find(room, 2, 2, step)!.Contains(Place(600, 600)));

        room.Sectors[2, 2].Type = SectorType.Wall;
        room.BuildGeometry();

        Assert.IsNull(PlainFace.Find(room, 2, 2, main), "The main half of a diagonal wall is the wall.");
        Assert.IsNotNull(PlainFace.Find(room, 2, 2, step));
    }

    // All that a turned room shows is the turned picture of what it showed.
    [TestMethod]
    public void AddedFacesTurnWithTheirRoom()
    {
        int compared = 0;

        for (int turn = 1; turn < 8; turn++)
        {
            var transformation = new RectTransformation { MirrorX = turn >= 4, QuadrantRotation = turn };

            for (int seed = 0; seed < 6; seed++)
            {
                Level level = Level.CreateSimpleLevel();
                Room room = CreateRoom(level, seed);
                var random = new RandomAddedFaces(seed);

                foreach (Sector sector in room.Sectors)
                    random.Fill(sector, []);

                var size = new Vector2(room.NumXSectors, room.NumZSectors) * Size;

                var before = GetFaces(room).ToDictionary(
                    face => (transformation.Transform(face.Sector, room.SectorSize), face.Target.Transform(transformation)),
                    face => face.Face);

                Room turned = level.TransformRooms([room], transformation)[0];
                turned.BuildGeometry();

                foreach ((VectorInt2 sector, AddedFaceTarget target, PlainFace face) in GetFaces(turned))
                {
                    PlainFace old = before[(sector, target)];
                    AddedFaceGroup group = turned.GetSector(sector).Looks.AddedFaces.Single(group => group.Target == target);
                    VectorInt2 oldSector = OldSector(old);
                    AddedFaceGroup oldGroup = room.GetSector(oldSector).Looks.AddedFaces.Single(group => group.Target.Transform(transformation) == target);
                    float inexact = old.Vertices.All(vertex => IsWhole(room.Plain.Positions[vertex])) ? 0.0f : 1.01f;

                    for (int i = 0; i < group.Corners.Length; i++)
                    {
                        Vector3 expected = transformation.TransformVec3(old.GetPosition(oldGroup.Corners[i]) + oldGroup.Corners[i].Offset, size.X, size.Y);
                        Vector3 actual = face.GetPosition(group.Corners[i]) + group.Corners[i].Offset;

                        Assert.IsTrue(old.Contains(oldGroup.Corners[i]) && face.Contains(group.Corners[i]), $"{target} has the place {i}.");
                        Assert.IsTrue(Vector3.Distance(expected, actual) <= inexact, $"{transformation.MirrorX} {transformation.QuadrantRotation} {target}: {expected} became {actual}");
                    }

                    compared++;
                    before.Remove((sector, target));
                }

                Assert.AreEqual(0, before.Count, "Every face is there after the turn.");
            }
        }

        Assert.IsTrue(compared > 2500, $"{compared} faces");

        static VectorInt2 OldSector(PlainFace face)
            => face.Faces[0].SectorFace().Position;
    }

    private static bool IsWhole(Vector3 position)
        => position == new Vector3(float.Round(position.X), float.Round(position.Y), float.Round(position.Z));

    private static AddedFaceCorner Place(int along, int up)
        => new((ushort)along, (ushort)up);

    private static IEnumerable<AddedFaceCorner> GetEdgePlaces(int[] parts)
        => from along in parts from up in parts select Place(along, up);

    private static IEnumerable<(Room Room, VectorInt2 Sector, AddedFaceTarget Target, PlainFace Face)> RandomFaces()
    {
        for (int seed = 0; seed < Seeds; seed++)
        {
            Room room = CreateRoom(Level.CreateSimpleLevel(), seed);

            foreach ((VectorInt2 sector, AddedFaceTarget target, PlainFace face) in GetFaces(room))
                yield return (room, sector, target, face);
        }
    }

    private static Room CreateRoom(Level level, int seed)
    {
        Room room = new RandomRooms(seed, maxSplits: 3).Create(level, 40, 40);
        room.BuildGeometry();

        return room;
    }

    private static IEnumerable<(VectorInt2 Sector, AddedFaceTarget Target, PlainFace Face)> GetFaces(Room room)
    {
        AddedFaceTarget[] targets =
        [
            .. Enum.GetValues<SectorFace>().Where(static face => AddedFaceTarget.IsValid(face, null)).Select(static face => new AddedFaceTarget(face)),
            .. from face in new[] { SectorFace.Floor, SectorFace.Ceiling } from half in Enum.GetValues<SurfaceHalf>() select new AddedFaceTarget(face, half)
        ];

        for (int x = 0; x < room.NumXSectors; x++)
        {
            for (int z = 0; z < room.NumZSectors; z++)
            {
                foreach (AddedFaceTarget target in targets)
                {
                    if (PlainFace.Find(room, x, z, target) is { } face)
                        yield return (new VectorInt2(x, z), target, face);
                }
            }
        }
    }
}
