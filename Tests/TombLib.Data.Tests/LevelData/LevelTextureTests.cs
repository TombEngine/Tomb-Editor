using TombLib.LevelData;

namespace TombLib.Data.Tests.LevelData;

/// <summary>
/// The equality of level textures, which the undo step of the level settings uses to tell whether a window changed a texture: the custom bump file counts, and a
/// texture without one (a null path, as a texture made without a file has) can be compared with any other texture without throwing, and differs from one that has a file.
/// </summary>
[TestClass]
public class LevelTextureTests
{
    [TestMethod]
    public void ATextureWithoutACustomBumpFileDiffersFromTheSameTextureWithOne()
    {
        var withoutFile = new LevelTexture();
        var withFile = (LevelTexture)withoutFile.Clone();

        withFile.BumpPath = "bump.png";

        Assert.IsNull(withoutFile.BumpPath);
        Assert.IsFalse(withoutFile.Equals(withFile));
        Assert.IsFalse(withFile.Equals(withoutFile));
    }

    [TestMethod]
    public void NoReferencedFileEqualsNothing()
    {
        Assert.IsFalse(new LevelTexture().Equals(null));
        Assert.IsFalse(new ReferencedWad().Equals(null));
        Assert.IsFalse(new ReferencedSoundCatalog().Equals(null));
        Assert.IsFalse(new ImportedGeometry().Equals(null));
    }

    [TestMethod]
    public void TheCustomBumpFilesOfTwoTexturesCompareWithoutCase()
    {
        var first = new LevelTexture { BumpPath = "Bump.PNG" };
        var second = (LevelTexture)first.Clone();

        second.BumpPath = "bump.png";

        Assert.IsTrue(first.Equals(second));
    }
}
