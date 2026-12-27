using System.Numerics;
using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.Compilers.TexturePacking;
using TombLib.Utils;
using TombLib.Wad;

namespace TombLib.Tests.LevelData.Compilers.TexturePacking;

/// <summary>A face finds the same texture area through the lookup by texture and corner as when it goes through all areas, and an animation index leaves out no animation that the face shows.</summary>
[TestClass]
[DoNotParallelize]
public sealed class TextureSearchTests
{
    private const float Margin = 5.0f;

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void AFaceFindsTheFirstAreaOfAll(bool forTombEngine)
    {
        TexInfoLookupRules rules = forTombEngine ? TexInfoLookupRules.TombEngine : TexInfoLookupRules.Classic;
        int found = 0;

        for (int seed = 0; seed < 12; seed++)
        {
            var random = new Random(seed);
            Texture[] textures = CreateTextures();
            var areas = new TextureAreaCollection(rules);

            for (int face = 0; face < 500; face++)
            {
                TextureRequest request = CreateRequest(random, textures);
                // With no margin, the search through all areas asks for the same corners.
                TextureMatch? expected = areas.FindNear(request, 0.0f, false, false);
                TextureMatch? actual = areas.Find(request);

                Assert.AreEqual(expected, actual, $"Seed {seed}, face {face}");

                if (actual is null)
                    areas.Add(request);
                else
                    found++;
            }
        }

        Assert.IsTrue(found > 500, $"The faces share too few areas: {found}.");
    }

    [TestMethod]
    public void TheCandidatesHoldEveryAnimationThatAFaceShows()
    {
        int found = 0;

        for (int seed = 0; seed < 12; seed++)
        {
            var random = new Random(seed);
            Texture[] textures = CreateTextures();
            var index = new AnimationIndex(Margin, findCopies: true);
            List<TextureAnimation> animations = [];

            for (int number = 0; number < 30; number++)
            {
                var areas = new TextureAreaCollection(TexInfoLookupRules.Classic);

                for (int frame = random.Next(1, 4); frame > 0; frame--)
                    areas.Add(CreateRequest(random, textures));

                animations.Add(new TextureAnimation(new AnimatedTextureSet(), areas, false));
                index.Add(animations[^1]);
            }

            for (int face = 0; face < 200; face++)
            {
                TextureRequest request = CreateRequest(random, textures);
                List<TextureAnimation> candidates = [.. index.GetCandidates(request, request)];
                List<TextureAnimation> shown = [.. animations.Where(animation => animation.Areas.FindNear(request, Margin, true, true) is not null)];

                CollectionAssert.AreEqual(shown, candidates.Where(shown.Contains).ToList(), $"Seed {seed}, face {face}");
                found += shown.Count;
            }
        }

        Assert.IsTrue(found > 100, $"The faces show too few animations: {found}.");
    }

    // Two files, a copy of the first file without a path, a wad texture, and a wad texture with the picture of one tile of the first file.
    private static Texture[] CreateTextures()
    {
        var settings = new LevelSettings();
        ImageC picture = TexturePictures.ColoredTiles(128, 128, 32, seed: 1);
        ImageC tile = ImageC.CreateNew(32, 32);
        tile.CopyFrom(0, 0, picture, 32, 64, 32, 32);

        return
        [
            new MemoryTexture(settings, "first.png", picture), new MemoryTexture(settings, "second.png", TexturePictures.ColoredTiles(128, 128, 32, seed: 2)),
            new MemoryTexture(settings, string.Empty, picture), new WadTexture(TexturePictures.ColoredTiles(128, 128, 32, seed: 3)), new WadTexture(tile)
        ];
    }

    // The corners lie on a grid most of the time, so that faces meet, and a little beside it otherwise.
    private static TextureRequest CreateRequest(Random random, Texture[] textures)
    {
        Texture texture = textures[random.Next(textures.Length)];
        float size = 16.0f * random.Next(1, 3);
        Vector2 place = new Vector2(random.Next(texture.Image.Width / 16), random.Next(texture.Image.Height / 16)) * 16.0f;

        if (random.Next(3) == 0)
            place += new Vector2(random.NextSingle(), random.NextSingle()) * 6.0f;

        Vector2[] corners = [place, place + new Vector2(size, 0.0f), place + new Vector2(size), place + new Vector2(0.0f, size)];
        int turn = random.Next(4);

        var area = new TextureArea
        {
            Texture = texture,
            TexCoord0 = corners[turn],
            TexCoord1 = corners[(turn + 1) % 4],
            TexCoord2 = corners[(turn + 2) % 4],
            TexCoord3 = corners[(turn + 3) % 4],
            BlendMode = random.Next(4) == 0 ? BlendMode.Additive : BlendMode.Normal
        };

        return new TextureRequest(area, TextureDestination.RoomOrAggressive, random.Next(3) == 0);
    }
}
