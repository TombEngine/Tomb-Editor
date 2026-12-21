using TombLib.LevelData;
using TombLib.LevelData.ObjectProperties;

namespace TombLib.Tests.LevelData.ObjectProperties;

/// <summary>
/// Which property values of objects each game version uses, as the property windows of the editor offer them and <c>objects.edit</c> checks them.
/// </summary>
[TestClass]
public class ObjectPropertySupportTests
{
    [TestMethod]
    public void TheOcbOfAMoveableIsFromTr4_AndOfAStaticMeshTrngOnly()
    {
        Assert.IsFalse(ObjectPropertySupport.HasMoveableOcb(TRVersion.Game.TR3));
        Assert.IsTrue(ObjectPropertySupport.HasMoveableOcb(TRVersion.Game.TR4));
        Assert.IsTrue(ObjectPropertySupport.HasMoveableOcb(TRVersion.Game.TombEngine));
        Assert.IsTrue(ObjectPropertySupport.HasStaticOcb(TRVersion.Game.TRNG));
        Assert.IsFalse(ObjectPropertySupport.HasStaticOcb(TRVersion.Game.TR4));
        Assert.IsFalse(ObjectPropertySupport.HasStaticOcb(TRVersion.Game.TombEngine));
    }

    [TestMethod]
    public void TheScaleOfAStaticMeshAndTheMirrorOfAPortalAreTombEngineOnly_AndRoomSpritesTr1AndTr2()
    {
        Assert.IsTrue(ObjectPropertySupport.HasStaticScale(TRVersion.Game.TombEngine));
        Assert.IsFalse(ObjectPropertySupport.HasStaticScale(TRVersion.Game.TRNG));
        Assert.IsTrue(ObjectPropertySupport.HasPortalMirror(TRVersion.Game.TombEngine));
        Assert.IsFalse(ObjectPropertySupport.HasPortalMirror(TRVersion.Game.TR5));
        Assert.IsTrue(ObjectPropertySupport.HasRoomSprites(TRVersion.Game.TR1));
        Assert.IsTrue(ObjectPropertySupport.HasRoomSprites(TRVersion.Game.TR2));
        Assert.IsFalse(ObjectPropertySupport.HasRoomSprites(TRVersion.Game.TR3));
    }
}
