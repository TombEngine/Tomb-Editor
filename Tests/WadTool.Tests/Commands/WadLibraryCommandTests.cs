using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.Commands;
using Nickelony.Toolkit.Undo;
using System.IO;
using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.IO;
using TombLib.Wad;
using WadTool.Commands;
using WadTool.Documents;
using WadTool.Services;

namespace WadTool.Tests.Commands;

/// <summary>
/// The commands for what belongs to a wad as a whole: the animated texture sets, whose edits are steps and survive a save, the conversion to the newer engine, and the reference level with
/// the warning about the sounds that it does not have.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class WadLibraryCommandTests : WadCommandTestBase
{
    private static readonly WadObjectIdArgument s_lara = new(WadObjectIdArgument.Moveable, WadFixture.RichMoveableId);
    private static readonly WadObjectIdArgument s_static = new(WadObjectIdArgument.Static, 5);

    [TestMethod]
    public void TheSetsAreReadWithTheObjectsThatUseTheirTextures_AndTheFramesGoBackAsTheyAre()
    {
        var page = List();
        var set = page.Sets[0];

        Assert.AreEqual((1, 0, 0), (page.Total, page.Offset, page.Remaining));
        Assert.AreEqual(("FixtureWater", AnimatedTextureAnimationType.Frames, 8.0f, 2), (set.Name, set.Type, set.Fps, set.UvRotate));
        Assert.AreEqual(new AnimatedFrameValue(new PixelRectangle(0, 0, 16, 16), s_lara, 1, 2), set.Frames[0]);
        Assert.IsTrue(set.Faces > 0, "The first quad of the meshes shows the first frame.");

        var edited = Edit(WadToolCommandIds.AnimatedSetsEdit, new EditAnimatedSetArguments(0, set.Frames, Fingerprint: page.Fingerprint)).Set!;

        CollectionAssert.AreEqual(set.Frames.ToArray(), edited.Frames.ToArray());
    }

    [TestMethod]
    public void AnAddedSetIsOneStep_AndSurvivesASave()
    {
        string dump = Dump();
        var frame = new AnimatedFrameValue(new PixelRectangle(8, 16, 24, 32), s_static, 0, 3);
        var result = Edit(WadToolCommandIds.AnimatedSetsAdd, new AddAnimatedSetArguments([frame, frame with { Repeat = 1 }], "Lava", Fps: 12, Fingerprint: List().Fingerprint));

        Assert.AreEqual((true, 2, 1, "Lava", 12.0f), (result.Changed, result.Total, result.Set!.Index, result.Set.Name, result.Set.Fps));
        CollectionAssert.AreEqual(new[] { new PixelRectangle(8, 16, 24, 32), new PixelRectangle(8, 16, 24, 32) }, result.Set.Frames.Select(static shown => shown.Rectangle).ToArray());
        AssertOneStep(dump);

        using var stream = new MemoryStream();

        Wad2Writer.SaveToStream(Wad, stream);
        stream.Position = 0;

        var saved = Wad2Loader.LoadFromStream(stream, string.Empty).AnimatedTextureSets[1];

        Assert.AreEqual(("Lava", 2, 3), (saved.Name, saved.Frames.Count, saved.Frames[0].Repeat));
    }

    [TestMethod]
    public void AnEditKeepsWhatIsLeftOut_AndAChangeOfTheWindowEndsItsUndo()
    {
        var edited = Edit(WadToolCommandIds.AnimatedSetsEdit, new EditAnimatedSetArguments(0, Name: string.Empty, Fps: 30)).Set!;

        Assert.AreEqual((null, 30.0f, 2, 2), (edited.Name, edited.Fps, edited.UvRotate, edited.Frames.Count));
        Assert.IsFalse(Edit(WadToolCommandIds.AnimatedSetsEdit, new EditAnimatedSetArguments(0, Fps: 30)).Changed);
        Assert.AreEqual(1, Steps);

        // What the window of the user does: it writes the sets in place and records nothing.
        Wad.AnimatedTextureSets[0].Fps = 31;

        Assert.AreNotEqual(UndoOutcome.Applied, Undo());
        Assert.AreEqual(31.0f, Wad.AnimatedTextureSets[0].Fps);
    }

    [TestMethod]
    public void RemovedSetsComeBackWithTheUndo()
    {
        string dump = Dump();

        Assert.AreEqual((0, null), (Edit(WadToolCommandIds.AnimatedSetsRemove, new RemoveAnimatedSetsArguments([0, 0])).Total, List().Sets.FirstOrDefault()));
        AssertOneStep(dump);
    }

    [TestMethod]
    public void BadEditsOfSetsAreRefused()
    {
        var frame = new AnimatedFrameValue(new PixelRectangle(0, 0, 8, 8), s_static, 0);

        AddAnimatedSetArguments[] refused =
        [
            new([]),
            new([.. Enumerable.Repeat(frame, 257)]),
            new([frame with { Repeat = 0 }]),
            new([frame with { Texture = 4 }]),
            new([frame with { Object = null }]),
            new([frame with { Rectangle = new PixelRectangle(60, 0, 8, 8) }]),
            new([frame], Fps: 0),
            new([frame], Type: AnimatedTextureAnimationType.Video)
        ];

        foreach (var arguments in refused)
            AssertFails(CommandRunOutcome.InvalidArguments, WadToolCommandIds.AnimatedSetsAdd, arguments);

        AssertFails(CommandRunOutcome.InvalidArguments, WadToolCommandIds.AnimatedSetsEdit, new EditAnimatedSetArguments(1, Fps: 5));
        AssertFails(CommandRunOutcome.InvalidArguments, WadToolCommandIds.AnimatedSetsRemove, new RemoveAnimatedSetsArguments([]));
        AssertFails(CommandRunOutcome.InvalidArguments, WadToolCommandIds.AnimatedSetsRemove, new RemoveAnimatedSetsArguments([0, 1]));
        AssertFails(CommandRunOutcome.Failed, WadToolCommandIds.AnimatedSetsRemove, new RemoveAnimatedSetsArguments([0], "old"));
        AssertFails(CommandRunOutcome.InvalidArguments, WadToolCommandIds.AnimatedSetsList, new ListAnimatedSetsArguments(Limit: 21));
    }

    [TestMethod]
    public void TheConversionReplacesTheDestination_AndTellsWhatWasLost()
    {
        var older = Wad;
        const uint unknown = 60000;

        older.Moveables.Add(new WadMoveableId(unknown), WadFixture.BareMoveable(unknown, WadFixture.GradientTexture(8, 8)));
        WadDocumentState.Of(Scope.Workspace.Destination!).MarkUnsaved();

        StringAssert.Contains(AssertFails(CommandRunOutcome.Failed, WadToolCommandIds.WadConvertToTombEngine, new ConvertWadArguments()), "unsaved");

        string dump = WadTextDump.Dump(older);
        var result = Get<ConvertWadResult>(WadToolCommandIds.WadConvertToTombEngine, new ConvertWadArguments(true));

        Assert.AreNotSame(older, Wad);
        Assert.AreEqual(dump, WadTextDump.Dump(older), "The older wad stays as it was.");
        Assert.AreEqual((TRVersion.Game.TombEngine, 3, 2, 1), (Wad.GameVersion, Wad.Moveables.Count, Wad.Statics.Count, Wad.SpriteSequences.Count));
        Assert.AreEqual((nameof(TRVersion.Game.TombEngine), null, true), (result.Wad.GameVersion, result.Wad.File, result.Wad.HasUnsavedChanges));
        CollectionAssert.AreEqual(new[] { new WadObjectIdArgument(WadObjectIdArgument.Moveable, unknown) }, result.LeftOut.Select(static item => item.Id).ToArray());
        Assert.AreEqual((0, 2), (result.Overwritten.Count, result.Warnings.Count), "The animated textures and the notes are not taken over.");
        Assert.AreEqual(0, Steps);

        AssertFails(CommandRunOutcome.Failed, WadToolCommandIds.WadConvertToTombEngine, new ConvertWadArguments(true));
    }

    [TestMethod]
    public void TheSoundsOfTheReferenceLevelAreListed_AndAnUnknownOneIsAWarning()
    {
        var play = new SetAnimCommandsArguments(s_lara, 0, [new AnimCommandArgument("playSound", Frame: 1, SoundId: 5), new AnimCommandArgument("playSound", Frame: 2, SoundId: 6)]);

        var none = Sounds();

        Assert.AreEqual((false, 0), (none.Level.Loaded, none.Total));
        Assert.AreEqual(0, Get<AnimationDetails>(WadToolCommandIds.AnimationSetCommands, play).Warnings.Count, "Without a reference level nothing is known about the sounds.");

        LoadReference();

        var sounds = Sounds();

        Assert.AreEqual((true, 2, 1), (sounds.Level.Loaded, sounds.Total, Sounds("fixture").Total));
        Assert.AreEqual(new ReferenceSound(5, "FIXTURE_SOUND", true, false), sounds.Sounds[0]);

        var warnings = Get<AnimationDetails>(WadToolCommandIds.AnimationSetCommands, play).Warnings;

        Assert.AreEqual(1, warnings.Count);
        StringAssert.Contains(warnings[0], "sound 6");
        CollectionAssert.AreEqual(warnings.ToArray(), Get<AnimationDetails>(WadToolCommandIds.AnimationGet, new AnimationSourceArgument(s_lara, 0)).Warnings.ToArray());
    }

    [TestMethod]
    public void TheReferenceLevelIsOpenedFromItsFile_AndAWrongFileChangesNothing()
    {
        string file = Path.Combine(Path.GetTempPath(), "WadLibraryCommandTests-" + System.Guid.NewGuid().ToString("N") + ".prj2");

        try
        {
            AssertFails(CommandRunOutcome.InvalidArguments, WadToolCommandIds.ReferenceOpen, new OpenReferenceArguments(file));

            File.WriteAllText(file, "no project");
            AssertFails(CommandRunOutcome.Failed, WadToolCommandIds.ReferenceOpen, new OpenReferenceArguments(file));
            Assert.IsFalse(Sounds().Level.Loaded);

            Prj2Writer.SaveToPrj2(file, Level.CreateSimpleLevel());

            var opened = Get<ReferenceLevelSummary>(WadToolCommandIds.ReferenceOpen, new OpenReferenceArguments(file));

            Assert.AreEqual((true, file), (opened.Loaded, opened.Path));
            Assert.AreEqual(file, Scope.Configuration.Tool_ReferenceProject);
        }
        finally
        {
            File.Delete(file);
        }
    }

    private void LoadReference()
    {
        string file = Path.Combine(Path.GetTempPath(), "WadLibraryCommandTests-" + System.Guid.NewGuid().ToString("N") + ".xml");
        var level = Level.CreateSimpleLevel();

        try
        {
            WadSounds.SaveToXml(file, new WadSounds([.. Wad.Sounds.SoundInfos, new WadSoundInfo(9) { Name = "OTHER" }]));

            level.Settings.SoundCatalogs.Clear();
            level.Settings.SoundCatalogs.Add(new ReferencedSoundCatalog(level.Settings, file));
        }
        finally
        {
            File.Delete(file);
        }

        level.Settings.SelectedSounds.Clear();
        Scope.Services.GetRequiredService<ReferenceLevelService>().Replace(level);
    }

    private AnimatedSetPage List()
        => Get<AnimatedSetPage>(WadToolCommandIds.AnimatedSetsList, new ListAnimatedSetsArguments());

    private ReferenceSoundList Sounds(string? name = null)
        => Get<ReferenceSoundList>(WadToolCommandIds.ReferenceSounds, new ReferenceSoundsArguments(name));

    private AnimatedSetEditResult Edit(string id, object arguments)
        => Get<AnimatedSetEditResult>(id, arguments);
}
