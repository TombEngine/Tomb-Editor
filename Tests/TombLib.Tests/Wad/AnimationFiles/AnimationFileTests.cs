using System.Numerics;
using System.Text;
using System.Xml;
using System.Xml.Serialization;
using TombLib.GeometryIO;
using TombLib.Wad;
using TombLib.Wad.AnimationFiles;
using AssimpAnimation = Assimp.Animation;
using AssimpMesh = Assimp.Mesh;
using AssimpNode = Assimp.Node;

namespace TombLib.Tests.Wad.AnimationFiles;

[TestClass]
public sealed class AnimationFileTests
{
    private static string s_folder = string.Empty;

    [ClassInitialize]
    public static void CreateFolder(TestContext context)
        => s_folder = Directory.CreateTempSubdirectory("AnimationFileTests").FullName;

    [ClassCleanup]
    public static void DeleteFolder()
        => Directory.Delete(s_folder, recursive: true);

    [TestMethod]
    public void TheXmlThatTheAnimationEditorWritesIsReadBack_WithItsParameters()
    {
        var animation = new WadAnimation { Name = "Run", FrameRate = 2, StateId = 3, NextAnimation = 1, EndFrame = 2, StartVelocity = 5.5f };
        animation.KeyFrames.Add(KeyFrame(3, new Vector3(0, -10, 0)));
        animation.KeyFrames.Add(KeyFrame(3, new Vector3(0, -12, 4)));
        animation.AnimCommands.Add(new WadAnimCommand { Type = WadAnimCommandType.SetJumpDistance, Parameter1 = 4, Parameter2 = 8 });

        string path = Path.Combine(s_folder, "run.anim");
        WriteAsTheEditorDoes(animation, path);

        var contents = AnimationFile.Read(path, new IOGeometrySettings(), 7);
        var entry = contents.Animations.Single();

        Assert.AreEqual(AnimationFileFormat.Xml, contents.Format);
        Assert.IsTrue(entry.HasProperties);
        Assert.AreEqual("Run", entry.Name);
        Assert.AreEqual(3, entry.BoneCount);
        Assert.AreEqual(2, entry.Animation.FrameRate);
        Assert.AreEqual(1, entry.Animation.NextAnimation, "The next animation of the XML is absolute.");
        Assert.AreEqual(5.5f, entry.Animation.StartVelocity);
        Assert.AreEqual(new Vector3(0, -12, 4), entry.Animation.KeyFrames[1].Offset);
        Assert.AreEqual(8, entry.Animation.AnimCommands.Single().Parameter2);
    }

    [TestMethod]
    public void AFileThatIsNotOfItsKindIsRefused_AndAFormatThatIsNotImportedNamesTheFormatsThatAre()
    {
        string notAnimation = Path.Combine(s_folder, "other.anim");
        File.WriteAllText(notAnimation, "<WadMoveable />");

        Assert.ThrowsException<InvalidDataException>(() => AnimationFile.Read(notAnimation, new IOGeometrySettings(), 0));

        var refusal = Assert.ThrowsException<ArgumentException>(() => AnimationFile.GetFormat("C:\\models\\lara.obj"));

        StringAssert.Contains(refusal.Message, ".fbx");
        StringAssert.Contains(refusal.Message, ".trw");
        Assert.AreEqual(AnimationFileFormat.Model, AnimationFile.GetFormat("C:\\models\\lara.FBX"));
    }

    [TestMethod]
    public void TheAnimationsOfAModelAreReadThroughTheImporter_WithOneBonePerMesh()
    {
        string path = Path.Combine(s_folder, "walk.fbx");
        WriteModel(path, "Hips", "Head");

        var contents = AnimationFile.Read(path, IOSettingsPresets.AnimationSettingsPresets[1].Settings, 0);
        var entry = AnimationFile.Choose(contents, null, null);

        Assert.AreEqual(AnimationFileFormat.Model, contents.Format);
        Assert.IsFalse(entry.HasProperties);
        Assert.AreEqual(2, entry.BoneCount, "Each mesh of the model is a bone.");
        Assert.AreEqual(3, entry.Animation.KeyFrames.Count);
        Assert.AreEqual(2, entry.Animation.EndFrame, "A model animation plays one key frame per game frame.");
        Assert.AreEqual(1, entry.Animation.FrameRate);
        Assert.IsTrue(entry.Animation.KeyFrames.Any(frame => frame.Angles.Any(angle => angle.Rotations != Vector3.Zero)), "The rotations of the channels reach the key frames.");
    }

    [TestMethod]
    public void ABoneWhoseNameBeginsWithTheNameOfAnotherOneKeepsItsRotation()
    {
        string path = Path.Combine(s_folder, "numbered.fbx");
        WriteModel(path, "Bone_1", "Bone_10");

        var animation = AnimationFile.Read(path, IOSettingsPresets.AnimationSettingsPresets[1].Settings, 0).Animations.Single().Animation;

        Assert.IsTrue(animation.KeyFrames.All(frame => frame.Angles[0].Rotations == Vector3.Zero), "Bone_1 does not turn.");
        Assert.IsTrue(animation.KeyFrames.Any(frame => frame.Angles[1].Rotations != Vector3.Zero), "Bone_10 turns.");
    }

    [TestMethod]
    public void AnAnimationIsChosenByIndexOrName_AndAChoiceThatNamesNoneOrSeveralListsThem()
    {
        var contents = new AnimationFileContents(
            AnimationFileFormat.Model,
            [Entry(0, "Walk", 15), Entry(1, "Run", 15), Entry(2, "run", 15)],
            []);

        Assert.AreEqual("Run", AnimationFile.Choose(contents, 1, null).Name);
        Assert.AreEqual("Walk", AnimationFile.Choose(contents, null, "WALK").Name, "A name is found in any case.");

        string none = Assert.ThrowsException<ArgumentException>(() => AnimationFile.Choose(contents, null, null)).Message;
        string shared = Assert.ThrowsException<ArgumentException>(() => AnimationFile.Choose(contents, null, "Run")).Message;
        string missing = Assert.ThrowsException<ArgumentException>(() => AnimationFile.Choose(contents, 3, null)).Message;

        foreach (string message in new[] { none, shared, missing })
            StringAssert.Contains(message, "0: \"Walk\" (2 key frames, 15 bones)");

        Assert.ThrowsException<ArgumentException>(() => AnimationFile.Choose(contents, 0, "Walk"));
        Assert.AreEqual("Walk", AnimationFile.Choose(new AnimationFileContents(AnimationFileFormat.Xml, [Entry(0, "Walk", 3)], []), null, null).Name);
    }

    private static AnimationFileEntry Entry(int index, string name, int bones)
    {
        var animation = new WadAnimation { Name = name };
        animation.KeyFrames.Add(KeyFrame(bones, Vector3.Zero));
        animation.KeyFrames.Add(KeyFrame(bones, Vector3.Zero));

        return new AnimationFileEntry(index, name, animation, false);
    }

    private static WadKeyFrame KeyFrame(int bones, Vector3 offset)
    {
        var frame = new WadKeyFrame { Offset = offset };

        for (int i = 0; i < bones; i++)
            frame.Angles.Add(new WadKeyFrameRotation { Rotations = new Vector3(i * 10, 0, 0) });

        return frame;
    }

    // The animation editor serializes into a string, whose declaration says UTF-16, and writes the string in UTF-8.
    private static void WriteAsTheEditorDoes(WadAnimation animation, string path)
    {
        var serializer = new XmlSerializer(typeof(WadAnimation));
        using var text = new StringWriter();

        using (var writer = XmlWriter.Create(text))
            serializer.Serialize(writer, animation);

        File.WriteAllText(path, text.ToString(), new UTF8Encoding(false));
    }

    // A model of two meshes, each on a node of its own, with one animation of three keys that turns the second node and moves the first.
    private static void WriteModel(string path, string first, string second)
    {
        var scene = new Assimp.Scene { RootNode = new AssimpNode("Root") };
        scene.Materials.Add(new Assimp.Material { Name = "Material" });

        foreach (string name in new[] { first, second })
        {
            var mesh = new AssimpMesh(name, Assimp.PrimitiveType.Triangle) { MaterialIndex = 0 };
            mesh.Vertices.AddRange([new Vector3(0, 0, 0), new Vector3(1, 0, 0), new Vector3(0, 1, 0)]);
            mesh.Normals.AddRange([Vector3.UnitZ, Vector3.UnitZ, Vector3.UnitZ]);
            mesh.Faces.Add(new Assimp.Face([0, 1, 2]));

            var node = new AssimpNode(name, scene.RootNode);
            node.MeshIndices.Add(scene.MeshCount);
            scene.Meshes.Add(mesh);
            scene.RootNode.Children.Add(node);
        }

        var animation = new AssimpAnimation { Name = "Walk", DurationInTicks = 2, TicksPerSecond = 30 };

        var moving = new Assimp.NodeAnimationChannel { NodeName = first };
        var turning = new Assimp.NodeAnimationChannel { NodeName = second };

        for (int i = 0; i < 3; i++)
        {
            moving.PositionKeys.Add(new Assimp.VectorKey(i, new Vector3(0, i * 10, 0), Assimp.AnimationInterpolation.Linear));
            moving.RotationKeys.Add(new Assimp.QuaternionKey(i, Quaternion.Identity, Assimp.AnimationInterpolation.Linear));
            turning.PositionKeys.Add(new Assimp.VectorKey(i, Vector3.Zero, Assimp.AnimationInterpolation.Linear));
            turning.RotationKeys.Add(new Assimp.QuaternionKey(i, Quaternion.CreateFromAxisAngle(Vector3.UnitY, i * 0.5f), Assimp.AnimationInterpolation.Linear));
        }

        animation.NodeAnimationChannels.Add(moving);
        animation.NodeAnimationChannels.Add(turning);
        scene.Animations.Add(animation);

        using var context = new Assimp.AssimpContext();

        Assert.IsTrue(context.ExportFile(scene, path, "fbx"), "The model was written.");
    }
}
