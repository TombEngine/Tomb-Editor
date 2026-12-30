using System.Collections.Immutable;
using System.Numerics;
using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.AddedFaces;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.Texturing;
using TombLib.Utils;

namespace TombLib.Data.Tests.LevelData.AddedFaces;

/// <summary>That the textures of added faces follow whatever happens to the textures of the level. A face whose texture is gone shows what the face of the sector shows.</summary>
[TestClass]
public sealed class AddedFaceTextureTests
{
    [ClassInitialize]
    public static void LoadCatalogs(TestContext _)
        => CatalogSetup.EnsureLoaded();

    [TestMethod]
    public void ARemovedTextureGoesFromTheFaces()
    {
        Level level = CreateLevel("gone.png", "kept.png");
        AddFaces(level, level.Settings.Textures[0], level.Settings.Textures[1]);

        level.RemoveTextures(texture => texture == level.Settings.Textures[0]);

        Assert.AreEqual(TextureArea.None, FacesOf(level).GetTexture(0));
        Assert.AreEqual(Area(level.Settings.Textures[1]), FacesOf(level).GetTexture(1));
    }

    // A texture that only an added face shows comes along with the rooms of another level, and so do the animations that show it.
    [TestMethod]
    public void RoomsOfAnotherLevelBringTheTexturesOfTheirFaces()
    {
        Level level = CreateLevel("shared.png");
        Level other = CreateLevel("shared.png", "own.png");
        Room room = other.Rooms[0]!;
        AddFaces(other, other.Settings.Textures[0], other.Settings.Textures[1]);
        other.Settings.AnimatedTextureSets.Add(new AnimatedTextureSet { Frames = { new AnimatedTextureFrame { Texture = other.Settings.Textures[1] } } });

        LevelTexture shared = level.Settings.Textures[0], own = other.Settings.Textures[1];
        level.MergeFrom(other, unifyData: true);
        AddedFaceGroup group = room.Sectors[2, 2].Looks.AddedFaces.Single();

        CollectionAssert.AreEqual(new[] { shared, own }, level.Settings.Textures);
        Assert.AreSame(shared, group.GetTexture(0).Texture);
        Assert.AreSame(own, group.GetTexture(1).Texture);
        Assert.AreEqual(1, level.Settings.AnimatedTextureSets.Count);
    }

    [TestMethod]
    public void AMovedAreaOfATextureMovesTheFaces()
    {
        Level level = CreateLevel("from.png", "to.png");
        LevelTexture source = level.Settings.Textures[0], destination = level.Settings.Textures[1];
        AddFaces(level, source, destination);

        var remap = new TextureAreaRemap(source, new Rectangle2(0, 0, 64, 64), destination, new Vector2(128, 0), 1.0f);

        Assert.AreEqual(1, remap.CountIn(level.Rooms[0]!));
        Assert.AreEqual(1, remap.ApplyTo(level.Rooms[0]!));
        Assert.AreSame(destination, FacesOf(level).GetTexture(0).Texture);
        Assert.AreEqual(new Vector2(192, 64), FacesOf(level).GetTexture(0).TexCoord2);
        Assert.AreEqual(Area(destination), FacesOf(level).GetTexture(1));

        var removal = new TextureAreaRemap(destination, new Rectangle2(0, 0, 64, 64), null, Vector2.Zero, 1.0f);

        Assert.AreEqual(1, removal.ApplyTo(level.Rooms[0]!));
        Assert.AreEqual(TextureArea.None, FacesOf(level).GetTexture(1));
    }

    private static Level CreateLevel(params string[] textures)
    {
        Level level = Level.CreateSimpleLevel(TRVersion.Game.TR4);
        level.Settings.Textures.AddRange(textures.Select(texture => new LevelTexture(level.Settings, texture)));

        return level;
    }

    private static void AddFaces(Level level, LevelTexture first, LevelTexture second)
        => level.Rooms[0]!.Sectors[2, 2].Looks.AddFaces(new AddedFaceGroup("Test", new AddedFaceTarget(SectorFace.Floor), [new(0, 0), new(0, 1024), new(1024, 1024), new(1024, 0)],
            [new(0, 1, 2, 3), new(0, 1, 2, 3)], [Area(first), Area(second)]));

    private static AddedFaceGroup FacesOf(Level level)
        => level.Rooms[0]!.Sectors[2, 2].Looks.AddedFaces.Single();

    private static TextureArea Area(LevelTexture texture)
        => new() { Texture = texture, TexCoord1 = new Vector2(64.0f, 0.0f), TexCoord2 = new Vector2(64.0f, 64.0f), TexCoord3 = new Vector2(0.0f, 64.0f) };
}
