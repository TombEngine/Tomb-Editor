using System.IO;
using System.Threading;
using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.IO;
using TombLib.LevelData.VisualScripting;
using TombLib.Utils;

namespace TombLib.Tests.LevelData.IO;

/// <summary>A node that names an object by a name which the engine no longer has gets the current name when the level is loaded, so a build alone repairs the script.</summary>
[TestClass]
public class Prj2RenamedObjectTests
{
    [ClassInitialize]
    public static void LoadCatalogs(TestContext _)
        => CatalogSetup.EnsureLoaded();

    [TestMethod]
    public void AnObjectWithAFormerName_HasTheCurrentNameInEveryNode_AndInTheScript()
    {
        TriggerNodeAction next = Node("TEN.Objects.ObjID.INVENTORY_POLAROID");
        TriggerNodeAction otherwise = Node("TEN.Objects.ObjID.HIGH_OBJECT");
        var condition = new TriggerNodeCondition { Function = "Test", Next = next, Else = otherwise };

        condition.Arguments.Add(new TriggerNodeArgument { Name = "object", Value = "TEN.Objects.ObjID.CLASSIC_ROLLINGBALL" });

        TriggerNode loaded = SaveAndLoad(condition);
        string script = ScriptingUtils.ParseNodes([loaded], "Test");

        Assert.AreEqual("TEN.Objects.ObjID.CLASSIC_ROLLING_BALL", loaded.Arguments[0].Value);
        StringAssert.Contains(script, "(TEN.Objects.ObjID.CLASSIC_ROLLING_BALL)");
        StringAssert.Contains(script, "(TEN.Objects.ObjID.INVENTORY_PHOTO)");
        StringAssert.Contains(script, "(TEN.Objects.ObjID.HIGH_OBJECT1)");
    }

    [TestMethod]
    [DataRow("TEN.Objects.ObjID.LARA")]
    [DataRow("TEN.Objects.ObjID.NO_SUCH_OBJECT")]
    [DataRow("TEN.Objects.ObjID.CUSTOM_SPRITES")]
    [DataRow("\"CLASSIC_ROLLINGBALL\"")]
    [DataRow("")]
    public void EveryOtherValueStaysAsItIs(string value)
        => Assert.AreEqual(value, SaveAndLoad(Node(value)).Arguments[0].Value);

    private static TriggerNodeAction Node(string value)
    {
        var node = new TriggerNodeAction { Function = "Test" };

        node.Arguments.Add(new TriggerNodeArgument { Name = "object", Value = value });

        return node;
    }

    private static TriggerNode SaveAndLoad(TriggerNode node)
    {
        Level level = Level.CreateSimpleLevel(TRVersion.Game.TombEngine);
        var set = new VolumeEventSet { Name = "Set" };

        set.Events[EventType.OnVolumeEnter] = new Event { Mode = EventSetMode.NodeEditor, Nodes = [node] };
        level.Settings.VolumeEventSets.Add(set);

        using var stream = new MemoryStream();

        Prj2Writer.SaveToPrj2(stream, level);
        stream.Position = 0;

        Level loaded = Prj2Loader.LoadFromPrj2("level.prj2", stream, new ProgressReporterSimple(), CancellationToken.None, new Prj2Loader.Settings());

        return loaded.Settings.VolumeEventSets[0].Events[EventType.OnVolumeEnter].Nodes[0];
    }
}
