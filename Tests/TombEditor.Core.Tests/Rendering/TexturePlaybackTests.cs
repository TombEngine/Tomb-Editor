using System.Numerics;
using TestSupport;
using TombEditor.Rendering;
using TombLib.LevelData;
using TombLib.LevelData.Compilers.TexturePacking.Preview;

namespace TombEditor.Tests.Rendering;

/// <summary>Which picture an animated face shows at a time, and when it shows the next one.</summary>
[TestClass]
public sealed class TexturePlaybackTests
{
    [TestMethod]
    public void TheFramesFollowEachOtherFromThePaintedOneAtTheSpeedOfTheSet()
    {
        Level level = AnimatedLevel.Create(TRVersion.Game.TR4);
        level.Settings.AnimatedTextureSets[0].Fps = 8.0f;
        TexturePlayback playback = Create(level, 1);

        int[] frames = [.. Enumerable.Range(0, 7).Select(step => playback.GetPicture(TimeSpan.FromMilliseconds(step * 125 + 1)).Frame)];

        CollectionAssert.AreEqual(new[] { 1, 2, 0, 1, 2, 0, 1 }, frames);
        Assert.AreEqual(TimeSpan.FromMilliseconds(125), playback.GetNextChange(TimeSpan.Zero));
        Assert.AreEqual(TimeSpan.FromMilliseconds(250), playback.GetNextChange(TimeSpan.FromMilliseconds(125)));
    }

    [TestMethod]
    public void ARepeatedFrameChangesNothing()
    {
        Level level = AnimatedLevel.Create(TRVersion.Game.TR4);
        level.Settings.AnimatedTextureSets[0].Fps = 8.0f;
        level.Settings.AnimatedTextureSets[0].Frames[0].Repeat = 3;
        TexturePlayback playback = Create(level, 0);

        Assert.AreEqual(TimeSpan.FromMilliseconds(375), playback.GetNextChange(TimeSpan.Zero));
        Assert.AreEqual(playback.GetPicture(TimeSpan.Zero), playback.GetPicture(TimeSpan.FromMilliseconds(374)));
        Assert.AreNotEqual(playback.GetPicture(TimeSpan.Zero), playback.GetPicture(TimeSpan.FromMilliseconds(375)));
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR4, AnimatedTextureAnimationType.Frames, 7.0f)]
    [DataRow(TRVersion.Game.TR4, AnimatedTextureAnimationType.UVRotate, 7.0f)]
    [DataRow(TRVersion.Game.TRNG, AnimatedTextureAnimationType.RiverRotate, 23.0f)]
    [DataRow(TRVersion.Game.TombEngine, AnimatedTextureAnimationType.UVRotate, 7.0f)]
    public void ThePictureChangesExactlyAtTheNextChange(TRVersion.Game version, AnimatedTextureAnimationType type, float fps)
    {
        Level level = AnimatedLevel.Create(version, type);
        AnimatedTextureSet set = level.Settings.AnimatedTextureSets[0];
        (set.Fps, set.UvRotate, set.TenUvRotateDirection, set.TenUvRotateSpeed) = (fps, 5, 30.0f, 0.4f);
        TexturePlayback playback = Create(level, 0);
        TimeSpan time = TimeSpan.FromHours(3);

        for (int i = 0; i < 500; i++)
        {
            TimeSpan next = playback.GetNextChange(time) ?? throw new AssertFailedException("The animation goes on.");

            Assert.IsTrue(next > time, $"{next} is not after {time}.");
            Assert.AreEqual(playback.GetPicture(time), playback.GetPicture(next - TimeSpan.FromMilliseconds(0.1)));
            Assert.AreNotEqual(playback.GetPicture(time), playback.GetPicture(next));
            time = next;
        }
    }

    [TestMethod]
    public void AScriptedTextureScrollsByPartsOfItsHeight()
    {
        Level level = AnimatedLevel.Create(TRVersion.Game.TRNG, AnimatedTextureAnimationType.UVRotate);
        AnimatedTextureSet set = level.Settings.AnimatedTextureSets[0];
        (set.Fps, set.UvRotate) = (16.0f, 16);

        // Down by a quarter of the texture in each step: the face shows what lies above.
        TexturePlayback playback = Create(level, 0);
        AssertClose(new Vector2(0.0f, 0.75f), playback.GetPicture(TimeSpan.FromSeconds(1.0 / 16.0)).Scroll);
        AssertClose(new Vector2(0.0f, 0.0f), playback.GetPicture(TimeSpan.FromSeconds(4.0 / 16.0)).Scroll);

        set.UvRotate = -16;
        AssertClose(new Vector2(0.0f, 0.25f), Create(level, 0).GetPicture(TimeSpan.FromSeconds(1.0 / 16.0)).Scroll);

        // Without a speed of the frames it is the highest one, 32 steps a second.
        (set.Fps, set.UvRotate) = (0.0f, 16);
        AssertClose(new Vector2(0.0f, 0.75f), Create(level, 0).GetPicture(TimeSpan.FromSeconds(1.0 / 32.0)).Scroll);
    }

    [TestMethod]
    [DataRow(0.0f, 0.0f, 0.75f)]
    [DataRow(90.0f, 0.25f, 0.0f)]
    [DataRow(180.0f, 0.0f, 0.25f)]
    [DataRow(270.0f, 0.75f, 0.0f)]
    public void ATextureScrollsInTheDirectionOfTheSet(float direction, float x, float y)
    {
        Level level = AnimatedLevel.Create(TRVersion.Game.TombEngine, AnimatedTextureAnimationType.UVRotate);
        AnimatedTextureSet set = level.Settings.AnimatedTextureSets[0];
        (set.TenUvRotateDirection, set.TenUvRotateSpeed) = (direction, 0.5f);

        AssertClose(new Vector2(x, y), Create(level, 0).GetPicture(TimeSpan.FromSeconds(0.5)).Scroll);
    }

    [TestMethod]
    public void AClassicTextureScrollsDownAtATypicalSpeed()
    {
        TexturePlayback playback = Create(AnimatedLevel.Create(TRVersion.Game.TR4, AnimatedTextureAnimationType.UVRotate), 0);

        AssertClose(new Vector2(0.0f, 0.5f), playback.GetPicture(TimeSpan.FromSeconds(0.5)).Scroll);
        Assert.IsTrue(playback.GetPicture(TimeSpan.FromSeconds(0.1)).Scroll.Y > 0.5f, "The face shows what lies above.");
    }

    [TestMethod]
    public void ASetWithoutSpeedStandsStill()
    {
        // The classic engines play a set of this kind as frames, and it stores no speed either.
        Level frames = AnimatedLevel.Create(TRVersion.Game.TR4, AnimatedTextureAnimationType.PFrames);
        frames.Settings.AnimatedTextureSets[0].Fps = 0.0f;
        Assert.IsNull(Create(frames, 0).GetNextChange(TimeSpan.Zero));

        Level scrolling = AnimatedLevel.Create(TRVersion.Game.TombEngine, AnimatedTextureAnimationType.UVRotate);
        scrolling.Settings.AnimatedTextureSets[0].TenUvRotateSpeed = 0.0f;
        Assert.IsNull(Create(scrolling, 0).GetNextChange(TimeSpan.Zero));
    }

    private static TexturePlayback Create(Level level, int paintedFrame)
    {
        AnimatedLevel.Paint(level.Rooms[0], AnimatedLevel.GetFrame(level, paintedFrame));
        AnimatedRoomFace face = new RoomTextureAnimations(level.Settings).Find(level.Rooms[0])[0];

        return new TexturePlayback(face.Animation, level.Settings.Engine.Textures);
    }

    private static void AssertClose(Vector2 expected, Vector2 actual)
    {
        // Almost a whole texture is as good as none.
        Vector2 difference = expected - actual;
        difference -= new Vector2(MathF.Round(difference.X), MathF.Round(difference.Y));

        Assert.IsTrue(difference.Length() < 0.001f, $"{expected} is expected, not {actual}.");
    }
}
