using System.IO;
using TestSupport;
using TombLib.GeometryIO;
using TombLib.Wad;
using WadTool.Operations;

namespace WadTool.Tests.Operations;

/// <summary>The export of a whole model to a 3D file: what it writes, what it tells before, and that the animations come back through the import.</summary>
/// <remarks>The moveable of the fixture has four bones, a skin and the animations Stand (rate 2, four key frames), Walk (rate 1, six) and Jump (rate 3, three).</remarks>
[TestClass]
public sealed class WadModelFilesTests
{
    private static readonly Wad2 s_wad = WadFixture.Create();
    private static readonly WadMoveable s_lara = s_wad.Moveables[new WadMoveableId(WadFixture.RichMoveableId)];

    private string _folder = string.Empty;

    [TestInitialize]
    public void CreateFolder()
        => _folder = Directory.CreateTempSubdirectory("wad-model-tests").FullName;

    [TestCleanup]
    public void DeleteFolder()
        => Directory.Delete(_folder, true);

    [TestMethod]
    public void AnExportWritesTheAnimationsThatAreChosen()
    {
        string before = WadTextDump.Dump(s_wad);
        string path = Path.Combine(_folder, "lara.gltf");

        ModelExportOutcome outcome = Export(path, s_lara.Animations);

        Assert.AreEqual((path, 3, null), (outcome.Path, outcome.AnimationCount, outcome.SkippedNote));

        // The file comes back through the preset that the import offers for its format.
        string? preset = WadMeshFiles.GetDefaultAnimationPreset(path, null);
        var settings = IOSettingsPresets.AnimationSettingsPresets.Single(candidate => candidate.Name == preset).Settings;
        var read = WadAnimationFiles.ReadModelAnimations(path, settings)!;

        CollectionAssert.AreEquivalent(new[] { ("Stand", 4), ("Walk", 6), ("Jump", 3) }, read.Select(static animation => (animation.Name, animation.Frames.Count)).ToArray());

        Assert.AreEqual(1, Export(path, [s_lara.Animations[2]]).AnimationCount);
        Assert.AreEqual("Jump", WadAnimationFiles.ReadModelAnimations(path, settings)!.Single().Name);
        Assert.AreEqual(before, WadTextDump.Dump(s_wad), "An export leaves the wad as it is.");
    }

    [TestMethod]
    public void WhatAFileCannotHoldIsTold()
    {
        var animated = WadModelFiles.Describe(s_wad, s_lara, ".gltf", hasAnimations: true);

        Assert.IsTrue(animated.Any(static note => note.Contains("state changes", StringComparison.Ordinal)));
        Assert.IsTrue(animated.Any(static note => note.Contains("skin", StringComparison.Ordinal)));
        StringAssert.Contains(WadModelFiles.Describe(s_wad, s_lara, ".obj", hasAnimations: true)[0], "no animations");
        Assert.AreEqual(0, Export(Path.Combine(_folder, "lara.obj"), s_lara.Animations).AnimationCount);
    }

    [TestMethod]
    public void AGltfFileIsReadWithAPresetThatFollowsItsAxes_WhateverWasUsedLast()
    {
        Assert.AreEqual("Model of WadTool, normal scale", WadMeshFiles.GetDefaultAnimationPreset("a.gltf", "3dsmax COLLADA"));
        Assert.AreEqual("Model of WadTool, original TR scale", WadMeshFiles.GetDefaultAnimationPreset("a.glb", "Model of WadTool, original TR scale"));
        Assert.AreEqual("3dsmax COLLADA", WadMeshFiles.GetDefaultAnimationPreset("a.dae", "3dsmax COLLADA"));
    }

    private static ModelExportOutcome Export(string path, IReadOnlyList<WadAnimation> animations)
        => WadModelFiles.Prepare(s_wad, s_lara, animations, path, IOSettingsPresets.GeometryExportSettingsPresets[0].Settings with { Export = true })();
}
