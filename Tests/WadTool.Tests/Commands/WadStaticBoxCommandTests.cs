using Nickelony.Toolkit.Commands;
using System.IO;
using System.Numerics;
using TombLib;
using TombLib.Graphics;
using TombLib.Wad;
using WadTool.Commands;

namespace WadTool.Tests.Commands;

/// <summary>
/// The visibility box and the collision box of a static through the commands: a caller gives and reads the smallest and the largest value of each side, and the wad holds the box as the static
/// editor and the wads of the games hold it, with the top in the minimum. With the two heights the other way round, nothing collides with the static in the game.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class WadStaticBoxCommandTests : WadCommandTestBase
{
    private static readonly WadObjectIdArgument s_static = new(WadObjectIdArgument.Static, 5);

    private WadStatic Static => Wad.Statics[new WadStaticId(5)];

    [TestMethod]
    public void AGivenBoxHasItsTopInTheMinimumOfTheWad_AndIsReadAsItWasGiven()
    {
        var box = new BoxValue(-128, 0, -64, 128, 768, 64);
        var details = SetProperties(new(s_static, VisibilityBox: box, CollisionBox: box));

        var expected = new BoundingBox(new Vector3(-128, 768, -64), new Vector3(128, 0, 64));

        Assert.AreEqual((expected, expected), (Static.VisibilityBox, Static.CollisionBox));
        Assert.AreEqual((box, box), (details.VisibilityBox, details.CollisionBox));
    }

    [TestMethod]
    public void ABoxFittedToTheMeshIsTheBoxOfTheStaticEditor()
    {
        _ = SetProperties(new(s_static, FitVisibilityBoxToMesh: true, FitCollisionBoxToMesh: true));

        AssertBoxesLieAroundTheMesh(Static);
    }

    [TestMethod]
    public void TheBoxesOfAStaticOfAGameGivenBackChangeNothing()
    {
        // The box of a static without collision is empty, and a flat one has one height.
        BoundingBox[] boxes =
        [
            new(new Vector3(-256, 768, -256), new Vector3(256, 0, 256)),
            new(new Vector3(-256, -128, -256), new Vector3(256, -512, 256)),
            new(new Vector3(-256, 0, -256), new Vector3(256, 0, 256)),
            new()
        ];

        foreach (var box in boxes)
        {
            Static.VisibilityBox = box;
            Static.CollisionBox = box;
            var read = Get<ObjectDetails>(WadToolCommandIds.ObjectGet, new ObjectArguments(s_static)).Static!;

            Assert.IsTrue(read.CollisionBox.MinY <= read.CollisionBox.MaxY, "The smallest height is read as the smallest.");

            _ = SetProperties(new(s_static, VisibilityBox: read.VisibilityBox, CollisionBox: read.CollisionBox));

            Assert.AreEqual((box, box), (Static.VisibilityBox, Static.CollisionBox));
            Assert.AreEqual(0, Steps);
        }
    }

    [TestMethod]
    public void ABoxWithItsHeightsSwappedIsRefused()
        => AssertFails(CommandRunOutcome.InvalidArguments, WadToolCommandIds.StaticSetProperties, new SetStaticPropertiesArguments(s_static, CollisionBox: new BoxValue(0, 10, 0, 1, 0, 1)));

    [TestMethod]
    public void ABoxFurtherAwayThanTheLevelFileHoldsIsSetWithAWarning()
    {
        var arguments = new SetStaticPropertiesArguments(s_static, VisibilityBox: new BoxValue(39936, 0, 0, 99328, 512, 1024));
        string? warning = Get<ObjectDetails>(WadToolCommandIds.StaticSetProperties, arguments).Warning;

        StringAssert.Contains(warning, "99328 units");
        Assert.AreEqual(warning, Get<ObjectDetails>(WadToolCommandIds.ObjectGet, new ObjectArguments(s_static)).Warning);
        Assert.IsNull(Get<ObjectDetails>(WadToolCommandIds.StaticSetProperties, new SetStaticPropertiesArguments(s_static, FitVisibilityBoxToMesh: true)).Warning);
    }

    [TestMethod]
    public void AnImportedStaticAndAnImportedMeshGetTheBoxOfTheStaticEditor()
    {
        string file = Path.Combine(Path.GetTempPath(), "WadStaticBoxCommandTests-" + System.Guid.NewGuid().ToString("N") + ".obj");

        try
        {
            File.WriteAllText(file, "o Step\nv 0 0 0\nv 256 0 0\nv 256 512 0\nv 0 512 0\nf 1 2 3 4\n");

            _ = Get<ObjectDetails>(WadToolCommandIds.StaticImport, new ImportStaticArguments(file, Slot: 50, Preset: "Metasequoia MQO unscaled"));
            AssertBoxesLieAroundTheMesh(Wad.Statics[new WadStaticId(50)]);

            _ = Get<ObjectDetails>(WadToolCommandIds.MeshImport, new ImportMeshArguments(s_static, file, Preset: "Metasequoia MQO unscaled"));
            AssertBoxesLieAroundTheMesh(Static);

            // The scale of the caller wins over the one of the preset, and the answer shows the size next to Lara.
            Assert.AreEqual(new MeasuredSize(128, 256, 0, 0.34f), Get<ObjectDetails>(WadToolCommandIds.StaticImport, new ImportStaticArguments(file, Slot: 51, Scale: 0.5f)).Size);
            Assert.AreEqual(256.0f, Get<ObjectDetails>(WadToolCommandIds.MeshImport, new ImportMeshArguments(s_static, file, Scale: 0.5f)).Size?.Y);
            _ = AssertFails(CommandRunOutcome.InvalidArguments, WadToolCommandIds.StaticImport, new ImportStaticArguments(file, Slot: 52, Scale: 0.0f));
        }
        finally
        {
            File.Delete(file);
        }
    }

    [TestMethod]
    [DataRow("Normal scale to TR scale")]
    [DataRow("Metasequoia MQO unscaled")]
    [DataRow("Blender PLY")]
    public void AnImportNamesTheAxesThatItsPresetMirrors(string preset)
    {
        string file = Path.Combine(Path.GetTempPath(), "WadStaticBoxCommandTests-" + System.Guid.NewGuid().ToString("N") + ".obj");

        try
        {
            File.WriteAllText(file, "o Step\nv 1 2 3\nv 4 2 3\nv 4 5 6\nv 1 5 6\nf 1 2 3 4\n");

            ObjectDetails imported = Get<ObjectDetails>(WadToolCommandIds.StaticImport, new ImportStaticArguments(file, Slot: 50, Preset: preset));
            Vector3 position = Wad.Statics[new WadStaticId(50)].Mesh.VertexPositions[0];
            string[] mirrored = [.. new[] { (position.X, "x"), (position.Y, "y"), (position.Z, "z") }.Where(static axis => axis.Item1 < 0.0f).Select(static axis => axis.Item2)];

            CollectionAssert.AreEqual(mirrored, imported.MirroredAxes?.ToArray(), "Every position of the file is above 0.");
            CollectionAssert.AreEqual(mirrored, Get<ObjectDetails>(WadToolCommandIds.MeshImport, new ImportMeshArguments(s_static, file, Preset: preset)).MirroredAxes?.ToArray());
            Assert.IsNull(Get<ObjectDetails>(WadToolCommandIds.ObjectGet, new ObjectArguments(s_static)).MirroredAxes);
        }
        finally
        {
            File.Delete(file);
        }
    }

    [TestMethod]
    public void AMeshThatTheBoxesOfTheAnimationsDoNotHoldIsImportedWithAWarning_UntilTheyAreCalculatedAgain()
    {
        string file = Path.Combine(Path.GetTempPath(), "WadStaticBoxCommandTests-" + System.Guid.NewGuid().ToString("N") + ".obj");
        var moveable = new WadObjectIdArgument(WadObjectIdArgument.Moveable, 37);
        var import = new ImportMeshArguments(moveable, file, Bone: 1, Scale: 1.0f);
        var calculate = new SetBoundingBoxesArguments(moveable, BoundingBoxAction.Calculate);

        try
        {
            File.WriteAllText(file, "o Tall\nv 0 0 0\nv 256 0 0\nv 256 2048 0\nv 0 2048 0\nf 1 2 3 4\n");

            _ = Get<SetBoundingBoxesResult>(WadToolCommandIds.AnimationSetBoundingBoxes, calculate);
            string? warning = Get<ObjectDetails>(WadToolCommandIds.MeshImport, import).Warning;

            StringAssert.Contains(warning, "in 3 of 3 key frames");
            StringAssert.Contains(warning, WadToolCommandIds.AnimationSetBoundingBoxes);

            _ = Get<SetBoundingBoxesResult>(WadToolCommandIds.AnimationSetBoundingBoxes, calculate);
            Assert.IsNull(Get<ObjectDetails>(WadToolCommandIds.MeshImport, import).Warning, "The boxes hold the mesh now.");
        }
        finally
        {
            File.Delete(file);
        }
    }

    private static void AssertBoxesLieAroundTheMesh(WadStatic wadStatic)
    {
        // What "Calculate collision box" and "Calculate visibility box" of the static editor set.
        var expected = wadStatic.Mesh.CalculateBoundingBox(Matrix4x4.Identity);

        Assert.IsTrue(expected.Minimum.Y > expected.Maximum.Y, "The minimum holds the top.");
        Assert.AreEqual((expected, expected), (wadStatic.VisibilityBox, wadStatic.CollisionBox));
    }

    private StaticDetails SetProperties(SetStaticPropertiesArguments arguments)
        => Get<ObjectDetails>(WadToolCommandIds.StaticSetProperties, arguments).Static!;
}
