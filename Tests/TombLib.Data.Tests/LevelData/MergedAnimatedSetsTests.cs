using System.Numerics;
using TestSupport;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.Utils;

namespace TombLib.Data.Tests.LevelData;

/// <summary>Which animated texture sets come along when the rooms of another level are merged into this one.</summary>
[TestClass]
public class MergedAnimatedSetsTests
{
    [TestInitialize]
    public void LoadCatalogs()
        => CatalogSetup.EnsureLoaded();

    // The first set brings a second new texture, which the second set shows, and that one a third. A set that shows only a texture that no face brings stays away.
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void EverySetThatShowsANewTextureComesAlongOnce(bool facesShowAllTextures)
    {
        Level level = CreateLevel("own.png");
        Level other = CreateLevel("first.png", "second.png", "third.png", "unused.png");
        List<LevelTexture> textures = other.Settings.Textures;

        AddSet(other, textures[2], textures[1]);
        AddSet(other, textures[0], textures[1]);
        AddSet(other, textures[2]);
        AddSet(other, textures[3]);

        for (int i = 0; i < (facesShowAllTextures ? 3 : 1); ++i)
            other.Rooms[0].Sectors[1 + i, 1].SetFaceTexture(SectorFace.Floor, new TextureArea { Texture = textures[i], TexCoord1 = Vector2.UnitX, TexCoord2 = Vector2.One });

        level.MergeFrom(other, unifyData: true);

        string[] expected = ["first second", "third second", "third"];

        CollectionAssert.AreEquivalent(expected, level.Settings.AnimatedTextureSets.Select(NameOf).ToArray());
        CollectionAssert.AreEquivalent(new[] { "own", "first", "second", "third" }, level.Settings.Textures.Select(NameOf).ToArray());
    }

    private static string NameOf(AnimatedTextureSet set)
        => string.Join(' ', set.Frames.Select(static frame => NameOf((LevelTexture)frame.Texture)));

    private static string NameOf(LevelTexture texture)
        => Path.GetFileNameWithoutExtension(texture.Path);

    private static Level CreateLevel(params string[] textures)
    {
        Level level = Level.CreateSimpleLevel(TRVersion.Game.TR4);
        level.Settings.Textures.AddRange(textures.Select(texture => new LevelTexture(level.Settings, texture)));

        return level;
    }

    private static void AddSet(Level level, params LevelTexture[] textures)
    {
        var set = new AnimatedTextureSet();
        set.Frames.AddRange(textures.Select(static texture => new AnimatedTextureFrame { Texture = texture }));
        level.Settings.AnimatedTextureSets.Add(set);
    }
}
