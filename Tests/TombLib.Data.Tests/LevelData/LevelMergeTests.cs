using System.Numerics;
using TestSupport;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.Utils;

namespace TombLib.Data.Tests.LevelData;

/// <summary>What the rooms of another level bring along from the settings of their level when they are merged into this one.</summary>
[TestClass]
public class LevelMergeTests
{
    [TestInitialize]
    public void LoadCatalogs()
        => CatalogSetup.EnsureLoaded();

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void ALevelWithoutTexturesTakesAllOfTheOther(bool unifyData)
    {
        Level level = CreateLevel();
        Level other = CreateLevel("first.png", "second.png");
        AnimatedTextureSet animation = AddAnimation(other, 0);
        Room room = other.Rooms[0];
        SetTexture(room, 1, SectorFace.Floor, other.Settings.Textures[0]);

        level.MergeFrom(other, unifyData);

        CollectionAssert.AreEqual(other.Settings.Textures, level.Settings.Textures);
        Assert.AreSame(animation, level.Settings.AnimatedTextureSets.Single());
        Assert.AreSame(other.Settings.Textures[0], TextureOf(room, 1, SectorFace.Floor));
        Assert.AreSame(level, room.Level);
    }

    [TestMethod]
    public void WithoutUnifiedDataALevelKeepsItsTexturesAndTheFacesKeepTheirs()
    {
        Level level = CreateLevel("shared.png");
        Level other = CreateLevel("shared.png", "own.png");
        Room room = other.Rooms[0];
        AddAnimation(other, 1);
        SetTexture(room, 1, SectorFace.Floor, other.Settings.Textures[0]);
        SetTexture(room, 2, SectorFace.Floor, other.Settings.Textures[1]);

        LevelTexture kept = level.Settings.Textures[0];
        level.MergeFrom(other, unifyData: false);

        Assert.AreSame(kept, level.Settings.Textures.Single());
        Assert.AreEqual(0, level.Settings.AnimatedTextureSets.Count);
        Assert.AreSame(other.Settings.Textures[0], TextureOf(room, 1, SectorFace.Floor));
        Assert.AreSame(other.Settings.Textures[1], TextureOf(room, 2, SectorFace.Floor));
    }

    // A picture that both levels have is one afterwards. One that only the other level has comes along if a face shows it, with the animations that show it.
    [TestMethod]
    public void WithUnifiedDataTheFacesTakeTheTexturesOfTheLevel_AndNewOnesComeWithTheirAnimations()
    {
        Level level = CreateLevel("shared.png");
        Level other = CreateLevel("shared.png", "own.png", "unused.png");
        Room room = other.Rooms[0];
        AnimatedTextureSet animation = AddAnimation(other, 1, 0);
        AddAnimation(other, 0);
        AddAnimation(other, 2);

        SetTexture(room, 1, SectorFace.Ceiling, other.Settings.Textures[1]);
        SetTexture(room, 1, SectorFace.Floor, other.Settings.Textures[0]);
        SetTexture(room, 2, SectorFace.Floor, other.Settings.Textures[1]);
        room.Sectors[2, 2].SetFaceTexture(SectorFace.Ceiling, TextureArea.Invisible);

        LevelTexture shared = level.Settings.Textures[0], own = other.Settings.Textures[1];
        level.MergeFrom(other, unifyData: true);

        CollectionAssert.AreEqual(new[] { shared, own }, level.Settings.Textures);
        Assert.AreSame(shared, TextureOf(room, 1, SectorFace.Floor));
        Assert.AreSame(own, TextureOf(room, 1, SectorFace.Ceiling));
        Assert.AreSame(own, TextureOf(room, 2, SectorFace.Floor));
        Assert.AreEqual(TextureArea.Invisible, room.Sectors[2, 2].GetFaceTexture(SectorFace.Ceiling));
        CollectionAssert.AreEqual(new[] { SectorFace.Ceiling, SectorFace.Floor }, room.Sectors[1, 1].GetFaceTextures().Keys.ToArray(), "The order of the faces stays.");

        AnimatedTextureSet added = level.Settings.AnimatedTextureSets.Single();
        Assert.AreNotSame(animation, added);
        Assert.AreSame(own, added.Frames[0].Texture);
        Assert.AreSame(shared, added.Frames[1].Texture);
        Assert.AreSame(other.Settings.Textures[0], animation.Frames[1].Texture, "The other level keeps its animation.");
    }

    // The cameras of one sequence stay together under a number that neither level uses.
    [TestMethod]
    public void AFlybySequenceThatTheLevelHasGetsAFreeNumber()
    {
        Level level = CreateLevel();
        Level other = CreateLevel();
        level.Rooms[0].AddObject(level, new FlybyCameraInstance { Sequence = 0 });
        level.Rooms[0].AddObject(level, new FlybyCameraInstance { Sequence = 3 });
        FlybyCameraInstance[] cameras = [.. new ushort[] { 3, 5, 3, 0 }.Select(static sequence => new FlybyCameraInstance { Sequence = sequence })];

        foreach (FlybyCameraInstance camera in cameras)
            other.Rooms[0].AddObject(other, camera);

        level.MergeFrom(other, unifyData: true);

        CollectionAssert.AreEqual(new ushort[] { 1, 5, 1, 2 }, cameras.Select(static camera => camera.Sequence).ToArray());
    }

    private static Level CreateLevel(params string[] textures)
    {
        Level level = Level.CreateSimpleLevel(TRVersion.Game.TR4);
        level.Settings.Textures.AddRange(textures.Select(texture => new LevelTexture(level.Settings, texture)));

        return level;
    }

    private static AnimatedTextureSet AddAnimation(Level level, params int[] textures)
    {
        var animation = new AnimatedTextureSet();
        animation.Frames.AddRange(textures.Select(texture => new AnimatedTextureFrame { Texture = level.Settings.Textures[texture] }));
        level.Settings.AnimatedTextureSets.Add(animation);

        return animation;
    }

    private static void SetTexture(Room room, int x, SectorFace face, Texture texture)
        => room.Sectors[x, x].SetFaceTexture(face, new TextureArea
        {
            Texture = texture,
            TexCoord1 = new Vector2(64.0f, 0.0f),
            TexCoord2 = new Vector2(64.0f, 64.0f),
            TexCoord3 = new Vector2(0.0f, 64.0f)
        });

    private static Texture TextureOf(Room room, int x, SectorFace face)
        => room.Sectors[x, x].GetFaceTexture(face).Texture;
}
