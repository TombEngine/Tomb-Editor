using TestSupport;
using TombLib.LevelData;
using TombLib.Wad;

namespace TombLib.Data.Tests.LevelData;

/// <summary>The sounds that a level is found to use: those that its engine always needs and those of its catalogs, wads, triggers and sound sources.</summary>
[TestClass]
public sealed class UsedSoundsTests
{
    [TestMethod]
    public void TheEngineNeedsItsFixedSoundsAndTheGlobalOnesOfTheCatalogs()
    {
        Level level = CreateLevel(TRVersion.Game.TR4);

        level.Settings.SoundCatalogs.Add(Catalog(new WadSoundInfo(900), new WadSoundInfo(901) { Global = true }));
        level.Settings.SoundCatalogs.Add(new ReferencedSoundCatalog());

        UsedSounds.AddNeededByEngine(level.Settings);

        int[] once = [.. level.Settings.SelectedSounds];

        UsedSounds.AddNeededByEngine(level.Settings);

        CollectionAssert.AreEqual(once, level.Settings.SelectedSounds, "A selected sound is not added again.");
        Assert.AreEqual(901, once[^1]);
        CollectionAssert.DoesNotContain(once, 900);
        CollectionAssert.AreEqual(TombLib.Wad.Catalog.TrCatalog.GetAllFixedByDefaultSounds(TRVersion.Game.TR4).Keys.Select(static id => (int)id).ToArray(), once[..^1]);
    }

    [TestMethod]
    public void ACatalogGivesAllItsSounds_AndNoneWhenItIsNotLoaded()
    {
        LevelSettings settings = CreateLevel(TRVersion.Game.TR4).Settings;

        settings.SelectedSounds.Add(901);
        UsedSounds.AddOfCatalog(settings, Catalog(new WadSoundInfo(900), new WadSoundInfo(901), new WadSoundInfo(902)));
        UsedSounds.AddOfCatalog(settings, new ReferencedSoundCatalog());

        CollectionAssert.AreEqual(new[] { 901, 900, 902 }, settings.SelectedSounds);
    }

    [TestMethod]
    public void TheWadsOfTheSettingsGiveWhatTheirAnimationsPlay()
    {
        LevelSettings settings = CreateLevel(TRVersion.Game.TR4).Settings;

        settings.Wads.Add(new ReferencedWad());
        settings.Wads.Add(WadWith(new WadAnimCommand { Type = WadAnimCommandType.PlaySound, Parameter2 = 200 }, new WadAnimCommand { Type = WadAnimCommandType.FlipEffect, Parameter2 = 201 },
            new WadAnimCommand { Type = WadAnimCommandType.PlaySound, Parameter2 = 200 }));

        UsedSounds.AddOfWads(settings);

        CollectionAssert.AreEqual(new[] { 200 }, settings.SelectedSounds);
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR4, 2, null, 238)]
    [DataRow(TRVersion.Game.TombEngine, 2, null, null)]
    [DataRow(TRVersion.Game.TR4, 3, null, 37)]
    [DataRow(TRVersion.Game.TR4, 11, null, 105)]
    [DataRow(TRVersion.Game.TR4, 10, 50, 50)]
    [DataRow(TRVersion.Game.TRNG, 70, 50, 50)]
    [DataRow(TRVersion.Game.TRNG, 168, 500, 500)]
    [DataRow(TRVersion.Game.TRNG, 71, 50, 306)]
    [DataRow(TRVersion.Game.TR4, 4, 50, null)]
    public void AFlipEffectOfATriggerNamesItsSound(TRVersion.Game game, int effect, int? timer, int? expected)
    {
        Level level = CreateLevel(game);

        // Twice, and once as another kind of trigger with the same number.
        AddTrigger(level, TriggerTargetType.FlipEffect, effect, timer);
        AddTrigger(level, TriggerTargetType.FlipEffect, effect, timer);
        AddTrigger(level, TriggerTargetType.PlayAudio, 3, null);

        UsedSounds.AddOfTriggers(level.Settings, level);

        CollectionAssert.AreEqual(expected is { } sound ? [sound] : Array.Empty<int>(), level.Settings.SelectedSounds);
    }

    [TestMethod]
    public void AFlipEffectThatPlaysASoundWithoutOneFails()
    {
        Level level = CreateLevel(TRVersion.Game.TRNG);

        AddTrigger(level, TriggerTargetType.FlipEffect, 168, null);

        Assert.ThrowsException<NullReferenceException>(() => UsedSounds.AddOfTriggers(level.Settings, level));
    }

    [TestMethod]
    public void TheSoundSourcesGiveTheirSounds()
    {
        Level level = CreateLevel(TRVersion.Game.TR4);

        foreach (int sound in new[] { 10, -1, 10, 11 })
            level.Rooms[0].AddObject(level, new SoundSourceInstance { SoundId = sound });

        UsedSounds.AddOfSoundSources(level.Settings, level);

        CollectionAssert.AreEqual(new[] { 10, 11 }, level.Settings.SelectedSounds);
    }

    [TestMethod]
    public void TheDetectionGoesToASettingsCopy_InTheOrderEngineWadsTriggersSources()
    {
        Level level = CreateLevel(TRVersion.Game.TR4);
        LevelSettings copy = level.Settings.Clone();

        level.Settings.Wads.Add(WadWith(new WadAnimCommand { Type = WadAnimCommandType.PlaySound, Parameter2 = 700 }));
        copy.Wads.Add(WadWith(new WadAnimCommand { Type = WadAnimCommandType.PlaySound, Parameter2 = 701 }));
        AddTrigger(level, TriggerTargetType.FlipEffect, 10, 702);
        level.Rooms[0].AddObject(level, new SoundSourceInstance { SoundId = 703 });

        UsedSounds.AddDetected(copy, level);

        CollectionAssert.AreEqual(new[] { 701, 702, 703 }, copy.SelectedSounds.ToArray()[^3..]);
        Assert.IsTrue(copy.SelectedSounds.Count > 3, "The sounds of the engine come first.");
        Assert.AreEqual(0, level.Settings.SelectedSounds.Count);
    }

    private static Level CreateLevel(TRVersion.Game game)
    {
        CatalogSetup.EnsureLoaded();

        Level level = Level.CreateSimpleLevel(game);

        level.Settings.SelectedSounds.Clear();
        level.Settings.SoundCatalogs.Clear();
        return level;
    }

    private static void AddTrigger(Level level, TriggerTargetType type, int target, int? timer)
        => level.Rooms[0].AddObject(level, new TriggerInstance(new RectangleInt2(2, 2, 2, 2))
        {
            TargetType = type,
            Target = new TriggerParameterUshort((ushort)target),
            Timer = timer is { } value ? new TriggerParameterUshort((ushort)value) : null
        });

    private static ReferencedSoundCatalog Catalog(params WadSoundInfo[] sounds)
    {
        var catalog = new ReferencedSoundCatalog();

        typeof(ReferencedSoundCatalog).GetProperty(nameof(ReferencedSoundCatalog.Sounds))?.SetValue(catalog, new WadSounds([.. sounds]));
        return catalog;
    }

    private static ReferencedWad WadWith(params WadAnimCommand[] commands)
    {
        var animation = new WadAnimation();
        var moveable = new WadMoveable(WadMoveableId.Lara);
        var wad = new Wad2();

        animation.AnimCommands.AddRange(commands);
        moveable.Animations.Add(animation);
        wad.Moveables.Add(moveable.Id, moveable);
        return InMemoryWad.Create(wad);
    }
}
