using System.Numerics;
using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.Compilers.TexturePacking;
using TombLib.LevelData.Compilers.TombEngine;
using TombLib.Utils;
using TombLib.Wad;

namespace TombLib.Tests.LevelData.Compilers.TexturePacking;

/// <summary>
/// TombEngine scrolls a texture over the whole atlas of its animation. So the atlas of a set that scrolls is exactly its frame, and each face goes from edge to edge of it, also when the face leaves out a
/// little of the tile. That holds for a set of a wad on a static mesh as for a set of the level on a face of a room.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class ScrollingWadTextureTests
{
    private const float FrameSize = 64.0f;

    private static readonly Vector2 s_frameStart = new(64.0f, 640.0f);

    [ClassInitialize]
    public static void LoadCatalogs(TestContext context)
        => CatalogSetup.EnsureLoaded();

    [TestMethod]
    [DataRow(true, 0.0f)]
    [DataRow(true, 0.6f)]
    [DataRow(false, 0.0f)]
    [DataRow(false, 0.6f)]
    public void AFaceShowsTheWholeAtlasOfAScrollingFrame(bool ofWad, float leftOut)
    {
        ImageC picture = TexturePictures.ColoredTiles(512, 768, (int)FrameSize, seed: 7);
        Level level = Level.CreateSimpleLevel(TRVersion.Game.TombEngine);
        Texture texture = ofWad ? new WadTexture(picture) : new MemoryTexture(level.Settings, "sheet.png", picture);

        var set = new AnimatedTextureSet { Name = "Water", AnimationType = AnimatedTextureAnimationType.UVRotate, TenUvRotateDirection = 0.0f, TenUvRotateSpeed = 0.35f };
        Vector2[] frame = CornersOf(0.0f);
        set.Frames.Add(new AnimatedTextureFrame { Texture = texture, TexCoord0 = frame[0], TexCoord1 = frame[1], TexCoord2 = frame[2], TexCoord3 = frame[3] });

        if (ofWad)
        {
            var wad = new Wad2 { GameVersion = TRVersion.Game.TombEngine };
            WadStatic water = WadFixture.Static(0, (WadTexture)texture, WadMeshLightingType.Normals);

            wad.Statics.Add(water.Id, water);
            wad.AnimatedTextureSets.Add(set);
            level.Settings.Wads.Add(InMemoryWad.Create(wad));
        }
        else
        {
            level.Settings.Textures.Add((LevelTexture)texture);
            level.Settings.AnimatedTextureSets.Add(set);
        }

        var manager = new TombEngineTexInfoManager(level, new ProgressReporterSimple());
        TextureDestination destination = ofWad ? TextureDestination.Static : TextureDestination.RoomOrAggressive;
        Vector2[] shown = CornersOf(leftOut);
        List<FaceTexture> faces = [];

        foreach (BlendMode blendMode in new[] { BlendMode.Normal, BlendMode.AlphaBlend, BlendMode.Additive })
        {
            // The back of a face with two sides shows the corners the other way around.
            foreach (Vector2[] side in new[] { shown, [.. shown.Reverse()] })
            {
                faces.Add(Add(side, blendMode, false));

                // The two halves of the tile, cut along either diagonal.
                for (int first = 0; first < 4; first++)
                    faces.Add(Add([side[first], side[(first + 1) % 4], side[(first + 2) % 4], side[(first + 2) % 4]], blendMode, true));
            }
        }

        // Another texture of the same sheet, which must not come near.
        Vector2 tile = new(FrameSize, 0.0f);
        manager.AddTexture(new TextureRequest(Area([.. frame.Select(corner => corner + tile)], BlendMode.Normal), destination, false));
        manager.LayOutAllData();

        foreach (FaceTexture face in faces)
        {
            Assert.IsTrue(face.Animated);

            TombEngineTexInfo info = manager.GetObjectTextures()[face.TexInfoIndex];
            Tuple<int, int>? animation = manager.GetAnimatedTexture(face.TexInfoIndex);

            Assert.IsNotNull(animation);
            Assert.AreEqual(animation.Item1, info.AtlasIndex, "The engine takes the number of the animation for the number of its atlas.");

            ImageC atlas = manager.AnimatedAtlas[info.AtlasIndex].ColorMap;

            Assert.AreEqual(new VectorInt2((int)FrameSize, (int)FrameSize), atlas.Size);
            Assert.AreEqual(picture.GetPixel(64, 640), atlas.GetPixel(0, 0));
            Assert.AreEqual(picture.GetPixel(127, 703), atlas.GetPixel(63, 63));

            Vector2[] corners = info.TexCoordFloat[..(info.IsForTriangle ? 3 : 4)];

            Assert.IsTrue(corners.All(static corner => corner.X is 0.0f or 1.0f && corner.Y is 0.0f or 1.0f), string.Join(", ", corners));
            Assert.AreEqual(corners.Length, corners.Distinct().Count());
        }

        FaceTexture Add(Vector2[] corners, BlendMode blendMode, bool isTriangle)
            => manager.AddTexture(new TextureRequest(Area(corners, blendMode), destination, isTriangle));

        TextureArea Area(Vector2[] corners, BlendMode blendMode)
            => new() { Texture = texture, BlendMode = blendMode, TexCoord0 = corners[0], TexCoord1 = corners[1], TexCoord2 = corners[2], TexCoord3 = corners[3] };
    }

    // The corners of the tile, each moved inwards by a number of pixels on both axes.
    private static Vector2[] CornersOf(float leftOut)
    {
        float low = leftOut;
        float high = FrameSize - leftOut;

        return [s_frameStart + new Vector2(low, low), s_frameStart + new Vector2(high, low), s_frameStart + new Vector2(high, high), s_frameStart + new Vector2(low, high)];
    }
}
