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
    private static readonly SizedTexture s_sized = new();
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

    // Each pair of outlines of a wall: whole, sloped, and triangles with the tip at either end and at several heights. The tiles lie also at the edges of the picture and have odd sizes, and they
    // were turned and mirrored before the fill. The copy shows at each corner what a fill of the target shows there.
    [TestMethod]
    [DataRow(SectorFace.Wall_PositiveX_QA)]
    [DataRow(SectorFace.Wall_PositiveX_WS)]
    public void ATriangularWallOnAnyOther_ShowsWhatAFillShows(SectorFace face)
    {
        (int First, int Second)[] outlines = [(2, 2), (2, 0), (0, 2), (3, 1), (1, 3), (3, 0), (0, 3)];
        int refitted = 0;

        foreach ((int First, int Second) from in outlines)
        {
            foreach ((int First, int Second) to in outlines)
            {
                (Room source, Room target) = CreateRooms(room => ShapeWall(room, face, from), room => ShapeWall(room, face, to));

                if (source.GetFaceShape(s_place.X, s_place.Y, face) != FaceShape.Triangle)
                    continue;

                foreach (TextureArea picture in GetTiles().SelectMany(GetTurns))
                {
                    TextureArea laid = FitTo(source, face, picture);
                    Set(source, face, laid);
                    CopyAll(source, target);

                    TextureArea shown = target.Sectors[3, 3].GetFaceTexture(face);
                    FaceShape shape = target.GetFaceShape(s_place.X, s_place.Y, face);
                    string message = $"{face} {from} on {to}";

                    AssertSameCoordinates(FitTo(target, face, picture), shown, shape, message);
                    Assert.IsFalse(shape == FaceShape.Quad ? shown.AreQuadCoordsOutOfBounds(float.MaxValue) : shown.AreTriangleCoordsOutOfBounds(float.MaxValue), message);
                    Assert.AreEqual((picture.BlendMode, picture.DoubleSided, picture.ParentArea), (shown.BlendMode, shown.DoubleSided, shown.ParentArea));
                    Assert.AreEqual(0, Plan(source, target).Writes.Count, message);

                    if (from == to)
                        Assert.AreEqual(laid, shown, message);

                    refitted++;
                }
            }
        }

        Assert.AreEqual(4 * outlines.Length * 5 * 8, refitted);
    }

    // The user can turn and mirror the texture on the triangle itself. Its exact continuation would show the neighboring tiles then.
    [TestMethod]
    [DataRow(SectorFace.Wall_PositiveX_QA)]
    [DataRow(SectorFace.Wall_PositiveX_WS)]
    public void ATurnedTriangleOfAWall_StaysInItsTile(SectorFace face)
    {
        (int First, int Second)[] outlines = [(2, 0), (0, 2), (2, 2), (2, 1), (3, 1), (1, 3)];

        foreach ((int First, int Second) from in outlines)
        {
            foreach ((int First, int Second) to in outlines)
            {
                (Room source, Room target) = CreateRooms(room => ShapeWall(room, face, from), room => ShapeWall(room, face, to));

                if (source.GetFaceShape(s_place.X, s_place.Y, face) != FaceShape.Triangle)
                    continue;

                foreach (TextureArea tile in GetTiles())
                {
                    foreach (TextureArea turned in GetTurnsOfTriangle(FitTo(source, face, tile)))
                    {
                        Set(source, face, turned);
                        CopyAll(source, target);
                        AssertInTile(tile, target.Sectors[3, 3].GetFaceTexture(face), $"{face} {from} on {to}");

                        if (from == to)
                            Assert.AreEqual(turned, target.Sectors[3, 3].GetFaceTexture(face));

                        // The tip is at the height of an end of the edge, so the triangle is half of the tile and can always be continued to all of it.
                        if (target.GetFaceShape(s_place.X, s_place.Y, face) == FaceShape.Quad)
                            Assert.IsFalse(target.Sectors[3, 3].GetFaceTexture(face).TextureIsTriangle, "The texture is smeared.");
                    }
                }
            }
        }
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void ATurnedTriangleOfAFloorOrACeiling_StaysInItsTile(bool isFloor)
    {
        SectorFace[] faces = isFloor ? [SectorFace.Floor, SectorFace.Floor_Triangle2] : [SectorFace.Ceiling, SectorFace.Ceiling_Triangle2];

        foreach (Action<RoomBuilder> shapeSource in GetShapes(isFloor).Skip(1))
        {
            foreach (Action<RoomBuilder> shapeTarget in GetShapes(isFloor))
            {
                (Room source, Room target) = CreateRooms(shapeSource, shapeTarget);

                foreach (TextureArea tile in GetTiles())
                {
                    TextureArea[] first = [.. GetTurnsOfTriangle(FitTo(source, faces[0], tile))];
                    TextureArea[] second = [.. GetTurnsOfTriangle(FitTo(source, faces[1], tile))];

                    for (int i = 0; i < first.Length; i++)
                    {
                        Set(source, faces[0], first[i]);
                        Set(source, faces[1], second[i]);
                        CopyAll(source, target);

                        foreach (SectorFace face in faces)
                            AssertInTile(tile, target.Sectors[3, 3].GetFaceTexture(face), face.ToString());

                        if (target.GetFaceShape(s_place.X, s_place.Y, faces[0]) == FaceShape.Quad)
                            Assert.IsFalse(target.Sectors[3, 3].GetFaceTexture(faces[0]).TextureIsTriangle, "The texture is smeared.");
                    }
                }
            }
        }
    }

    // Random rooms have triangles whose tip is above, below and between the ends of the edge, also along diagonals and between splits.
    [TestMethod]
    public void ATriangularWallOfARandomRoom_ShowsWhatAFillShows()
    {
        var outlines = new List<WallTriangle>();
        int refitted = 0;

        for (int seed = 0; seed < Seeds; seed++)
        {
            (Room source, Room target) = (CreateRandomRoom(seed), CreateRandomRoom(seed + Seeds));
            TextureArea picture = Picture(32);

            foreach (SectorFaceIdentity face in source.Drawn.SectorFaces().Where(static face => face.Face.IsWall()).ToArray())
            {
                Assert.IsTrue(FaceTextureFit.TryFit(source, face.Position, face.Face, picture, uvFixer: true, autocorrectCeiling: true, out TextureArea laid));
                source.Sectors[face.Position.X, face.Position.Y].SetFaceTexture(face.Face, laid);
            }

            CopyAll(source, target);

            foreach (RoomFace drawn in source.Drawn.Faces.Where(static face => face.SectorFace().Face.IsWall() && face.Shape == FaceShape.Triangle))
            {
                SectorFaceIdentity face = drawn.SectorFace();
                outlines.Add(WallTriangle.Of(source.Drawn, drawn));

                if (!target.Drawn.TryGet(new FaceId(face), out RoomFace there))
                    continue;

                Assert.IsTrue(FaceTextureFit.TryFit(target, face.Position, face.Face, picture, uvFixer: true, autocorrectCeiling: true, out TextureArea filled));
                AssertSameCoordinates(filled, target.Sectors[face.Position.X, face.Position.Y].GetFaceTexture(face.Face), there.Shape, $"Seed {seed}, {face}");
                refitted++;
            }
        }

        Assert.IsTrue(refitted > 50, $"{refitted} walls.");
        Assert.IsTrue(outlines.TrueForAll(static outline => outline.Top > outline.Bottom || !outline.HasEdge), "The first corner after the tip is above the last one.");
        Assert.AreEqual(2, outlines.Select(static outline => outline.HasTipOnLeft).Distinct().Count());
        Assert.IsTrue(outlines.Exists(static outline => outline.Tip > outline.Top) && outlines.Exists(static outline => outline.Tip < outline.Bottom)
            && outlines.Exists(static outline => outline.Tip > outline.Bottom && outline.Tip < outline.Top));
    }

    // Half of a tile on a wall whose tip is anywhere, and a mirrored part of a tile: the square gets the whole tile.
    [TestMethod]
    [DataRow(SectorFace.Wall_PositiveX_QA)]
    [DataRow(SectorFace.Wall_PositiveX_WS)]
    public void AnyPartOfATileOnATriangularWall_GivesTheSquareTheTile(SectorFace face)
    {
        foreach ((int, int) outline in ((int, int)[])[(2, 0), (0, 2)])
        {
            foreach (int behind in (int[])[0, 1, 2])
            {
                (Room source, Room target) = CreateRooms(room => ShapeWall(room, face, outline, behind), room => ShapeWall(room, face, (2, 2)));
                Assert.AreEqual(FaceShape.Triangle, source.GetFaceShape(s_place.X, s_place.Y, face));

                foreach (TextureArea tile in GetTiles())
                {
                    TextureArea half = tile;
                    half.TexCoord3 = half.TexCoord2;

                    foreach (TextureArea laid in GetTurnsOfTriangle(half).Concat(GetTurnsOfTriangle(FitTo(source, face, tile))))
                    {
                        Set(source, face, laid);
                        CopyAll(source, target);

                        TextureArea shown = target.Sectors[3, 3].GetFaceTexture(face);
                        string message = $"{outline} with the tip at {behind}";
                        AssertInTile(tile, shown, message);
                        Assert.AreEqual(4, shown.TexCoords.Select(static point => (MathF.Round(point.X, 1), MathF.Round(point.Y, 1))).Distinct().Count(), message);
                        Assert.AreEqual(Math.Abs(tile.QuadArea), Math.Abs(shown.QuadArea), 0.1f, message);
                    }
                }
            }
        }
    }

    // Half of a slanted picture does not hold the corner that a square needs besides.
    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void TheHalvesOfASlantedPicture_ShowItOnEachShape(bool isFloor)
    {
        foreach (TextureArea picture in GetSlantedPictures().SelectMany(GetTurns))
        {
            foreach (Action<RoomBuilder> shapeSource in GetShapes(isFloor).Skip(1))
            {
                foreach (Action<RoomBuilder> shapeTarget in GetShapes(isFloor))
                {
                    (Room source, Room target) = CreateRooms(shapeSource, shapeTarget);
                    LayPicture(source, isFloor, picture);

                    Assert.AreEqual(0, CopyAll(source, target).NotDrawn);

                    foreach (RoomFace face in SurfacesOf(target, isFloor).ToArray())
                        AssertSameCoordinates(FitTo(target, face.SectorFace().Face, picture), target.Sectors[3, 3].GetFaceTexture(face.SectorFace().Face), face.Shape, picture.ToString()!);
                }
            }
        }
    }

    // No turn of these three points continues inside their rectangle.
    [TestMethod]
    [DataRow(100, 100, 130, 164, 100, 100, 134, 56, DisplayName = "The picture goes on around the triangle")]
    [DataRow(0, 0, 0, 64, 0, 0, 64, 0, DisplayName = "The picture ends beside the triangle")]
    public void ATriangleThatFitsInNoTurn_IsNotPinchedOnASquareAndStaysOnATriangle(int x, int y, float leftBottomX, float leftBottomY, float leftTopX, float leftTopY, float rightTopX, float rightTopY)
    {
        const SectorFace face = SectorFace.Wall_PositiveX_QA;
        Vector2 start = new(x, y);
        var triangle = new TextureArea { Texture = s_sized, TexCoord0 = start, TexCoord1 = start + new Vector2(64, 20), TexCoord2 = start + new Vector2(30, 64), TexCoord3 = start + new Vector2(30, 64) };

        (Room source, Room onTriangle) = CreateRooms(static room => ShapeWall(room, face, (0, 2)), static room => ShapeWall(room, face, (2, 0)));
        Set(source, face, triangle);
        CopyAll(source, onTriangle);
        Assert.AreEqual(triangle, onTriangle.Sectors[3, 3].GetFaceTexture(face));

        (source, Room onSquare) = CreateRooms(static room => ShapeWall(room, face, (0, 2)), static room => ShapeWall(room, face, (2, 2)));
        Set(source, face, triangle);
        CopyAll(source, onSquare);
        TextureArea shown = onSquare.Sectors[3, 3].GetFaceTexture(face);

        CollectionAssert.AreEqual(new Vector2[] { new(leftBottomX, leftBottomY), new(leftTopX, leftTopY), new(rightTopX, rightTopY) }, shown.TexCoords[..3], string.Join(' ', shown.TexCoords));
    }

    // One corner of the tile is a pixel off, so the continued picture ends a pixel beyond the page. The square gets the whole tile then, turned and mirrored as the triangle shows it.
    [TestMethod]
    [DataRow(SectorFace.Floor)]
    [DataRow(SectorFace.Ceiling)]
    [DataRow(SectorFace.Wall_PositiveX_QA)]
    [DataRow(SectorFace.Wall_PositiveX_WS)]
    public void ASlantedTileAtTheEndOfThePage_KeepsItsTurnOnASquare(SectorFace face)
    {
        bool isWall = face.IsWall();
        int wholeTiles = 0;

        foreach (Action<RoomBuilder> shapeSource in isWall
            ? [room => ShapeWall(room, face, (2, 0)), room => ShapeWall(room, face, (0, 2))]
            : GetShapes(face.IsFloor()).Skip(1))
        {
            (Room source, Room target) = CreateRooms(shapeSource, room =>
            {
                if (isWall)
                    ShapeWall(room, face, (2, 2));
            });

            foreach (Vector2 start in (Vector2[])[new(0, 96), new(192, 96), new(96, 0), new(96, 192), new(96, 96)])
            {
                Vector2 end = start + new Vector2(64);

                foreach (TextureArea tile in GetTurns(new TextureArea { Texture = s_sized, TexCoord0 = new Vector2(start.X, end.Y), TexCoord1 = start, TexCoord2 = new Vector2(end.X, start.Y), TexCoord3 = end }))
                {
                    Vector2 pixel = Vector2.Normalize(tile.TexCoord1 - tile.TexCoord0);

                    for (int corner = 0; corner < 4; corner++)
                    {
                        TextureArea slanted = tile;
                        slanted.SetTexCoord(corner, tile.GetTexCoord(corner) + (corner is 0 or 3 ? pixel : -pixel));

                        if (isWall)
                            Set(source, face, FitTo(source, face, slanted));
                        else
                            LayPicture(source, face.IsFloor(), slanted);

                        CopyAll(source, target);
                        TextureArea shown = target.Sectors[3, 3].GetFaceTexture(face);
                        TextureArea expected = FitTo(target, face, tile);

                        for (int i = 0; i < 4; i++)
                            Assert.IsTrue(Vector2.Distance(expected.GetTexCoord(i), shown.GetTexCoord(i)) < 1.5f, $"{string.Join(' ', slanted.TexCoords)}: {string.Join(' ', expected.TexCoords)} and {string.Join(' ', shown.TexCoords)}");

                        if (shown == expected)
                            wholeTiles++;
                    }
                }
            }
        }

        Assert.IsTrue(wholeTiles > 0, "No picture ended beyond the page.");
    }

    // The rounding of the coordinates grows on a thin, steep triangle far down on a tall page.
    [TestMethod]
    public void ASteepTriangleOnATallPage_ShowsWhatAFillShows()
    {
        var page = new SizedTexture(512, 8192);

        foreach (int slope in (int[])[1, 7])
        {
            (Room source, Room target) = CreateRooms(room => Shape(room, slope), static room => room.FloorCorners(s_place.X, s_place.Y, 0, 2 * Click, 2 * Click, 0));
            Assert.AreEqual(FaceShape.Triangle, source.GetFaceShape(s_place.X, s_place.Y, SectorFace.Wall_PositiveX_QA));

            foreach (float size in (float[])[63, 64, 128, 256])
            {
                var tile = new TextureArea
                {
                    Texture = page, TexCoord0 = new Vector2(64.5f, 8192), TexCoord1 = new Vector2(64.5f, 8192 - size), TexCoord2 = new Vector2(64.5f + size, 8192 - size), TexCoord3 = new Vector2(64.5f + size, 8192)
                };

                foreach (TextureArea picture in GetTurns(tile))
                {
                    Set(source, SectorFace.Wall_PositiveX_QA, FitTo(source, SectorFace.Wall_PositiveX_QA, picture));
                    CopyAll(source, target);

                    TextureArea shown = target.Sectors[3, 3].GetFaceTexture(SectorFace.Wall_PositiveX_QA);
                    Assert.IsTrue(picture.TexCoords.Zip(shown.TexCoords).All(static pair => Vector2.Distance(pair.First, pair.Second) < 0.1f), string.Join(' ', shown.TexCoords));
                }
            }
        }

        static void Shape(RoomBuilder room, int slope)
        {
            room.FloorCorners(s_place.X, s_place.Y, 0, slope * Click + 32, 0, 0);
            room.FloorCorners(s_place.X + 1, s_place.Y, slope * Click, 0, 0, 0);
        }
    }

    [TestMethod]
    public void ATriangularWallWithoutAnUprightEdge_KeepsItsTexture()
    {
        (Room source, Room target) = CreateRooms(static room => room.FloorCorners(s_place.X, s_place.Y, 0, 2 * Click, 0, 0), static room => room.Floor(new RectangleInt2(s_place, s_place), 2 * Click));
        TextureArea texture = FitTo(source, SectorFace.Wall_PositiveX_QA, Picture(0));
        Set(source, SectorFace.Wall_PositiveX_QA, texture);

        var plan = new FaceTexturePlan();
        FaceTextureCopy.Plan(plan, [FaceTextureCopy.Read(source, s_place.X, s_place.Y).Single() with { WallTriangle = new WallTriangle(true, 0.0f, 0.0f, 1.0f) }], target, s_place.X, s_place.Y);

        Assert.AreEqual(texture, plan.Writes.Single().Texture);
    }

    // The wall was a square when it got its texture, and one corner was moved later.
    [TestMethod]
    public void ATriangularWallWithTheTextureOfASquare_GivesTheSquareAllOfIt()
    {
        (Room source, Room target) = CreateRooms(static room => room.FloorCorners(s_place.X, s_place.Y, 0, 2 * Click, 0, 0), static room => room.Floor(new RectangleInt2(s_place, s_place), 2 * Click));
        Set(source, SectorFace.Wall_PositiveX_QA, Picture(0));

        CopyAll(source, target);

        Assert.AreEqual(Picture(0), target.Sectors[3, 3].GetFaceTexture(SectorFace.Wall_PositiveX_QA));
    }

    [TestMethod]
    public void AFaceThatKeptOnlyTheAreaOfItsTexture_CountsAsOneWithoutATexture()
    {
        (Room source, Room target) = CreateRooms(static _ => { }, static _ => { });
        Set(source, SectorFace.Floor, Picture(0) with { Texture = null });
        Set(target, SectorFace.Floor, Picture(64));

        FaceTexturePlan plan = CopyAll(source, target);

        Assert.AreEqual((0, 0, 0), (plan.NotDrawn, plan.WithoutTexture, plan.Writes.Count));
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
        FaceTextureCopy.Plan(plan, [unknown with { Texture = unknown.Texture with { Texture = UnknownTexture.Instance } }], target, s_place.X, s_place.Y);

        Assert.AreEqual((0, 1, 0), (plan.NotDrawn, plan.WithoutTexture, plan.Writes.Count));
    }

    private static void AssertSameCoordinates(TextureArea expected, TextureArea actual, FaceShape shape, string message)
    {
        for (int i = 0; i < (shape == FaceShape.Quad ? 4 : 3); i++)
            Assert.IsTrue(Vector2.Distance(expected.GetTexCoord(i), actual.GetTexCoord(i)) < Tolerance, $"{message}: {string.Join(' ', expected.TexCoords)} and {string.Join(' ', actual.TexCoords)}");
    }

    private static void AssertInTile(TextureArea tile, TextureArea shown, string message)
    {
        Rectangle2 rectangle = tile.GetRect();

        for (int i = 0; i < 4; i++)
        {
            Vector2 point = shown.GetTexCoord(i);
            Assert.IsTrue(Vector2.Distance(point, Vector2.Clamp(point, rectangle.Start, rectangle.End)) < 2 * Tolerance, $"{message}: {rectangle} and {string.Join(' ', shown.TexCoords)}");
        }
    }

    // The height behind moves the lower or upper end of the wall where the other height is zero, so that a triangle has its tip there.
    private static void ShapeWall(RoomBuilder room, SectorFace face, (int First, int Second) heights, int behind = 0)
    {
        (int first, int second) = (heights.First == 0 ? behind : heights.First, heights.Second == 0 ? behind : heights.Second);
        (int firstBehind, int secondBehind) = (heights.First == 0 ? behind : 0, heights.Second == 0 ? behind : 0);
        int x = s_place.X;
        int z = s_place.Y;

        if (face == SectorFace.Wall_PositiveX_QA)
        {
            room.FloorCorners(x, z, 0, first * Click, second * Click, 0);
            room.FloorCorners(x + 1, z, firstBehind * Click, 0, 0, secondBehind * Click);
        }
        else
        {
            room.CeilingCorners(x, z, Room.DefaultHeight, Room.DefaultHeight - first * Click, Room.DefaultHeight - second * Click, Room.DefaultHeight);
            room.CeilingCorners(x + 1, z, Room.DefaultHeight - firstBehind * Click, Room.DefaultHeight, Room.DefaultHeight, Room.DefaultHeight - secondBehind * Click);
        }
    }

    // A diamond in the corner of the picture and a parallelogram.
    private static IEnumerable<TextureArea> GetSlantedPictures() =>
    [
        new() { Texture = s_sized, TexCoord0 = new Vector2(192, 224), TexCoord1 = new Vector2(224, 192), TexCoord2 = new Vector2(256, 224), TexCoord3 = new Vector2(224, 256) },
        new() { Texture = s_sized, TexCoord0 = new Vector2(64, 128), TexCoord1 = new Vector2(80, 64), TexCoord2 = new Vector2(144, 64), TexCoord3 = new Vector2(128, 128) }
    ];

    // In the middle of the picture, at two edges of it, with odd sizes, and as wide as the picture.
    private static IEnumerable<TextureArea> GetTiles()
    {
        foreach ((float x, float y, float width, float height) in new[] { (64.0f, 64.0f, 64.0f, 64.0f), (192.0f, 192.0f, 64.0f, 64.0f), (0.0f, 222.7f, 21.7f, 33.3f), (206.0f, 0.0f, 50.0f, 37.0f), (0.0f, 0.0f, 256.0f, 128.0f) })
        {
            yield return new TextureArea
            {
                Texture = s_sized, TexCoord0 = new Vector2(x, y + height), TexCoord1 = new Vector2(x, y), TexCoord2 = new Vector2(x + width, y), TexCoord3 = new Vector2(x + width, y + height),
                BlendMode = BlendMode.Additive, DoubleSided = true, ParentArea = new Rectangle2(1, 2, 3, 4)
            };
        }
    }

    private static IEnumerable<TextureArea> GetTurns(TextureArea texture)
        => GetTurns(texture, count: 4, isTriangle: false);

    private static IEnumerable<TextureArea> GetTurnsOfTriangle(TextureArea texture)
        => GetTurns(texture, count: 3, isTriangle: true);

    private static IEnumerable<TextureArea> GetTurns(TextureArea texture, int count, bool isTriangle)
    {
        for (int i = 0; i < 2; i++)
        {
            for (int turn = 0; turn < count; turn++)
            {
                yield return texture;
                texture.Rotate(1, isTriangle);
            }

            texture.Mirror(isTriangle);
        }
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

    private sealed class SizedTexture : LevelTexture
    {
        public SizedTexture(int width = 256, int height = 256)
            => Image = ImageC.CreateNew(width, height);
    }
}
