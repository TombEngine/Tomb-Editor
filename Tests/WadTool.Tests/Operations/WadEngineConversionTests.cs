using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.IO;
using TombLib.Wad;
using WadTool.Operations;

namespace WadTool.Tests.Operations;

/// <summary>The plan of the conversion to the newer engine, which the window shows before it converts.</summary>
[TestClass]
public sealed class WadEngineConversionTests
{
    [TestMethod]
    public void AnObjectWithoutASlotInTheNewerEngineIsLeftOut_AndTheOlderWadStaysAsItWas()
    {
        const uint unknown = 60000;

        var older = WadFixture.Create();
        older.Moveables.Add(new WadMoveableId(unknown), WadFixture.BareMoveable(unknown, WadFixture.GradientTexture(8, 8)));

        string dump = WadTextDump.Dump(older);
        var plan = WadEngineConversion.Plan(older);
        var converted = WadEngineConversion.ToTombEngine(older, TombEngineConverter.ReferenceWadPath);

        CollectionAssert.AreEqual(new IWadObjectId[] { new WadMoveableId(unknown) }, plan.Where(static item => item.To is null).Select(static item => item.From).ToArray());
        Assert.AreEqual(0, WadEngineConversion.FindOverwritten(plan).Count());
        Assert.AreEqual((TRVersion.Game.TombEngine, 3, 2, 1), (converted.GameVersion, converted.Moveables.Count, converted.Statics.Count, converted.SpriteSequences.Count));
        Assert.AreEqual(dump, WadTextDump.Dump(older));
    }

    [TestMethod]
    public void ALaterObjectReplacesAnEarlierOneInTheSameSlot()
    {
        IWadObjectId first = new WadMoveableId(1), second = new WadMoveableId(2), other = new WadMoveableId(3), slot = new WadMoveableId(9);

        CollectionAssert.AreEqual(new[] { first }, WadEngineConversion.FindOverwritten([(first, slot), (other, null), (second, slot)]).ToArray());
    }
}
