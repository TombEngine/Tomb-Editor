using System.Numerics;
using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorEnums.Extensions;
using TombLib.LevelData.SectorStructs;
using TombLib.LevelData.Texturing;
using TombLib.Utils;

namespace TombLib.Data.Tests.LevelData.Texturing;

/// <summary>
/// The copy of the textures of a sector to another one: the shape of the target stays, each drawn face shows what the same place of the source shows, and what has no place there is counted.
/// </summary>
[TestClass]
public sealed class FaceTextureCopyTests
{
    private const int Click = Level.FullClickHeight;
    private const int Seeds = 60;
    private const float Tolerance = 0.01f;

    private static readonly LevelTexture s_picture = new();
    private static readonly VectorInt2 s_place = new(3, 3);

    private static readonly DiagonalSplit[] s_splits = [DiagonalSplit.XnZp, DiagonalSplit.XpZp, DiagonalSplit.XpZn, DiagonalSplit.XnZn];

    [TestMethod]
    public void ARoomOfTheSameShapeTakesEveryTextureAsItIs()
    {
        for (int seed = 0; seed < Seeds; seed++)
        {
            (Room source, Room target) = (CreateRandomRoom(seed), CreateRandomRoom(seed));
            var random = new RandomRooms(seed + 1000, maxSplits: 3);

            foreach (Sector sector in source.Sectors)
                random.Texture(sector, [s_picture, TextureInvisible.Instance]);

            source.Rebuild(relight: false);
            FaceTexturePlan plan = CopyAll(source, target);

            Assert.AreEqual((0, 0), (plan.NotDrawn, plan.WithoutTexture), $"Seed {seed}");
            CollectionAssert.AreEqual(source.Drawn.TriangleTextures(), target.Drawn.TriangleTextures(), $"Seed {seed}");
        }
    }

    [TestMethod]
    public void ARoomOfAnyShapeKeepsItsShape_AndItsFaceListIsThatOfARebuild()
    {
        for (int seed = 0; seed < Seeds; seed++)
        {
            (Room source, Room target) = (CreateRandomRoom(seed), CreateRandomRoom(seed + Seeds));
            var random = new RandomRooms(seed + 1000, maxSplits: 3);

            foreach (Sector sector in source.Sectors)
                random.Texture(sector, [s_picture, TextureInvisible.Instance]);

            source.Rebuild(relight: false);
            Sector[] before = [.. target.Sectors.Cast<Sector>().Select(static sector => sector.Clone())];
            Vector3[] positions = [.. target.Drawn.Positions];
            bool isLightPending = target.PendingRelight;

            FaceTexturePlan plan = CopyAll(source, target);

            Assert.IsTrue(before.Zip(target.Sectors.Cast<Sector>()).All(static pair => pair.First.HasSameShape(pair.Second)), $"Seed {seed}");
            Assert.AreEqual(isLightPending, target.PendingRelight);
            CollectionAssert.AreEqual(positions, target.Drawn.Positions.ToArray());

            TextureArea[] shown = target.Drawn.TriangleTextures();
            target.Rebuild(relight: false);
            CollectionAssert.AreEqual(target.Drawn.TriangleTextures(), shown, $"Seed {seed}");
            Assert.AreEqual(0, Plan(source, target).Writes.Count, "A second copy has nothing to change.");
            Assert.AreEqual(plan.NotDrawn, Plan(source, target).NotDrawn);
        }
    }

    // The target can be cut along either diagonal, by its heights or by a step, whose faces have their names the other way around for some splits.
    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void ASquareAndTheTrianglesOfAnyCutShowTheSamePicture(bool isFloor)
    {
        foreach (Action<RoomBuilder> shapeSource in GetShapes(isFloor))
        {
            foreach (Action<RoomBuilder> shapeTarget in GetShapes(isFloor))
            {
                (Room source, Room target) = CreateRooms(shapeSource, shapeTarget);
                TextureArea texture = Picture(0) with { BlendMode = BlendMode.Additive, DoubleSided = true, ParentArea = new Rectangle2(0, 0, 128, 128) };
                LayPicture(source, isFloor, texture);
                Dictionary<SectorEdge, Vector2> expected = PictureAt(source, isFloor);

                FaceTexturePlan plan = CopyAll(source, target);
                Dictionary<SectorEdge, Vector2> actual = PictureAt(target, isFloor);

                Assert.AreEqual(0, plan.NotDrawn);
                Assert.AreEqual(4, actual.Count);

                foreach ((SectorEdge corner, Vector2 point) in expected)
                    Assert.IsTrue(Vector2.Distance(point, actual[corner]) < Tolerance, $"{corner}: {point} and {actual[corner]}");

                foreach (RoomFace face in SurfacesOf(target, isFloor))
                {
                    TextureArea shown = target.Drawn.TextureOf(face);
                    Assert.AreEqual((texture.BlendMode, texture.DoubleSided, texture.ParentArea), (shown.BlendMode, shown.DoubleSided, shown.ParentArea));
                }
            }
        }
    }

    [TestMethod]
    public void TwoDifferentTrianglesOnASquare_LeaveTheSecondOut()
    {
        (Room source, Room target) = CreateRooms(static room => room.FloorCorners(s_place.X, s_place.Y, Click, 0, 0, 0), static _ => { });
        Set(source, SectorFace.Floor, FitTo(source, SectorFace.Floor, Picture(0)));
        Set(source, SectorFace.Floor_Triangle2, FitTo(source, SectorFace.Floor_Triangle2, Picture(64)));

        FaceTexturePlan plan = CopyAll(source, target);

        Assert.AreEqual(1, plan.NotDrawn);
        Assert.IsTrue(target.Drawn.TryGet(new FaceId(s_place.X, s_place.Y, SectorFace.Floor), out RoomFace floor));
        Assert.AreEqual(new Rectangle2(0, 0, 32, 64), target.Drawn.TextureOf(floor).GetRect());
        Assert.AreEqual(source.Sectors[3, 3].GetFaceTexture(SectorFace.Floor_Triangle2).GetRect(), target.Sectors[3, 3].GetFaceTexture(SectorFace.Floor_Triangle2).GetRect(),
            "The triangle that is hidden has its part for when the square is split later.");
    }

    [TestMethod]
    public void FacesOfOnlyOneSectorAndFacesWithoutATextureAreLeftAlone()
    {
        (Room source, Room target) = CreateRooms(static room => room.Floor(new RectangleInt2(s_place, s_place), 2 * Click), static room => room.Ceiling(new RectangleInt2(s_place, s_place), 10 * Click));
        TextureArea own = Picture(128);

        Set(source, SectorFace.Wall_PositiveX_QA, Picture(0));
        Set(source, SectorFace.Wall_PositiveX_WS, Picture(0));
        Set(target, SectorFace.Wall_PositiveX_WS, own);
        Set(target, SectorFace.Floor, own);
        FaceTexturePlan plan = CopyAll(source, target);

        Assert.AreEqual((1, 0, 0), (plan.NotDrawn, plan.WithoutTexture, plan.Writes.Count), "Only the step is drawn in the source, and a hidden face of it is no face to copy.");
        Assert.AreEqual(own, target.Sectors[3, 3].GetFaceTexture(SectorFace.Wall_PositiveX_WS));
        Assert.AreEqual(own, target.Sectors[3, 3].GetFaceTexture(SectorFace.Floor));
        Assert.AreEqual(TextureArea.None, target.Sectors[3, 3].GetFaceTexture(SectorFace.Wall_PositiveX_QA));
    }

    [TestMethod]
    public void WallsOfOtherHeightsKeepTheirTextureArea()
    {
        (Room source, Room target) = CreateRooms(static room => Shape(room, 4, 2, 10, 11), static room => Shape(room, 6, 1, 7, 9));
        SectorFace[] faces = [SectorFace.Wall_PositiveX_QA, SectorFace.Wall_PositiveX_Floor2, SectorFace.Wall_PositiveX_WS, SectorFace.Wall_PositiveX_Ceiling2];

        for (int i = 0; i < faces.Length; i++)
            Set(source, faces[i], Picture(64 * i));

        FaceTexturePlan plan = CopyAll(source, target);

        Assert.AreEqual((0, faces.Length), (plan.NotDrawn, plan.Writes.Count));

        for (int i = 0; i < faces.Length; i++)
            Assert.AreEqual(Picture(64 * i), target.Sectors[3, 3].GetFaceTexture(faces[i]), faces[i].ToString());

        static void Shape(RoomBuilder room, int floor, int floorSplit, int ceiling, int ceilingSplit)
            => room.Floor(new RectangleInt2(s_place, s_place), floor * Click).Ceiling(new RectangleInt2(s_place, s_place), ceiling * Click)
                .FloorSplit(s_place.X, s_place.Y, new SectorSplit(floorSplit * Click)).CeilingSplit(s_place.X, s_place.Y, new SectorSplit(ceilingSplit * Click));
    }

    [TestMethod]
    public void ASquareWallOnATriangularOne_ShowsThePartThatAFillGivesIt()
    {
        (Room source, Room target) = CreateRooms(static room => room.Floor(new RectangleInt2(s_place, s_place), 2 * Click), static room => room.FloorCorners(s_place.X, s_place.Y, 0, 2 * Click, 0, 0));
        Set(source, SectorFace.Wall_PositiveX_QA, Picture(0));

        CopyAll(source, target);

        Assert.AreEqual(FaceShape.Triangle, target.GetFaceShape(s_place.X, s_place.Y, SectorFace.Wall_PositiveX_QA));
        Assert.AreEqual(FitTo(target, SectorFace.Wall_PositiveX_QA, Picture(0)), target.Sectors[3, 3].GetFaceTexture(SectorFace.Wall_PositiveX_QA));
    }

    // One triangle of a cut square would show a part without an area, which a sector keeps as an invisible face.
    [TestMethod]
    public void ATriangularTextureOnASquareMakesNoFaceInvisible()
    {
        (Room source, Room target) = CreateRooms(static _ => { }, static room => room.FloorCorners(s_place.X, s_place.Y, Click, 0, 0, 0));
        TextureArea triangle = Picture(0);
        triangle.TexCoord3 = triangle.TexCoord2;
        Set(source, SectorFace.Floor, triangle);

        CopyAll(source, target);

        Assert.AreEqual(s_picture, target.Sectors[3, 3].GetFaceTexture(SectorFace.Floor).Texture);
        Assert.AreEqual(s_picture, target.Sectors[3, 3].GetFaceTexture(SectorFace.Floor_Triangle2).Texture);
    }

    [TestMethod]
    [DataRow(PortalOpacity.None, 1)]
    [DataRow(PortalOpacity.SolidFaces, 0)]
    [DataRow(PortalOpacity.TraversableFaces, 0)]
    public void AFloorWithAPortalTakesATextureOnlyWhenThePortalIsDrawn(PortalOpacity opacity, int notDrawn)
    {
        var builder = new LevelBuilder(TRVersion.Game.TombEngine);
        RoomBuilder source = builder.AddRoom("Source", 7, 7);
        RoomBuilder target = builder.AddRoom("Target", 7, 7, new VectorInt3(20, 0, 0));
        RoomBuilder below = builder.AddRoom("Below", 7, 7, new VectorInt3(20, -Room.DefaultHeight, 0));

        target.Portal(new RectangleInt2(s_place, s_place), PortalDirection.Floor, below.Room, opacity);
        builder.Build();
        Set(source.Room, SectorFace.Floor, Picture(0));

        FaceTexturePlan there = CopyAll(source.Room, target.Room);

        Assert.AreEqual(notDrawn, there.NotDrawn);
        Assert.AreEqual(notDrawn == 0 ? Picture(0) : TextureArea.None, target.Room.Sectors[3, 3].GetFaceTexture(SectorFace.Floor));

        Set(source.Room, SectorFace.Floor, Picture(64));
        Set(target.Room, SectorFace.Floor, Picture(128));
        FaceTexturePlan back = CopyAll(target.Room, source.Room);

        Assert.AreEqual(0, back.NotDrawn);
        Assert.AreEqual(Picture(notDrawn == 0 ? 128 : 64), source.Room.Sectors[3, 3].GetFaceTexture(SectorFace.Floor), "A texture that the portal hides is not copied.");
    }

    [TestMethod]
    public void ATextureThatTheLevelDoesNotHaveIsCountedOnce_AndTheFacesKeepTheirs()
    {
        (Room source, Room target) = CreateRooms(static _ => { }, static room => room.FloorCorners(s_place.X, s_place.Y, Click, 0, 0, 0));
        Set(source, SectorFace.Floor, Picture(0));
        Set(target, SectorFace.Floor, Picture(64));

        DrawnFaceTexture unknown = FaceTextureCopy.Read(source, s_place.X, s_place.Y).Single();
        var plan = new FaceTexturePlan();
        FaceTextureCopy.Plan(plan, [unknown with { Texture = unknown.Texture with { Texture = null } }], target, s_place.X, s_place.Y);

        Assert.AreEqual((0, 1, 0), (plan.NotDrawn, plan.WithoutTexture, plan.Writes.Count));
    }

    private static IEnumerable<Action<RoomBuilder>> GetShapes(bool isFloor)
    {
        (int x, int z) = (s_place.X, s_place.Y);
        int level = isFloor ? 0 : 10 * Click;

        yield return static _ => { };

        foreach (bool toggled in new[] { false, true })
        {
            yield return room =>
            {
                if (isFloor)
                    room.FloorCorners(x, z, level + Click, level, level, level, splitToggled: toggled);
                else
                    room.CeilingCorners(x, z, level + Click, level, level, level, splitToggled: toggled);
            };
        }

        foreach (DiagonalSplit split in s_splits)
        {
            yield return room =>
            {
                if (isFloor)
                    room.FloorCorners(x, z, level, level, level, level, split);
                else
                    room.CeilingCorners(x, z, level, level, level, level, split);
            };
        }
    }

    // Textures the whole surface as a fill does.
    private static void LayPicture(Room room, bool isFloor, TextureArea texture)
    {
        foreach (RoomFace face in SurfacesOf(room, isFloor).ToArray())
            Set(room, face.SectorFace().Face, FitTo(room, face.SectorFace().Face, texture));
    }

    private static TextureArea FitTo(Room room, SectorFace face, TextureArea texture)
        => FaceTextureFit.TryFit(room, s_place, face, texture, uvFixer: true, autocorrectCeiling: true, out TextureArea fitted) ? fitted : throw new AssertFailedException($"{face} is not drawn.");

    // Gets the point of the picture at each corner of the sector. Both triangles must show the same one where they meet.
    private static Dictionary<SectorEdge, Vector2> PictureAt(Room room, bool isFloor)
    {
        var points = new Dictionary<SectorEdge, Vector2>();

        foreach (RoomFace face in SurfacesOf(room, isFloor))
        {
            for (int vertex = face.FirstVertex; vertex < face.FirstVertex + face.VertexCount; vertex++)
            {
                Vector3 position = room.Drawn.Positions[vertex];
                Vector2 point = room.Drawn.TextureCoordinates[vertex];
                bool isPositiveX = position.X > (s_place.X + 0.5f) * Level.SectorSizeUnit;
                bool isPositiveZ = position.Z > (s_place.Y + 0.5f) * Level.SectorSizeUnit;
                SectorEdge corner = isPositiveZ ? (isPositiveX ? SectorEdge.XpZp : SectorEdge.XnZp) : (isPositiveX ? SectorEdge.XpZn : SectorEdge.XnZn);

                if (!points.TryAdd(corner, point))
                    Assert.IsTrue(Vector2.Distance(points[corner], point) < Tolerance, $"{corner}: {points[corner]} and {point}");
            }
        }

        return points;
    }

    private static IEnumerable<RoomFace> SurfacesOf(Room room, bool isFloor)
        => room.Drawn.Faces.Where(face => face.SectorFace().Position == s_place && (isFloor ? face.SectorFace().Face.IsFloor() : face.SectorFace().Face.IsCeiling()));

    private static FaceTexturePlan CopyAll(Room source, Room target)
    {
        FaceTexturePlan plan = Plan(source, target);
        FaceTextureCopy.Apply(target, plan);

        return plan;
    }

    private static FaceTexturePlan Plan(Room source, Room target)
    {
        var plan = new FaceTexturePlan();

        for (int x = 0; x < source.NumXSectors; x++)
        {
            for (int z = 0; z < source.NumZSectors; z++)
                FaceTextureCopy.Plan(plan, FaceTextureCopy.Read(source, x, z), target, x, z);
        }

        return plan;
    }

    private static void Set(Room room, SectorFace face, TextureArea texture)
    {
        room.Sectors[s_place.X, s_place.Y].SetFaceTexture(face, texture);
        room.Drawn.SetTexture(new FaceId(s_place.X, s_place.Y, face), room.Sectors[s_place.X, s_place.Y].GetFaceTexture(face));
    }

    private static (Room Source, Room Target) CreateRooms(Action<RoomBuilder> shapeSource, Action<RoomBuilder> shapeTarget)
    {
        var builder = new LevelBuilder(TRVersion.Game.TombEngine);
        RoomBuilder source = builder.AddRoom("Source", 7, 7);
        RoomBuilder target = builder.AddRoom("Target", 7, 7, new VectorInt3(20, 0, 0));

        shapeSource(source);
        shapeTarget(target);
        builder.Build();

        return (source.Room, target.Room);
    }

    private static Room CreateRandomRoom(int seed)
    {
        Room room = new RandomRooms(seed, maxSplits: 3).Create(Level.CreateSimpleLevel(TRVersion.Game.TombEngine), 0, 0);
        room.Rebuild(relight: false);

        return room;
    }

    // The corners differ in both directions, so a turned or a mirrored picture shows.
    private static TextureArea Picture(int x) => new()
    {
        Texture = s_picture,
        TexCoord0 = new Vector2(x, 64),
        TexCoord1 = new Vector2(x, 0),
        TexCoord2 = new Vector2(x + 32, 0),
        TexCoord3 = new Vector2(x + 32, 64)
    };
}
