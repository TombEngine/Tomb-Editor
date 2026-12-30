using System.Numerics;
using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.AddedFaces;
using TombLib.Utils;

namespace TombLib.Data.Tests.LevelData.AddedFaces;

/// <summary>Which added face a ray hits, and what is at the place that it hits, in rooms with random shapes.</summary>
[TestClass]
public sealed class AddedFacePickerTests
{
    private const int Seeds = 8;
    private const int Rays = 400;

    private readonly Level _level = Level.CreateSimpleLevel(TRVersion.Game.TombEngine);
    private readonly LevelTexture[] _pictures;

    public AddedFacePickerTests()
    {
        _pictures = [new LevelTexture(_level.Settings, "a.png"), new LevelTexture(_level.Settings, "b.png")];
        _level.Settings.Textures.AddRange(_pictures);
    }

    [ClassInitialize]
    public static void LoadCatalogs(TestContext _)
        => CatalogSetup.EnsureLoaded();

    [TestMethod]
    public void ARayHitsTheNearestFaceThatIsDrawnTowardsIt()
    {
        int covering = 0, loose = 0, backs = 0, misses = 0;

        for (int seed = 0; seed < Seeds; seed++)
        {
            Room room = CreateRoom(seed);
            var faces = new RandomAddedFaces(seed);

            // The first rooms have too few faces for a lookup by boxes.
            foreach (Sector sector in seed < 2 ? [room.Sectors[2, 2]] : room.Sectors.Cast<Sector>())
                faces.Fill(sector, _pictures);

            room.BuildGeometry();

            foreach (Ray ray in CreateRays(seed))
            {
                foreach (bool withLoose in new[] { false, true })
                {
                    AddedRoomFaces added = room.Added!;
                    (AddedRoomFace Face, float Distance)? expected = FindNearest(added, ray, withLoose);
                    (AddedRoomFace Face, float Distance)? hit = added.Pick(ray, float.PositiveInfinity, withLoose);

                    Assert.AreEqual(expected?.Distance ?? -1.0f, hit?.Distance ?? -1.0f, DrawnFacePicker.FlatGap, $"seed {seed}, {ray}");

                    if (hit is not { } found)
                    {
                        misses++;
                        continue;
                    }

                    Vector3 position = ray.Position + (ray.Direction * found.Distance);
                    FaceSpot spot = FaceSpot.Of(added, found.Face, position);
                    bool isBack = Vector3.Dot(spot.Normal, ray.Direction) > 0.0f;

                    Assert.AreEqual(1.0f, spot.Normal.Length(), 0.001f);
                    Assert.IsTrue(!isBack || spot.Texture.DoubleSided);
                    Assert.IsNull(added.Pick(ray, found.Distance - DrawnFacePicker.FlatGap, withLoose), "Something nearer hides it.");
                    covering += found.Face.Group.CoversFace ? 1 : 0;
                    loose += found.Face.Group.CoversFace ? 0 : 1;
                    backs += isBack ? 1 : 0;
                }
            }
        }

        Assert.IsTrue(covering > 500 && loose > 200 && backs > 20 && misses > 20, $"{covering} covering, {loose} loose, {backs} backs, {misses} misses");
    }

    // A copy has the corners, the texture and the places of its face, so both have to tell the same of a hit.
    [TestMethod]
    public void ACopyOfAFaceIsHitInsteadOfIt_AndTellsTheSame()
    {
        int compared = 0;
        int textures = 0;

        for (int seed = 0; seed < Seeds; seed++)
        {
            Room room = CreateRoom(seed);

            AddedFaceCopies.AddTo(room, coversFaces: true);
            room.BuildGeometry();

            foreach (Ray ray in CreateRays(seed))
            {
                if (room.RoomPicker.RayIntersectsGeometry(ray) is not { } plain || !room.Added!.Covers(plain.Face))
                    continue;

                (AddedRoomFace copy, float distance) = room.Added.Pick(ray, float.PositiveInfinity, withLoose: false)!.Value;
                Vector3 position = ray.Position + (ray.Direction * distance);
                FaceSpot actual = FaceSpot.Of(room.Added, copy, position);

                // The face of a sector is never hit from the back.
                if (Vector3.Dot(actual.Normal, ray.Direction) > 0.0f)
                    continue;

                Assert.AreEqual(plain.Distance, distance, 0.05f);
                Assert.AreNotEqual(plain.Face, room.RoomPicker.RayIntersectsGeometry(ray, added: room.Added)?.Face);

                // On an edge the ray can hit the one or the other.
                if (copy.Plain != plain.Face)
                    continue;

                Assert.IsTrue(room.Plain.TryGet(plain.Face, out RoomFace face));

                FaceSpot expected = FaceSpot.Of(room.Plain, face, position);

                Assert.AreEqual(0.0f, Vector3.Distance(expected.Normal, actual.Normal), 0.001f);
                Assert.AreEqual(expected.Texture.Texture, actual.Texture.Texture);
                Assert.IsTrue(Vector2.Distance(expected.Place, actual.Place) < 1.0f, $"{plain.Face}: {expected.Place} and {actual.Place}");

                compared++;

                if (expected.Texture.Texture is null || !IsCutAlike(room, face, copy))
                    continue;

                textures++;
                Assert.IsTrue(Vector2.Distance(expected.TextureCoordinate, actual.TextureCoordinate) < 0.1f, $"{plain.Face}: {expected.TextureCoordinate} and {actual.TextureCoordinate}");
            }
        }

        Assert.IsTrue(compared > 1000 && textures > 500, $"{compared} hits, {textures} textures");
    }

    // An added quad is always cut from the first to the third corner. Where the face of the sector is cut the other way, a texture that is not stretched evenly bends elsewhere.
    private static bool IsCutAlike(Room room, RoomFace face, AddedRoomFace copy)
    {
        Vector3 first = room.Added!.Corners[copy.FirstCorner].Position;
        Vector3 third = room.Added.Corners[copy.FirstCorner + 2].Position;

        return copy.CornerCount == 3 || Enumerable.Range(0, 2).All(number =>
        {
            Vector3[] triangle = [.. Enumerable.Range(face.FirstVertex + (number * 3), 3).Select(vertex => room.Plain.Positions[vertex])];

            return triangle.Contains(first) && triangle.Contains(third);
        });
    }

    private static (AddedRoomFace Face, float Distance)? FindNearest(AddedRoomFaces added, Ray ray, bool withLoose)
    {
        (AddedRoomFace Face, float Distance)? nearest = null;

        foreach (AddedRoomTriangle triangle in added.GetTriangles())
        {
            Vector3 first = added.Corners[triangle.Corner1].Position;
            Vector3 second = added.Corners[triangle.Corner2].Position;
            Vector3 third = added.Corners[triangle.Corner3].Position;
            bool isFront = Vector3.Dot(Vector3.Cross(second - first, third - first), ray.Direction) <= 0.0f;

            if ((withLoose || triangle.Face.Group.CoversFace) && (isFront || added.TextureOf(triangle.Face).DoubleSided)
                && Collision.RayIntersectsTriangle(ray, first, second, third, true, out float distance) && distance < (nearest?.Distance ?? float.PositiveInfinity))
            {
                nearest = (triangle.Face, distance);
            }
        }

        return nearest;
    }

    // From places in and around the room into all directions.
    private static IEnumerable<Ray> CreateRays(int seed)
    {
        var random = new Random(seed);

        for (int i = 0; i < Rays; i++)
        {
            var position = new Vector3(random.Next(-500, 5600), random.Next(-1000, 5000), random.Next(-500, 5600));
            var target = new Vector3(random.Next(500, 4600), random.Next(0, 4000), random.Next(500, 4600));

            yield return new Ray(position, Vector3.Normalize(target - position));
        }
    }

    private Room CreateRoom(int seed)
    {
        var rooms = new RandomRooms(seed, maxSplits: 2);
        Room room = rooms.Create(_level, 40, 40);

        foreach (Sector sector in room.Sectors)
            rooms.Texture(sector, _pictures);

        room.BuildGeometry();

        return room;
    }
}
