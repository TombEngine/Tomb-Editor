using Assimp;
using TombLib.GeometryIO.Importers;

namespace TombLib.Tests.GeometryIO.Importers;

[TestClass]
public sealed class AssimpImporterTests
{
    [TestMethod]
    public void EmbeddedTexelsKeepTheirRowsChannelsAndAlpha()
    {
        Texel[] pixels = [new(1, 2, 3, 4), new(5, 6, 7, 8), new(9, 10, 11, 12), new(13, 14, 15, 16)];
        var texture = new EmbeddedTexture(2, 2, pixels, "colors");
        var image = AssimpImporter.DecodeEmbeddedTexture(texture);

        Assert.AreEqual(2, image.Width);
        Assert.AreEqual(2, image.Height);
        byte[] expected = [1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16];
        CollectionAssert.AreEqual(expected, image.ToByteArray());
    }

    [TestMethod]
    [DataRow("Bone_1", "Bone_1")]
    [DataRow("Bone_10", "Bone_10")]
    [DataRow("Bone_10_$AssimpFbx$_Rotation", "Bone_10")]
    [DataRow("Armature|Bone_1", "Bone_1")]
    [DataRow("Bone_1_end", "Bone_1")]
    [DataRow("ForeArm_$AssimpFbx$_Rotation", "ForeArm")]
    [DataRow("Arm.001", "Arm")]
    [DataRow("LaraForeArm", "ForeArm")]
    [DataRow("RightLeg", "RightLeg")]
    [DataRow("mRightLegs", "RightLeg")]
    [DataRow("Bone_100", "")]
    [DataRow("Camera", "")]
    [DataRow("Bone_1|ForeArm", "Bone_1 ForeArm")]
    public void AChannelBelongsToTheMeshOfItsName_AlsoWithAPrefixOrASuffix(string nodeName, string expected)
    {
        string[] meshes = ["Arm", "Bone_1", "Bone_2", "Bone_10", "ForeArm", "Leg", "RightLeg"];

        Assert.AreEqual(expected, string.Join(' ', AssimpAnimationReader.FindMeshesOfChannel(meshes, nodeName).Select(index => meshes[index])));
    }
}
