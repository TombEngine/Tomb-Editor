using System.Numerics;
using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.Compilers.TexturePacking;
using TombLib.LevelData.Compilers.Util;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.Texturing;
using TombLib.Utils;

namespace TombLib.Tests.LevelData.Compilers.TexturePacking;

/// <summary>A tile that is a frame of an animation is still animated in the compiled level after its texture was copied to a face of another shape, however it was turned (<see cref="FaceTextureCopy"/>).</summary>
[TestClass]
[DoNotParallelize]
public sealed class PastedTextureAnimationTests
{
    private const int Click = Level.FullClickHeight;

    private static readonly VectorInt2 s_place = new(3, 3);

    [ClassInitialize]
    public static void LoadCatalogs(TestContext context)
        => CatalogSetup.EnsureLoaded();

    [TestMethod]
    [DataRow(SectorFace.Wall_PositiveX_QA)]
    [DataRow(SectorFace.Wall_PositiveX_WS)]
    [DataRow(SectorFace.Floor)]
    [DataRow(SectorFace.Ceiling)]
    public void ATriangleOfAnAnimatedTile_StaysAnimatedOnAnyShape(SectorFace face)
    {
        Action<RoomBuilder>[] shapes = [room => Shape(room, face, 2, 0), room => Shape(room, face, 0, 2), room => Shape(room, face, 2, 2)];

        foreach (Action<RoomBuilder> shapeSource in shapes.Take(2))
        {
            foreach (Action<RoomBuilder> shapeTarget in shapes)
            {
                var builder = new LevelBuilder(TRVersion.Game.TR4);
                RoomBuilder source = builder.AddRoom("Source", 7, 7);
                RoomBuilder target = builder.AddRoom("Target", 7, 7, new VectorInt3(20, 0, 0));
                shapeSource(source);
                shapeTarget(target);
                Level level = builder.Build();
                TextureArea tile = AddAnimation(level.Settings);

                Assert.AreEqual(FaceShape.Triangle, source.Room.GetFaceShape(s_place.X, s_place.Y, face));
                Assert.IsTrue(FaceTextureFit.TryFit(source.Room, s_place, face, tile, uvFixer: true, autocorrectCeiling: true, out TextureArea turned));

                for (int i = 0; i < 6; i++)
                {
                    turned.Rotate(1, isTriangle: true);

                    if (i == 3)
                        turned.Mirror(isTriangle: true);

                    source.Room.Sectors[s_place.X, s_place.Y].SetFaceTexture(face, turned);
                    source.Room.Rebuild(relight: false);

                    var plan = new FaceTexturePlan();
                    FaceTextureCopy.Plan(plan, FaceTextureCopy.Read(source.Room, s_place.X, s_place.Y), target.Room, s_place.X, s_place.Y);
                    FaceTextureCopy.Apply(target.Room, plan);

                    TextureArea pasted = target.Room.Sectors[s_place.X, s_place.Y].GetFaceTexture(face);
                    Assert.IsTrue(IsAnimated(level, turned, isTriangle: true), "The copied face stands still.");
                    Assert.IsTrue(IsAnimated(level, pasted, target.Room.GetFaceShape(s_place.X, s_place.Y, face) == FaceShape.Triangle), $"Turn {i}: {string.Join(' ', pasted.TexCoords)}");
                }
            }
        }

        // A floor or a ceiling folds along one diagonal or the other one, or not at all.
        static void Shape(RoomBuilder room, SectorFace shaped, int first, int second)
        {
            int ceiling = Room.DefaultHeight;

            switch (shaped)
            {
                case SectorFace.Wall_PositiveX_QA:
                    room.FloorCorners(s_place.X, s_place.Y, 0, first * Click, second * Click, 0);
                    break;
                case SectorFace.Wall_PositiveX_WS:
                    room.CeilingCorners(s_place.X, s_place.Y, ceiling, ceiling - first * Click, ceiling - second * Click, ceiling);
                    break;
                case SectorFace.Floor:
                    room.FloorCorners(s_place.X, s_place.Y, first == second ? 0 : Click, 0, 0, 0, splitToggled: first < second);
                    break;
                default:
                    room.CeilingCorners(s_place.X, s_place.Y, first == second ? ceiling : ceiling + Click, ceiling, ceiling, ceiling, splitToggled: first < second);
                    break;
            }
        }
    }

    private static bool IsAnimated(Level level, TextureArea area, bool isTriangle)
        => new TexInfoManager(level, new ProgressReporterSimple())
            .AddTexture(new() { Area = area, IsForTriangle = isTriangle, Destination = TextureDestination.RoomOrAggressive }).Animated;

    // Adds an animation of two tiles and gets the first one.
    private static TextureArea AddAnimation(LevelSettings settings)
    {
        var picture = new SizedTexture();
        var set = new AnimatedTextureSet();
        TextureArea[] tiles = [CreateTile(64), CreateTile(128)];

        settings.Textures.Add(picture);
        settings.AnimatedTextureSets.Add(set);

        foreach (TextureArea tile in tiles)
            set.Frames.Add(new AnimatedTextureFrame { Texture = picture, TexCoord0 = tile.TexCoord0, TexCoord1 = tile.TexCoord1, TexCoord2 = tile.TexCoord2, TexCoord3 = tile.TexCoord3 });

        return tiles[0];

        TextureArea CreateTile(int x) => new()
        {
            Texture = picture, TexCoord0 = new Vector2(x, 128), TexCoord1 = new Vector2(x, 64), TexCoord2 = new Vector2(x + 64, 64), TexCoord3 = new Vector2(x + 64, 128)
        };
    }

    private sealed class SizedTexture : LevelTexture
    {
        public SizedTexture()
            => Image = ImageC.CreateNew(256, 256);
    }
}
