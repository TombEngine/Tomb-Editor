using Nickelony.Toolkit.Commands;
using System.IO;
using TestSupport;
using TombLib.Wad.AnimationFiles;
using WadTool.Commands;
using WadTool.Operations;

namespace WadTool.Tests.Commands;

/// <summary>The commands on whole models: the export to a 3D file.</summary>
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
}
