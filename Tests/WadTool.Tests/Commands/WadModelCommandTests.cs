using Nickelony.Toolkit.Commands;
using System.IO;
using TestSupport;
using TombLib.Wad.AnimationFiles;
using WadTool.Commands;
using WadTool.Operations;

namespace WadTool.Tests.Commands;

/// <summary>The commands on whole models: the export to a 3D file, and the way back of its animations.</summary>
/// <remarks>The moveable of the fixture has four bones, a skin and the animations Stand (rate 2, four key frames), Walk (rate 1, six) and Jump (rate 3, three).</remarks>
[TestClass]
[DoNotParallelize]
public sealed class WadModelCommandTests : WadCommandTestBase
{
    private static readonly WadObjectIdArgument s_lara = new(WadObjectIdArgument.Moveable, WadFixture.RichMoveableId);

    private string _folder = string.Empty;

    [TestInitialize]
    public void CreateFolder()
        => _folder = Directory.CreateTempSubdirectory("wad-model-tests").FullName;

    [TestCleanup]
    public void DeleteFolder()
        => Directory.Delete(_folder, true);

    [TestMethod]
    public void AnExportWritesTheAnimationsThatAreNamed_AndTellsWhatIsMissing()
    {
        string before = Dump();
        string path = Path.Combine(_folder, "lara.gltf");

        var all = Get<ExportModelResult>(WadToolCommandIds.ModelExport, new ExportModelArguments(s_lara, path));

        Assert.AreEqual(3, all.Animations);
        Assert.AreEqual(path, all.Path);
        Assert.IsTrue(all.Textures.Count > 0 && all.Textures.All(File.Exists));
        Assert.IsTrue(all.Notes.Any(static note => note.Contains("state changes", StringComparison.Ordinal)), "What a 3D file has no place for is told.");
        Assert.IsTrue(all.Notes.Any(static note => note.Contains("skin", StringComparison.Ordinal)), "The skin that is left out is told.");

        // The file comes back through the import without naming a preset.
        var read = Get<AnimationFileList>(WadToolCommandIds.AnimationFileList, new ListAnimationFileArguments(path));
        CollectionAssert.AreEquivalent(new[] { ("Stand", 4, 4), ("Walk", 6, 4), ("Jump", 3, 4) }, read.Animations.Select(static animation => (animation.Name, animation.KeyFrames, animation.Bones)).ToArray());

        AssertFails(CommandRunOutcome.InvalidArguments, WadToolCommandIds.ModelExport, new ExportModelArguments(s_lara, path));

        var one = Get<ExportModelResult>(WadToolCommandIds.ModelExport, new ExportModelArguments(s_lara, path, [2], Overwrite: true));
        Assert.AreEqual(1, one.Animations);
        Assert.AreEqual("Jump", Get<AnimationFileList>(WadToolCommandIds.AnimationFileList, new ListAnimationFileArguments(path)).Animations.Single().Name);

        Assert.AreEqual(before, Dump(), "An export leaves the wad as it is.");
        Assert.AreEqual(0, Steps);
    }

    [TestMethod]
    public void AFormatOfPlainMeshesTellsThatItHasNoAnimations()
    {
        var written = Get<ExportModelResult>(WadToolCommandIds.ModelExport, new ExportModelArguments(s_lara, Path.Combine(_folder, "lara.obj")));

        Assert.AreEqual(0, written.Animations);
        StringAssert.Contains(written.Notes[0], "no animations");
    }

    [TestMethod]
    public void WhatCannotBeExportedIsRefused()
    {
        string path = Path.Combine(_folder, "lara.gltf");

        AssertFails(CommandRunOutcome.InvalidArguments, WadToolCommandIds.ModelExport, new ExportModelArguments(s_lara, Path.Combine(_folder, "lara.3ds")));
        AssertFails(CommandRunOutcome.InvalidArguments, WadToolCommandIds.ModelExport, new ExportModelArguments(s_lara, path, [3]));
        AssertFails(CommandRunOutcome.InvalidArguments, WadToolCommandIds.ModelExport, new ExportModelArguments(new(WadObjectIdArgument.Static, 5), path));
        AssertFails(CommandRunOutcome.Failed, WadToolCommandIds.ModelExport, new ExportModelArguments(s_lara, path, Fingerprint: "old"));
        Assert.IsFalse(File.Exists(path));
    }

    [TestMethod]
    public void AGltfFileIsReadWithAPresetThatFollowsItsAxes_WhateverWasUsedLast()
    {
        Assert.AreEqual("Model of WadTool, normal scale", WadMeshFiles.GetDefaultAnimationPreset("a.gltf", "3dsmax COLLADA"));
        Assert.AreEqual("Model of WadTool, original TR scale", WadMeshFiles.GetDefaultAnimationPreset("a.glb", "Model of WadTool, original TR scale"));
        Assert.AreEqual("3dsmax COLLADA", WadMeshFiles.GetDefaultAnimationPreset("a.dae", "3dsmax COLLADA"));
        Assert.AreEqual(AnimationFileFormat.Model, AnimationFile.GetFormat("a.gltf"));
    }

    [TestMethod]
    public void AnImportOfFramesOnlyKeepsEverythingElse()
    {
        var stand = Wad.Moveables[new(WadFixture.RichMoveableId)].Animations[0];
        string before = Dump();
        string path = Path.Combine(_folder, "walk.anim");

        Assert.IsTrue(WadAnimationFiles.WriteXml(Wad.Moveables[new(WadFixture.RichMoveableId)].Animations[1], path));

        var result = Get<ImportAnimationResult>(WadToolCommandIds.AnimationImport, new ImportAnimationArguments(s_lara, path, Replace: 0, FramesOnly: true));
        var after = Wad.Moveables[new(WadFixture.RichMoveableId)].Animations[0];

        Assert.IsFalse(result.PropertiesFromFile);
        Assert.AreEqual((6, 1), (after.KeyFrames.Count, after.FrameRate));
        Assert.AreEqual((stand.Name, stand.StateId, stand.NextAnimation, stand.NextFrame), (after.Name, after.StateId, after.NextAnimation, after.NextFrame));
        Assert.AreEqual((stand.AnimCommands.Count, stand.StateChanges.Count), (after.AnimCommands.Count, after.StateChanges.Count));
        Assert.IsTrue(result.Warnings.Any(static warning => warning.Contains("frame rate is 1", StringComparison.Ordinal)), string.Join(" ", result.Warnings));
        AssertOneStep(before);

        AssertFails(CommandRunOutcome.InvalidArguments, WadToolCommandIds.AnimationImport, new ImportAnimationArguments(s_lara, path, FramesOnly: true));
    }

    [TestMethod]
    public void AModelThatIsExportedAndImportedAgainChangesNoNumberOfItsAnimations()
    {
        string path = Path.Combine(_folder, "lara.gltf");
        var before = Wad.Moveables[new(WadFixture.RichMoveableId)].Animations.ToList();

        Get<ExportModelResult>(WadToolCommandIds.ModelExport, new ExportModelArguments(s_lara, path));

        for (int i = 0; i < before.Count; i++)
        {
            var result = Get<ImportAnimationResult>(WadToolCommandIds.AnimationImport, new ImportAnimationArguments(s_lara, path, FileAnimationName: before[i].Name, Replace: i));
            var after = Wad.Moveables[new(WadFixture.RichMoveableId)].Animations[i];

            Assert.AreEqual(1, result.Warnings.Count, "Only the collision boxes are told: " + string.Join(" ", result.Warnings));
            Assert.AreEqual((before[i].FrameRate, before[i].EndFrame, before[i].KeyFrames.Count), (after.FrameRate, after.EndFrame, after.KeyFrames.Count));
            CollectionAssert.AreEqual(before[i].AnimCommands.Select(static command => command.Parameter1).ToArray(), after.AnimCommands.Select(static command => command.Parameter1).ToArray());
            CollectionAssert.AreEqual(before[i].KeyFrames.Select(static frame => frame.BoundingBox).ToArray(), after.KeyFrames.Select(static frame => frame.BoundingBox).ToArray());
        }
    }

    [TestMethod]
    public void OneFactorAndThreeEqualOnesGiveTheSameModelInOneStep()
    {
        string before = Dump();

        var one = Get<ResizeModelResult>(WadToolCommandIds.ModelResize, new ResizeModelArguments(s_lara, 1.5f));
        string withOne = Dump();
        Assert.IsTrue(one.Changed && one.Height > 0.0f);
        Assert.AreNotEqual(before, withOne);
        AssertOneStep(before);

        _ = Undo();
        _ = Get<ResizeModelResult>(WadToolCommandIds.ModelResize, new ResizeModelArguments(s_lara, X: 1.5f, Y: 1.5f, Z: 1.5f));
        Assert.AreEqual(withOne, Dump());
        AssertOneStep(before);
    }

    [TestMethod]
    public void AnAxisThatIsLeftOutKeepsItsSize_AndFactorOneIsNoStep()
    {
        string before = Dump();
        var box = new WadObjectIdArgument(WadObjectIdArgument.Static, 5);

        var same = Get<ResizeModelResult>(WadToolCommandIds.ModelResize, new ResizeModelArguments(box, 1.0f));
        Assert.IsFalse(same.Changed);
        Assert.AreEqual(before, Dump());
        Assert.AreEqual(0, Steps);

        var taller = Get<ResizeModelResult>(WadToolCommandIds.ModelResize, new ResizeModelArguments(box, Y: 2.0f));
        Assert.AreEqual((same.Width, same.Height * 2.0f, same.Depth), (taller.Width, taller.Height, taller.Depth));
        AssertOneStep(before);

        AssertFails(CommandRunOutcome.InvalidArguments, WadToolCommandIds.ModelResize, new ResizeModelArguments(box));
        AssertFails(CommandRunOutcome.InvalidArguments, WadToolCommandIds.ModelResize, new ResizeModelArguments(box, 2.0f, X: 2.0f));
        AssertFails(CommandRunOutcome.InvalidArguments, WadToolCommandIds.ModelResize, new ResizeModelArguments(box, 0.0f));
        AssertFails(CommandRunOutcome.InvalidArguments, WadToolCommandIds.ModelResize, new ResizeModelArguments(s_lara, 100000.0f));
        AssertFails(CommandRunOutcome.InvalidArguments, WadToolCommandIds.ModelResize, new ResizeModelArguments(new(WadObjectIdArgument.SpriteSequence, WadFixture.SpriteSequenceId), 2.0f));
    }

    [TestMethod]
    public void TheScaleIsRemembered_AndTheOriginalComesBack()
    {
        string before = Dump();
        var get = new ObjectArguments(s_lara);
        var original = Get<ObjectDetails>(WadToolCommandIds.ObjectGet, get);
        Assert.IsNull(original.Scale);

        _ = Get<ResizeModelResult>(WadToolCommandIds.ModelResize, new ResizeModelArguments(s_lara, 3.0f, Movement: false));
        var twice = Get<ResizeModelResult>(WadToolCommandIds.ModelResize, new ResizeModelArguments(s_lara, 0.5f));
        Assert.AreEqual(new ScaleValue(1.5f, 1.5f, 1.5f, 0.5f, 0.5f, 0.5f), twice.Scale, "Without the new argument the factors count from the present size.");
        Assert.AreEqual(twice.Scale, Get<ObjectDetails>(WadToolCommandIds.ObjectGet, get).Scale);

        var absolute = Get<ResizeModelResult>(WadToolCommandIds.ModelResize, new ResizeModelArguments(s_lara, 2.0f, OfOriginal: true));
        Assert.AreEqual(new ScaleValue(2.0f, 2.0f, 2.0f, 2.0f, 2.0f, 2.0f), absolute.Scale);
        string resized = Dump();

        var back = Get<ResizeModelResult>(WadToolCommandIds.ModelResize, new ResizeModelArguments(s_lara, 1.0f, OfOriginal: true));
        Assert.IsTrue(back.Changed);
        Assert.IsNull(back.Scale);
        Assert.AreEqual(original.Size, Get<ObjectDetails>(WadToolCommandIds.ObjectGet, get).Size);
        Assert.AreEqual(before, Dump());

        _ = Undo();
        Assert.AreEqual(resized, Dump(), "The undo brings the scale back too.");
        Assert.AreEqual(absolute.Scale, Get<ObjectDetails>(WadToolCommandIds.ObjectGet, get).Scale);
    }
}
