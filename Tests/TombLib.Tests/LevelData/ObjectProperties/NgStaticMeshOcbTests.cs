using TombLib.LevelData;
using TombLib.LevelData.ObjectProperties;

namespace TombLib.Tests.LevelData.ObjectProperties;

/// <summary>
/// The bit layout of the OCB of a TRNG static mesh, which the static mesh window and <c>objects.edit</c> (ngFlags) both write: the standard flags, or the scalable flag with the scale
/// in the bits of the standard flags, and the specific shatter flag in both modes. The bits outside the flags belong to nothing that the window shows and are kept.
/// </summary>
[TestClass]
public class NgStaticMeshOcbTests
{
    [TestMethod]
    public void TheStandardFlagsAreWrittenAsTheirBits()
    {
        short ocb = NgStaticMeshOcb.Encode(0, StaticMeshFlags.DisableCollision | StaticMeshFlags.HardShatter, 0);

        Assert.AreEqual((short)(4 | 1024), ocb);
        Assert.IsTrue(NgStaticMeshOcb.Has(ocb, StaticMeshFlags.DisableCollision));
        Assert.IsTrue(NgStaticMeshOcb.Has(ocb, StaticMeshFlags.HardShatter));
        Assert.IsFalse(NgStaticMeshOcb.Has(ocb, StaticMeshFlags.Scalable));
    }

    [TestMethod]
    public void AScalableMeshKeepsItsScaleInTheBitsOfTheStandardFlags()
    {
        short ocb = NgStaticMeshOcb.Encode(0, StaticMeshFlags.Scalable | StaticMeshFlags.DisableCollision, 250);

        Assert.IsTrue(NgStaticMeshOcb.Has(ocb, StaticMeshFlags.Scalable));
        Assert.AreEqual(250, NgStaticMeshOcb.ScaleOf(ocb), "The standard flags are left out while the mesh is scalable; the scale takes their bits.");
        Assert.AreEqual((short)(4096 + 4 * 250), ocb);
    }

    [TestMethod]
    public void TheLargestScaleFitsInItsBits()
    {
        short ocb = NgStaticMeshOcb.Encode(0, StaticMeshFlags.Scalable, NgStaticMeshOcb.MaxScale);

        Assert.AreEqual(NgStaticMeshOcb.MaxScale, NgStaticMeshOcb.ScaleOf(ocb));
        Assert.IsTrue(NgStaticMeshOcb.Has(ocb, StaticMeshFlags.Scalable));
        Assert.IsFalse(NgStaticMeshOcb.Has(ocb, StaticMeshFlags.SpecificShatter), "The scale must not reach the bit of the specific shatter.");
    }

    [TestMethod]
    public void TheSpecificShatterIsWrittenInBothModes()
    {
        short standard = NgStaticMeshOcb.Encode(0, StaticMeshFlags.SpecificShatter, 0);
        short scalable = NgStaticMeshOcb.Encode(0, StaticMeshFlags.SpecificShatter | StaticMeshFlags.Scalable, 100);

        Assert.IsTrue(NgStaticMeshOcb.Has(standard, StaticMeshFlags.SpecificShatter));
        Assert.IsTrue(NgStaticMeshOcb.Has(scalable, StaticMeshFlags.SpecificShatter));
        Assert.AreEqual(100, NgStaticMeshOcb.ScaleOf(scalable));
    }

    [TestMethod]
    public void TheBitsOutsideTheFlagsAreKept()
    {
        const short previous = unchecked((short)(0x8000 | 0x4000 | 3 | 4 | 4096));

        short ocb = NgStaticMeshOcb.Encode(previous, StaticMeshFlags.GlassTrasparency, 0);

        Assert.AreEqual(unchecked((short)(0x8000 | 0x4000 | 3 | 8)), ocb, "The two low bits and the two high bits stay; every flag is written anew.");
    }

    [TestMethod]
    public void EveryStandardFlagRoundTrips()
    {
        foreach (StaticMeshFlags flag in Enum.GetValues<StaticMeshFlags>())
        {
            if (flag is StaticMeshFlags.None or StaticMeshFlags.All or StaticMeshFlags.Scalable)
                continue;

            short ocb = NgStaticMeshOcb.Encode(0, flag, 0);

            Assert.IsTrue(NgStaticMeshOcb.Has(ocb, flag), flag.ToString());
            Assert.AreEqual((short)flag, ocb, flag.ToString());
        }
    }
}
