using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.Analysis.Checks;
using TombLib.Wad;

namespace TombLib.Tests.LevelData.Analysis.Checks;

/// <summary>The check of the sounds: what the animations of placed objects play has to be selected when a catalog has it, and a selected sound without a sample is information.</summary>
[TestClass]
public class SoundCheckTests
{
    private const uint Block = 401;
    private const uint Lion = 135;

    [TestMethod]
    public void ASoundOfAPlacedObjectThatIsNotSelectedIsAWarning_AndThoseOfOtherObjectsAndOfNoCatalogPass()
    {
        Level level = Build((11, 1), (12, 1), (13, 0));
        level.Settings.SelectedSounds.Add(12);

        LevelFinding finding = Findings(level).Single();

        Assert.AreEqual(LevelFindingSeverity.Warning, finding.Severity);
        StringAssert.Contains(finding.Message.ToString(), "play a sound that the level does not select");
        StringAssert.Contains(finding.Message.ToString(), "#11 SOUND_11 (" + TombLib.Wad.Catalog.TrCatalog.GetMoveableName(TRVersion.Game.TombEngine, Block) + ")");

        level.Settings.SelectedSounds.Add(11);
        Assert.AreEqual(0, Findings(level).Length);
    }

    [TestMethod]
    public void ALevelWithoutASelectionPassesWhenTheCompilerPicksTheSounds()
    {
        Level level = Build((11, 1));
        Assert.AreEqual(0, Findings(level).Length);

        level.Settings.AutoAssignSoundsIfNoSelection = false;
        Assert.AreEqual(1, Findings(level).Length);
    }

    [TestMethod]
    public void ASelectedSoundWithoutASampleInItsCatalogIsInformation()
    {
        Level level = Build((11, 1), (13, 0));
        level.Settings.SelectedSounds.AddRange([11, 13]);

        LevelFinding finding = Findings(level).Single();

        Assert.AreEqual(LevelFindingSeverity.Information, finding.Severity);
        StringAssert.Contains(finding.Message.ToString(), "#13 SOUND_13");
    }

    // The sample files are not on the disk, which is another finding of the check.
    private static LevelFinding[] Findings(Level level)
        => [.. new SoundCheck().Run(level).Where(static finding => !finding.Message.ToString().Contains("samples were found", StringComparison.Ordinal))];

    // A level with a block that plays the sounds 11, 13 and 99, a lion in the wad alone that plays 12, and a catalog with the given sounds and their numbers of samples.
    private static Level Build(params (int Id, int Samples)[] sounds)
    {
        var builder = new LevelBuilder(TRVersion.Game.TombEngine);
        var wad = new Wad2 { GameVersion = TRVersion.Game.TombEngine };
        wad.Moveables.Add(new WadMoveableId(Block), Playing(Block, 11, 13, 99));
        wad.Moveables.Add(new WadMoveableId(Lion), Playing(Lion, 12));

        LevelSettings settings = builder.Level.Settings;
        settings.Wads.Add(InMemoryWad.Create(wad));
        settings.SelectedSounds.Clear();
        settings.SoundCatalogs.Clear();
        settings.SoundCatalogs.Add(Catalog(settings, sounds));

        builder.AddRoom("Hall", 5, 5).Add(new MoveableInstance { WadObjectId = new WadMoveableId(Block) });
        return builder.Build();
    }

    private static WadMoveable Playing(uint slot, params short[] sounds)
    {
        var animation = new WadAnimation();
        animation.AnimCommands.AddRange(sounds.Select(static sound => new WadAnimCommand { Type = WadAnimCommandType.PlaySound, Parameter2 = sound }));

        var moveable = new WadMoveable(new WadMoveableId(slot));
        moveable.Animations.Add(animation);
        return moveable;
    }

    private static ReferencedSoundCatalog Catalog(LevelSettings settings, IEnumerable<(int Id, int Samples)> sounds)
    {
        string path = Path.GetTempFileName();

        try
        {
            WadSounds.SaveToXml(path, new WadSounds(sounds.Select(static sound => new WadSoundInfo(sound.Id)
            {
                Name = "SOUND_" + sound.Id,
                Samples = [.. Enumerable.Range(0, sound.Samples).Select(static index => new WadSample("sample" + index + ".wav"))]
            })));

            File.Move(path, path + ".xml");
            return new ReferencedSoundCatalog(settings, path + ".xml");
        }
        finally
        {
            File.Delete(path);
            File.Delete(path + ".xml");
        }
    }
}
