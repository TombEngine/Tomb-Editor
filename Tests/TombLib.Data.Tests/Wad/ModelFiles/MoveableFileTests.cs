using System.Numerics;
using TestSupport;
using TombLib.GeometryIO;
using TombLib.Utils;
using TombLib.Wad;
using TombLib.Wad.AnimationFiles;
using TombLib.Wad.ModelFiles;

namespace TombLib.Data.Tests.Wad.ModelFiles;

/// <summary>A whole moveable written to a 3D file and read again with the importer of the wads.</summary>
[TestClass]
public sealed class MoveableFileTests
{
    private static readonly IOGeometrySettings s_normalScale = IOSettingsPresets.GeometryExportSettingsPresets[0].Settings;
    private static readonly IOGeometrySettings s_originalScale = IOSettingsPresets.GeometryExportSettingsPresets[1].Settings;

    private string _folder = string.Empty;

    [TestInitialize]
    public void CreateFolder()
        => _folder = Directory.CreateTempSubdirectory("moveable-file-tests").FullName;

    [TestCleanup]
    public void DeleteFolder()
        => Directory.Delete(_folder, true);

    [TestMethod]
    [DataRow("gltf", 0)]
    [DataRow("fbx", 0)]
    [DataRow("dae", 0)]
    [DataRow("gltf", 1)]
    [DataRow("fbx", 1)]
    [DataRow("dae", 1)]
    public void TheAnimationsComeBackAsTheyWere(string extension, int preset)
    {
        var moveable = CreateChain();
        string path = Path.Combine(_folder, "chain." + extension);

        var result = MoveableFile.Write(path, "Chain", moveable, moveable.Animations, IOSettingsPresets.GeometryExportSettingsPresets[preset].Settings);

        Assert.AreEqual(moveable.Animations.Count, result.AnimationCount);
        Assert.AreEqual(0, result.SkippedAnimations.Count);

        var settings = FindAnimationPreset(preset == 0 ? "normal scale" : "original TR scale");
        var model = BaseGeometryImporter.CreateForFile(path, settings, null).ImportFromFile(path);
        List<WadAnimation> read = [.. ModelAxes.CorrectIfAsked(model.Animations, settings).Select(AnimationFile.FromModel)];

        // The Collada importer of Assimp puts the name of the first animation before every name.
        if (extension == "dae")
            read.ForEach(static animation => animation.Name = animation.Name["Turns_".Length..]);

        CollectionAssert.AreEquivalent(new[] { "Turns", "Slow", "One frame", "Turns (2)" }, read.Select(static animation => animation.Name).ToArray());

        AssertSameKeyFrames(moveable.Animations[0], read.Single(static animation => animation.Name == "Turns"));
        AssertSameKeyFrames(moveable.Animations[1], read.Single(static animation => animation.Name == "Slow"));
        AssertSameKeyFrames(moveable.Animations[3], read.Single(static animation => animation.Name == "Turns (2)"));

        // A single key frame is written twice, because no program takes an animation without a length.
        var single = moveable.Animations[2].KeyFrames[0];
        AssertSameKeyFrames(new WadAnimation { KeyFrames = { single, single } }, read.Single(static animation => animation.Name == "One frame"));
    }

    [TestMethod]
    [DataRow("gltf")]
    [DataRow("fbx")]
    [DataRow("dae")]
    public void EveryBoneStandsInTheFileWhereTheKeyFramesPutIt(string extension)
    {
        var moveable = CreateChain();
        string path = Path.Combine(_folder, "chain." + extension);
        MoveableFile.Write(path, "Chain", moveable, moveable.Animations, s_originalScale);

        using var context = new Assimp.AssimpContext();
        var scene = context.ImportFile(path);
        var names = MoveableSceneBuilder.GetBoneNames(moveable.Bones);

        // Outside the animations the model has its first key frame.
        AssertPose(moveable, moveable.Animations[0].KeyFrames[0], names, name => Matrix4x4.Transpose(scene.RootNode.FindNode(name).Transform), scene);

        foreach (var (name, source) in new[] { ("Turns", moveable.Animations[0]), ("Slow", moveable.Animations[1]) })
        {
            var animation = scene.Animations.Single(candidate => candidate.Name == name || candidate.Name.EndsWith("_" + name, StringComparison.Ordinal));

            Assert.AreEqual((source.KeyFrames.Count - 1) * source.FrameRate / 30.0, animation.DurationInTicks / animation.TicksPerSecond, 0.001, "The length of " + name);

            for (int k = 0; k < source.KeyFrames.Count; k++)
            {
                double time = k * source.FrameRate / 30.0 * animation.TicksPerSecond;

                AssertPose(moveable, source.KeyFrames[k], names, bone => GetTransform(animation.NodeAnimationChannels.Single(channel => channel.NodeName == bone), time), scene);
            }
        }
    }

    [TestMethod]
    [DataRow("gltf")]
    [DataRow("fbx")]
    [DataRow("dae")]
    public void TheMeshesComeBackWithTheirTexturesAndNames(string extension)
    {
        var moveable = CreateChain();
        string path = Path.Combine(_folder, "chain." + extension);
        var written = MoveableFile.Write(path, "Chain", moveable, [], s_normalScale);

        Assert.IsTrue(written.Textures.All(File.Exists), "The textures are next to the model.");
        Assert.AreEqual("chain_0.png", Path.GetFileName(written.Textures[0]));

        var settings = IOSettingsPresets.GeometryImportSettingsPresets[0].Settings with { FlipUV_V = true, PremultiplyUV = true, WrapUV = true };
        var read = WadMeshImporter.ImportEach(path, settings, default, int.MaxValue);

        Assert.IsNotNull(read);

        var names = MoveableSceneBuilder.GetBoneNames(moveable.Bones);

        for (int i = 0; i < moveable.Bones.Count; i++)
        {
            if (moveable.Bones[i].Mesh is not { Polys.Count: > 0 } source)
                continue;

            var parts = read.Where(mesh => mesh.Name.StartsWith(names[i], StringComparison.Ordinal)).ToList();

            CollectionAssert.AreEquivalent(ListCorners(source).Distinct().ToArray(), parts.SelectMany(ListCorners).Distinct().ToArray(), "The corners of " + names[i]);
            Assert.AreEqual(source.Polys.Count(static polygon => polygon.Texture.BlendMode == BlendMode.Additive) > 0, parts.Any(static part => part.Polys.Any(static polygon => polygon.Texture.BlendMode == BlendMode.Additive)));
        }
    }

    [TestMethod]
    [DataRow("gltf")]
    [DataRow("fbx")]
    [DataRow("dae")]
    [DataRow("obj")]
    [DataRow("mqo")]
    public void EachBoneComesBackAsOneMesh(string extension)
    {
        var moveable = CreateChain();
        string path = Path.Combine(_folder, "chain." + extension);
        MoveableFile.Write(path, "Chain", moveable, [], s_originalScale);

        var names = MoveableSceneBuilder.GetBoneNames(moveable.Bones).Where((_, i) => moveable.Bones[i].Mesh.Polys.Count > 0).ToList();
        var read = WadMeshImporter.ImportEach(path, IOSettingsPresets.GeometryImportSettingsPresets[1].Settings, default, int.MaxValue);

        Assert.IsNotNull(read);
        Assert.AreEqual(names.Count, read.Count, string.Join(" | ", read.Select(static mesh => mesh.Name)));

        // Some formats put a number behind the name.
        for (int i = 0; i < names.Count; i++)
            StringAssert.StartsWith(read[i].Name, names[i]);
    }

    [TestMethod]
    [DataRow("obj")]
    [DataRow("mqo")]
    [DataRow("x3d")]
    public void AFormatWithoutAnimationsGetsTheMeshesInTheirPose(string extension)
    {
        var moveable = CreateChain();
        string path = Path.Combine(_folder, "chain." + extension);
        var written = MoveableFile.Write(path, "Chain", moveable, moveable.Animations, s_originalScale);

        Assert.AreEqual(0, written.AnimationCount);
        Assert.IsTrue(File.Exists(path));

        // The importer has no reader for X3D.
        if (extension == "x3d")
            return;

        var read = WadMeshImporter.ImportMerged(path, IOSettingsPresets.GeometryImportSettingsPresets[1].Settings, default, int.MaxValue);
        var transforms = MoveableSceneBuilder.GetTransforms(moveable, moveable.Animations[0].KeyFrames[0]);

        Assert.IsNotNull(read);

        foreach (int bone in new[] { 0, 5, 11 })
        {
            foreach (var polygon in moveable.Bones[bone].Mesh.Polys)
            {
                var expected = Vector3.Transform(moveable.Bones[bone].Mesh.VertexPositions[polygon.Index0], transforms[bone]);

                Assert.IsTrue(read.VertexPositions.Exists(position => Vector3.Distance(position, expected) < 0.05f), "The corner " + expected + " of bone " + bone);
            }
        }
    }

    [TestMethod]
    public void AnimationsWithoutKeyFramesOrWithOtherBonesAreNamedAndLeftOut()
    {
        var moveable = CreateChain();
        moveable.Animations.Add(new WadAnimation { Name = "Empty" });
        moveable.Animations.Add(WadFixture.Animation("Foreign", 1, 0, 2, 3, 0, 0));

        var written = MoveableFile.Write(Path.Combine(_folder, "chain.gltf"), "Chain", moveable, moveable.Animations, s_normalScale);

        CollectionAssert.AreEqual(new[] { "Empty", "Foreign" }, written.SkippedAnimations.ToArray());
        Assert.AreEqual(4, written.AnimationCount);
    }

    [TestMethod]
    public void WritingAModelLeavesItAlone()
    {
        var moveable = CreateChain();
        var before = moveable.Clone();

        foreach (var format in MoveableFile.FileExtensions)
            MoveableFile.Write(Path.Combine(_folder, "chain." + format.Extensions[0]), "Chain", moveable, moveable.Animations, s_normalScale);

        for (int i = 0; i < moveable.Bones.Count; i++)
            Assert.IsTrue(moveable.Bones[i].Mesh.HasSameContent(before.Bones[i].Mesh), "The mesh of bone " + i);
    }

    [TestMethod]
    public void OtherFormatsAndModelsWithoutBonesAreRefused()
    {
        Assert.ThrowsException<NotSupportedException>(() => MoveableFile.Write(Path.Combine(_folder, "chain.3ds"), "Chain", CreateChain(), [], s_normalScale));
        Assert.ThrowsException<InvalidDataException>(() => MoveableFile.Write(Path.Combine(_folder, "chain.gltf"), "Chain", new WadMoveable(new WadMoveableId(1)), [], s_normalScale));
    }

    /// <summary>
    /// A model of twelve bones, of which two share a name, one has no name and one has no faces, with quarter turns about every axis, a root that moves, a slow animation and one of a single frame.
    /// </summary>
    internal static WadMoveable CreateChain()
    {
        var first = WadFixture.GradientTexture(64, 64);
        var second = WadFixture.CheckerTexture(32, 32);
        var moveable = new WadMoveable(new WadMoveableId(35));

        for (int i = 0; i < 12; i++)
        {
            moveable.Bones.Add(new WadBone
            {
                Name = i switch { 3 or 4 => "Arm", 6 => string.Empty, _ => "Bone " + i },
                OpCode = i switch { 0 => WadLinkOpcode.NotUseStack, 2 or 5 => WadLinkOpcode.Push, 7 or 9 => WadLinkOpcode.Pop, _ => WadLinkOpcode.NotUseStack },
                Translation = i == 0 ? Vector3.Zero : new Vector3(i * 10, -40, 20 - i * 5),
                Mesh = i == 8 ? new WadMesh { Name = "Nothing" } : WadFixture.Mesh("Mesh" + i, 5 + i % 3, i % 2 == 0 ? first : second, i, WadMeshLightingType.Normals)
            });
        }

        moveable.Animations.Add(CreateAnimation("Turns", 1, 12, static (k, bone) => ((k + bone) % 12) switch
        {
            0 => Vector3.Zero,
            1 => new Vector3(90, 0, 0),
            2 => new Vector3(0, 90, 0),
            3 => new Vector3(0, 0, 90),
            4 => new Vector3(270, 45, 0),
            5 => new Vector3(180, 0, 180),
            6 => new Vector3(0, 180, 0),
            7 => new Vector3(90, 90, 90),
            8 => new Vector3(12, 345, 200),
            9 => new Vector3(-89, 17, 33),
            10 => new Vector3(0, 270, 270),
            _ => new Vector3(33, 66, 99)
        }));

        moveable.Animations.Add(CreateAnimation("Slow", 4, 6, static (k, bone) => new Vector3(k * 25, bone * 40 + k * 70, k * -35)));
        moveable.Animations.Add(CreateAnimation("One frame", 1, 1, static (_, bone) => new Vector3(bone, 90, 0)));
        moveable.Animations.Add(CreateAnimation("Turns", 2, 3, static (k, bone) => new Vector3(0, k * 90 + bone, 0)));

        return moveable;
    }

    private static WadAnimation CreateAnimation(string name, byte frameRate, int keyFrames, Func<int, int, Vector3> getAngles)
    {
        var animation = new WadAnimation { Name = name, FrameRate = frameRate, EndFrame = (ushort)((keyFrames - 1) * frameRate) };

        for (int k = 0; k < keyFrames; k++)
        {
            var keyFrame = new WadKeyFrame { Offset = new Vector3(k * 7, -400 - k, k * 128) };

            for (int bone = 0; bone < 12; bone++)
                keyFrame.Angles.Add(new WadKeyFrameRotation { Rotations = getAngles(k, bone) });

            animation.KeyFrames.Add(keyFrame);
        }

        return animation;
    }

    private static IOGeometrySettings FindAnimationPreset(string scale)
        => IOSettingsPresets.AnimationSettingsPresets.Single(preset => preset.Name == "Model of WadTool, " + scale).Settings;

    private static void AssertSameKeyFrames(WadAnimation expected, WadAnimation actual)
    {
        Assert.AreEqual(expected.KeyFrames.Count, actual.KeyFrames.Count);

        for (int k = 0; k < expected.KeyFrames.Count; k++)
        {
            Assert.IsTrue(Vector3.Distance(expected.KeyFrames[k].Offset, actual.KeyFrames[k].Offset) < 0.05f, "The position of key frame " + k + ": " + actual.KeyFrames[k].Offset);
            Assert.AreEqual(expected.KeyFrames[k].Angles.Count, actual.KeyFrames[k].Angles.Count);

            for (int bone = 0; bone < expected.KeyFrames[k].Angles.Count; bone++)
            {
                var first = Quaternion.CreateFromRotationMatrix(expected.KeyFrames[k].Angles[bone].RotationMatrix);
                var second = Quaternion.CreateFromRotationMatrix(actual.KeyFrames[k].Angles[bone].RotationMatrix);

                Assert.IsTrue(Math.Abs(Quaternion.Dot(first, second)) > 0.99999f,
                    "Bone " + bone + " in key frame " + k + ": " + expected.KeyFrames[k].Angles[bone].Rotations + " and " + actual.KeyFrames[k].Angles[bone].Rotations);
            }
        }
    }

    // Compares points of the bones instead of the matrices: these are what a user sees.
    private static void AssertPose(WadMoveable moveable, WadKeyFrame keyFrame, IReadOnlyList<string> names, Func<string, Matrix4x4> getTransform, Assimp.Scene scene)
    {
        var expected = MoveableSceneBuilder.GetTransforms(moveable, keyFrame);

        for (int i = 0; i < names.Count; i++)
        {
            var node = scene.RootNode.FindNode(names[i]);
            Assert.IsNotNull(node, names[i]);

            var transform = getTransform(names[i]);

            for (var parent = node.Parent; parent is not null; parent = parent.Parent)
                transform *= names.Contains(parent.Name) ? getTransform(parent.Name) : Matrix4x4.Transpose(parent.Transform);

            foreach (var point in new[] { Vector3.Zero, new Vector3(100, 0, 0), new Vector3(0, 100, 0), new Vector3(0, 0, 100) })
            {
                var inWad = Vector3.Transform(point, expected[i]);
                var inFile = Vector3.Transform(point with { Z = -point.Z }, transform);

                Assert.IsTrue(Vector3.Distance(inWad with { Z = -inWad.Z }, inFile) < 0.3f, names[i] + " at " + point + ": " + inWad + " and " + inFile);
            }
        }
    }

    private static Matrix4x4 GetTransform(Assimp.NodeAnimationChannel channel, double time)
        => Matrix4x4.CreateFromQuaternion(channel.RotationKeys.MinBy(key => Math.Abs(key.Time - time)).Value)
            * Matrix4x4.CreateTranslation(channel.PositionKeys.MinBy(key => Math.Abs(key.Time - time)).Value);

    // The corners of all faces, with their positions and the size of the texture area, which do not depend on how the file cuts the faces into meshes.
    private static IEnumerable<string> ListCorners(WadMesh mesh)
    {
        foreach (var polygon in mesh.Polys)
        {
            int[] corners = polygon.Shape == WadPolygonShape.Quad ? [polygon.Index0, polygon.Index1, polygon.Index2, polygon.Index3] : [polygon.Index0, polygon.Index1, polygon.Index2];

            // The formats write the quads as two triangles or leave them, so only the set of the corners counts.
            foreach (int corner in corners.Distinct())
            {
                var position = mesh.VertexPositions[corner];
                yield return FormattableString.Invariant($"{Math.Round(position.X, 1)} {Math.Round(position.Y, 1)} {Math.Round(position.Z, 1)}");
            }
        }
    }
}
