using System.Numerics;
using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.AddedFaces;
using TombLib.LevelData.Compilers.TexturePacking.Preview;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorEnums.Extensions;
using TombLib.LevelData.SectorStructs;
using TombLib.LevelData.Texturing;
using TombLib.Utils;

namespace TombLib.Tests.LevelData.Compilers.TexturePacking.Preview;

/// <summary>The view shows the frames of an animation on the faces of a room as the game does, on every kind of face and however its texture lies.</summary>
[TestClass]
[DoNotParallelize]
public sealed class RoomTextureAnimationsTests
{
    private const int FrameSize = 64;
    private const int FrameCount = 3;

    [ClassInitialize]
    public static void LoadCatalogs(TestContext context)
        => CatalogSetup.EnsureLoaded();

    [TestMethod]
    [DataRow(TRVersion.Game.TR1, AnimatedTextureAnimationType.Frames)]
    [DataRow(TRVersion.Game.TR2X, AnimatedTextureAnimationType.Frames)]
    [DataRow(TRVersion.Game.TR3, AnimatedTextureAnimationType.Frames)]
    [DataRow(TRVersion.Game.TR4, AnimatedTextureAnimationType.Frames)]
    [DataRow(TRVersion.Game.TR5, AnimatedTextureAnimationType.Frames)]
    [DataRow(TRVersion.Game.TRNG, AnimatedTextureAnimationType.Frames)]
    [DataRow(TRVersion.Game.TombEngine, AnimatedTextureAnimationType.Frames)]
    [DataRow(TRVersion.Game.TR4, AnimatedTextureAnimationType.UVRotate)]
    [DataRow(TRVersion.Game.TRNG, AnimatedTextureAnimationType.RiverRotate)]
    [DataRow(TRVersion.Game.TRNG, AnimatedTextureAnimationType.HalfRotate)]
    [DataRow(TRVersion.Game.TombEngine, AnimatedTextureAnimationType.UVRotate)]
    public void EveryFaceShowsTheFrameThatItIsPaintedWithFirst(TRVersion.Game version, AnimatedTextureAnimationType type)
    {
        AssertEveryFaceShowsItsFrameFirst(version, type, static level => GetFrame(level, 1));
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR1)]
    [DataRow(TRVersion.Game.TR4)]
    [DataRow(TRVersion.Game.TRNG)]
    [DataRow(TRVersion.Game.TombEngine)]
    public void EveryFaceShowsThePartThatItIsPaintedWithFirst(TRVersion.Game version)
    {
        AssertEveryFaceShowsItsFrameFirst(version, AnimatedTextureAnimationType.Frames, static level =>
        {
            TextureArea frame = GetFrame(level, 1);
            var part = new Rectangle2(FrameSize + 8.0f, 16.0f, FrameSize + 40.0f, 32.0f);

            return frame with { TexCoord0 = part.TopLeft, TexCoord1 = part.TopRight, TexCoord2 = part.BottomRight, TexCoord3 = part.BottomLeft, ParentArea = frame.GetRect() };
        });
    }

    // Paints all faces of a room with a texture of the second frame at every turn, mirrored too.
    private static void AssertEveryFaceShowsItsFrameFirst(TRVersion.Game version, AnimatedTextureAnimationType type, Func<Level, TextureArea> getTexture)
    {
        bool scrolls = type != AnimatedTextureAnimationType.Frames;

        for (int turn = 0; turn < 4; turn++)
        {
            foreach (bool mirrored in new[] { false, true })
            {
                Level level = CreateLevel(version, type);
                Room room = level.Rooms[0];
                int painted = Paint(room, getTexture(level), turn, mirrored);
                IReadOnlyList<AnimatedRoomFace> faces = new RoomTextureAnimations(level.Settings).Find(room);

                Assert.AreEqual(painted, faces.Count, $"Turn {turn}, mirrored {mirrored}: all faces are animated.");
                Assert.IsTrue(faces.Any(static face => face.Corners.Count == 3) && faces.Any(static face => face.Corners.Count == 6), "There are triangles and quads.");
                CollectionAssert.AreEqual(faces.OrderBy(static face => face.FirstVertex).ToArray(), faces.ToArray(), "The faces are in the order of their vertices.");

                foreach (AnimatedRoomFace face in faces)
                {
                    FaceAnimation animation = face.Animation;

                    Assert.AreSame(level.Settings.AnimatedTextureSets[0], animation.Set);
                    Assert.AreEqual(scrolls, animation.Scrolls);
                    Assert.AreEqual(scrolls ? 1 : FrameCount, animation.Frames.Count);
                    Assert.AreEqual(scrolls ? 0 : 1, animation.PaintedFrame);

                    for (int i = 0; i < face.Corners.Count; i++)
                    {
                        Vector2 still = room.Drawn.TextureCoordinates[face.FirstVertex + i];

                        for (int frame = 0; frame < animation.Frames.Count; frame++)
                        {
                            Vector2 expected = still + new Vector2((frame - animation.PaintedFrame) * FrameSize, 0.0f);
                            Vector2 actual = animation.Frames[frame].GetTexCoord(face.Corners[i]);

                            Assert.IsTrue(Vector2.Distance(expected, actual) < 0.01f,
                                $"Turn {turn}, mirrored {mirrored}, vertex {face.FirstVertex + i}, frame {frame}: {expected} is expected, not {actual}.");
                        }
                    }
                }
            }
        }
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR4)]
    [DataRow(TRVersion.Game.TombEngine)]
    public void EachPartOfAFrameShowsThatPartOfTheOtherFrames(TRVersion.Game version)
    {
        Level level = CreateLevel(version, AnimatedTextureAnimationType.Frames);
        Room room = level.Rooms[0];
        var area = new RectangleInt2(1, 1, 2, 2);

        // As the texture map gives it, from the lower left corner on.
        TextureArea whole = TextureAreas.FromRectangle(level.Settings.Textures[0], GetFrame(level, 0).GetRect(), 0, false, BlendMode.Normal, false);

        for (int x = area.X0; x <= area.X1; x++)
        {
            for (int z = area.Y0; z <= area.Y1; z++)
                room.Sectors[x, z].SetFaceTexture(SectorFace.Floor, TextureSpan.ForSector(whole, area, new VectorInt2(x, z)));
        }

        room.BuildGeometry();
        IReadOnlyList<AnimatedRoomFace> faces = new RoomTextureAnimations(level.Settings).Find(room);

        Assert.AreEqual(4, faces.Count);
        Assert.AreEqual(4, faces.Select(static face => face.Animation).Distinct().Count());

        foreach (AnimatedRoomFace face in faces)
        {
            for (int i = 0; i < face.Corners.Count; i++)
            {
                Vector2 still = room.Drawn.TextureCoordinates[face.FirstVertex + i];
                Vector2 last = face.Animation.Frames[2].GetTexCoord(face.Corners[i]);

                Assert.IsTrue(Vector2.Distance(still + new Vector2(2 * FrameSize, 0.0f), last) < 0.01f, $"{last} is not two frames behind {still}.");
            }
        }
    }

    // The parts of a face that added faces divide are the same as those of a frame on faces of sectors.
    [TestMethod]
    [DataRow(TRVersion.Game.TR4)]
    [DataRow(TRVersion.Game.TombEngine)]
    public void AddedFacesShowTheirPartOfTheOtherFrames(TRVersion.Game version)
    {
        Level level = CreateLevel(version, AnimatedTextureAnimationType.Frames);
        Room room = level.Rooms[0];
        AddedFaceCorner[] corners = [new(0, 0), new(1024, 0), new(1024, 1024), new(0, 1024), new(512, 256)];

        foreach (VectorInt2 sector in new VectorInt2[] { new(1, 1), new(3, 1) })
            room.Sectors[sector.X, sector.Y].SetFaceTexture(SectorFace.Floor, GetFrame(level, 0));

        // A pyramid of four triangles, and the whole face once more.
        room.Sectors[3, 1].Looks.AddFaces(new AddedFaceGroup("test.faces", new AddedFaceTarget(SectorFace.Floor), [.. corners], [new(4, 1, 0), new(4, 2, 1), new(4, 3, 2), new(4, 0, 3)]) { CoversFace = true });
        room.Sectors[1, 1].Looks.AddFaces(new AddedFaceGroup("test.faces", new AddedFaceTarget(SectorFace.Floor), [.. corners], [new(3, 2, 1, 0)]));
        room.BuildGeometry();

        IReadOnlyList<AnimatedRoomFace> faces = new RoomTextureAnimations(level.Settings).Find(room);
        int plainVertices = room.Drawn.Positions.Count;

        Assert.AreEqual(1, faces.Count(face => face.FirstVertex < plainVertices), "The covered face is not there.");
        Assert.AreEqual(5, faces.Count(face => face.FirstVertex >= plainVertices));

        AddedRoomTriangle[] triangles = [.. room.Added!.GetTriangles()];

        foreach (AnimatedRoomFace face in faces.Where(face => face.FirstVertex >= plainVertices))
        {
            AddedRoomTriangle triangle = triangles.Single(triangle => triangle.FirstVertex == face.FirstVertex);
            TextureArea shown = room.Added.TextureOf(triangle.Face);
            int[] vertices = face.Corners.Count == 3 ? [0, 1, 2] : [0, 1, 2, 0, 2, 3];

            for (int i = 0; i < vertices.Length; i++)
            {
                Vector2 last = face.Animation.Frames[2].GetTexCoord(face.Corners[i]);
                Assert.IsTrue(Vector2.Distance(shown.GetTexCoord(vertices[i]) + new Vector2(2 * FrameSize, 0.0f), last) < 0.01f, $"{last} is not two frames behind {shown.GetTexCoord(vertices[i])}.");
            }
        }

        // An engine moves whole tiles only.
        level.Settings.AnimatedTextureSets[0].AnimationType = AnimatedTextureAnimationType.UVRotate;
        level.Settings.AnimatedTextureSets[0].UvRotate = 16;

        Assert.AreEqual(0, new RoomTextureAnimations(level.Settings).Find(room).Count(face => triangles.Any(triangle => triangle.FirstVertex == face.FirstVertex && triangle.Face.CornerCount == 3)));
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR4)]
    [DataRow(TRVersion.Game.TombEngine)]
    public void AWallThatBecameATriangleKeepsItsAnimation(TRVersion.Game version)
    {
        Level level = CreateLevel(version, AnimatedTextureAnimationType.Frames);
        Room room = level.Rooms[0];

        // The fourth corner lies outside of the other three, in another cell of the index.
        TextureArea frame = GetFrame(level, 0);
        frame.TexCoord0 = new(100.0f, 0.0f);
        frame.TexCoord1 = new(160.0f, 0.0f);
        frame.TexCoord2 = new(160.0f, FrameSize);
        frame.TexCoord3 = new(80.0f, FrameSize);

        level.Settings.AnimatedTextureSets[0].Frames =
        [
            .. Enumerable.Range(0, FrameCount).Select(number =>
            {
                Vector2 down = new(0.0f, number * FrameSize);

                return new AnimatedTextureFrame
                {
                    Texture = frame.Texture,
                    TexCoord0 = frame.TexCoord0 + down,
                    TexCoord1 = frame.TexCoord1 + down,
                    TexCoord2 = frame.TexCoord2 + down,
                    TexCoord3 = frame.TexCoord3 + down
                };
            })
        ];

        Sector sector = room.Sectors[4, 4];
        sector.Floor.SetHeight(1024);
        room.BuildGeometry();

        foreach (RoomFace face in room.Drawn.Faces)
        {
            if (face.Id.TryGetSector(out SectorFaceIdentity wall) && wall.Position == new VectorInt2(4, 4) && wall.Face.IsWall())
                sector.SetFaceTexture(wall.Face, frame);
        }

        // The sector keeps all four corners of the texture.
        sector.Floor.XnZp = 0;
        room.BuildGeometry();

        IReadOnlyList<AnimatedRoomFace> faces = new RoomTextureAnimations(level.Settings).Find(room);

        Assert.AreEqual(2, faces.Count(static face => face.Corners.Count == 3), "Two walls are triangles.");
        Assert.AreEqual(4, faces.Count);
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR4)]
    [DataRow(TRVersion.Game.TombEngine)]
    public void ARepeatedFramePlaysAsOftenAsItIsRepeated(TRVersion.Game version)
    {
        Level level = CreateLevel(version, AnimatedTextureAnimationType.Frames);
        level.Settings.AnimatedTextureSets[0].Frames[1].Repeat = 3;
        Paint(level.Rooms[0], GetFrame(level, 0), 0, false);

        AnimatedRoomFace face = new RoomTextureAnimations(level.Settings).Find(level.Rooms[0])[0];

        CollectionAssert.AreEqual(new[] { 0, 1, 1, 1, 2 }, face.Animation.Frames.Select(static frame => (int)(frame.GetRect().Start.X / FrameSize)).ToArray());
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TRNG, AnimatedTextureAnimationType.PFrames, false)]
    [DataRow(TRVersion.Game.TombEngine, AnimatedTextureAnimationType.Video, false)]
    [DataRow(TRVersion.Game.TR4, AnimatedTextureAnimationType.PFrames, true)]
    public void FramesThatATriggerMovesAndVideosStandStill(TRVersion.Game version, AnimatedTextureAnimationType type, bool animated)
    {
        Level level = CreateLevel(version, type);
        Paint(level.Rooms[0], GetFrame(level, 0), 0, false);

        Assert.AreEqual(animated, new RoomTextureAnimations(level.Settings).Find(level.Rooms[0]).Count > 0);
    }

    [TestMethod]
    public void AHiddenRoomAndAnOrdinaryTextureHaveNoAnimation()
    {
        Level level = CreateLevel(TRVersion.Game.TR4, AnimatedTextureAnimationType.Frames);
        Room room = level.Rooms[0];
        TextureArea ordinary = GetFrame(level, 0);

        for (int i = 0; i < 4; i++)
            ordinary.SetTexCoord(i, ordinary.GetTexCoord(i) + new Vector2(0.0f, 128.0f));

        Paint(room, ordinary, 0, false);
        Assert.AreEqual(0, new RoomTextureAnimations(level.Settings).Find(room).Count);

        Paint(room, GetFrame(level, 0), 0, false);
        room.Properties.Hidden = true;
        Assert.AreEqual(0, new RoomTextureAnimations(level.Settings).Find(room).Count);
    }

    private static Level CreateLevel(TRVersion.Game version, AnimatedTextureAnimationType type)
    {
        var level = Level.CreateSimpleLevel(version);
        var texture = new MemoryTexture(level.Settings, "animated.png", TexturePictures.ColoredTiles(256, 256, 16, seed: 5));
        level.Settings.Textures.Add(texture);

        var set = new AnimatedTextureSet { Name = "Frames", AnimationType = type, Fps = 6.0f };

        for (int i = 0; i < FrameCount; i++)
        {
            TextureArea frame = GetFrame(level, i);
            set.Frames.Add(new AnimatedTextureFrame { Texture = texture, TexCoord0 = frame.TexCoord0, TexCoord1 = frame.TexCoord1, TexCoord2 = frame.TexCoord2, TexCoord3 = frame.TexCoord3 });
        }

        level.Settings.AnimatedTextureSets.Clear();
        level.Settings.AnimatedTextureSets.Add(set);

        // Split sectors, so the floor and the ceiling have triangles beside the quads.
        Room room = level.Rooms[0];
        room.Sectors[2, 2].Floor.XnZp = 256;
        room.Sectors[3, 3].Ceiling.XpZn = 4096;

        return level;
    }

    private static TextureArea GetFrame(Level level, int number)
    {
        float left = number * FrameSize;

        return new TextureArea
        {
            Texture = level.Settings.Textures[0],
            TexCoord0 = new(left, 0.0f),
            TexCoord1 = new(left + FrameSize, 0.0f),
            TexCoord2 = new(left + FrameSize, FrameSize),
            TexCoord3 = new(left, FrameSize)
        };
    }

    // Paints all faces of the room and gives their number.
    private static int Paint(Room room, TextureArea texture, int turn, bool mirrored)
    {
        room.BuildGeometry();
        SectorFaceIdentity[] faces = [.. room.Drawn.SectorFaces()];

        foreach (SectorFaceIdentity face in faces)
        {
            TextureArea lying = texture;
            bool isTriangle = room.GetFaceShape(face.Position.X, face.Position.Y, face.Face) == FaceShape.Triangle;

            if (isTriangle)
                lying.TexCoord3 = lying.TexCoord2;

            if (mirrored)
                lying.Mirror(isTriangle);

            lying.Rotate(turn, isTriangle);
            room.Sectors[face.Position.X, face.Position.Y].SetFaceTexture(face.Face, lying);
        }

        room.BuildGeometry();
        return faces.Length;
    }
}
