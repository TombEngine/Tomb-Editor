using System.IO;
using System.Threading;
using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.IO;

namespace TombLib.Tests.LevelData.IO;

/// <summary>
/// The movement profile of the level settings in a PRJ2 file: a changed profile comes back value for value, and a level that keeps the defaults is saved
/// without the chunk, so its file is the one it was before the setting existed and loads the defaults. The same holds for the choice whether Lara crawls and for
/// the box that keeps agents from making triangles.
/// </summary>
[TestClass]
public class Prj2MovementProfileTests
{
    private static readonly MovementProfile s_measured = new(
        StepHeight: 320,
        ClimbHeight: 1536,
        CrawlHeight: 384,
        Headroom: 768,
        SwimHeight: 420,
        SafeDropHeight: 2048,
        WaterExitHeight: 400,
        LandingGap: 1.75f,
        GrabGap: 3.15f,
        JumpLandingRise: 128,
        JumpGrabRise: 640,
        RopeGap: 3.5f,
        PoleGap: 1.25f);

    [TestMethod]
    public void AChangedProfileIsSavedAndLoadedValueForValue()
    {
        Level level = Level.CreateSimpleLevel(TRVersion.Game.TombEngine);

        level.Settings.MovementProfile = s_measured;

        Level loaded = Load(Save(level));

        Assert.AreEqual(s_measured, loaded.Settings.MovementProfile);
        Assert.IsFalse(loaded.Settings.HasUnknownData, "Every chunk of the profile is one the format declares.");
    }

    [TestMethod]
    public void ALevelWithTheDefaultProfileHasNoProfileChunk_AndLoadsTheDefaults()
    {
        Level level = Level.CreateSimpleLevel(TRVersion.Game.TR4);
        byte[] file = Save(level);
        string dump = ChunkTreeDump.Create(file, Prj2Chunks.MagicNumber, Prj2Chunks.ChunkList);

        Assert.IsFalse(dump.Contains("TeMovementProfile", StringComparison.Ordinal), "The default profile writes nothing:" + Environment.NewLine + dump);
        Assert.AreEqual(MovementProfile.Default, Load(file).Settings.MovementProfile);

        level.Settings.MovementProfile = MovementProfile.Default with { };

        CollectionAssert.AreEqual(file, Save(level), "A profile equal to the defaults is not written either.");
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void WhatTheBuilderChoseForCrawlingAndTriangles_IsSavedAndLoaded(bool crawls)
    {
        Level level = Level.CreateSimpleLevel(TRVersion.Game.TR1X);

        level.Settings.LaraCanCrawl = crawls;
        level.Settings.OnlySquareSurfaces = true;

        Level loaded = Load(Save(level));

        Assert.AreEqual(crawls, loaded.Settings.LaraCanCrawl);
        Assert.IsTrue(loaded.Settings.OnlySquareSurfaces);
        Assert.IsFalse(loaded.Settings.HasUnknownData);
    }

    [TestMethod]
    public void ALevelWithoutAChoiceHasNoChunkForIt_AlsoAfterAChoiceWasTakenBack()
    {
        Level level = Level.CreateSimpleLevel(TRVersion.Game.TR1X);
        byte[] file = Save(level);
        string dump = ChunkTreeDump.Create(file, Prj2Chunks.MagicNumber, Prj2Chunks.ChunkList);
        LevelSettings loaded = Load(file).Settings;

        Assert.IsFalse(dump.Contains("TeLaraCanCrawl", StringComparison.Ordinal), dump);
        Assert.IsFalse(dump.Contains("TeOnlySquareSurfaces", StringComparison.Ordinal), dump);
        Assert.IsNull(loaded.LaraCanCrawl);
        Assert.IsFalse(loaded.OnlySquareSurfaces);

        level.Settings.LaraCanCrawl = true;
        level.Settings.OnlySquareSurfaces = true;
        CollectionAssert.AreNotEqual(file, Save(level));

        level.Settings.LaraCanCrawl = level.Settings.Engine.Lara.ChoiceOf(false);
        level.Settings.OnlySquareSurfaces = false;
        CollectionAssert.AreEqual(file, Save(level));
    }

    [TestMethod]
    public void ReadingOnlyTheSettingsGivesTheProfile()
    {
        Level level = Level.CreateSimpleLevel(TRVersion.Game.TR3);

        level.Settings.MovementProfile = s_measured;

        using var stream = new MemoryStream(Save(level));

        Assert.AreEqual(s_measured, Prj2Loader.LoadFromPrj2OnlySettings("level.prj2", stream).MovementProfile);
    }

    private static byte[] Save(Level level)
    {
        using var stream = new MemoryStream();

        Prj2Writer.SaveToPrj2(stream, level);

        return stream.ToArray();
    }

    private static Level Load(byte[] file)
    {
        using var stream = new MemoryStream(file);

        return Prj2Loader.LoadFromPrj2("level.prj2", stream, null, CancellationToken.None,
            new Prj2Loader.Settings { IgnoreWads = true, IgnoreTextures = true, IgnoreSoundsCatalogs = true });
    }
}
