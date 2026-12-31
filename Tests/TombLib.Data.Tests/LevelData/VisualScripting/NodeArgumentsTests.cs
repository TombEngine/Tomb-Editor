using System.IO;
using System.Text;
using System.Threading;
using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.IO;
using TombLib.LevelData.VisualScripting;
using TombLib.Utils;

namespace TombLib.Data.Tests.LevelData.VisualScripting;

/// <summary>A node keeps the value of each argument by its name when the catalog lists other arguments for its function than the ones the level was saved with.</summary>
[TestClass]
[DoNotParallelize]
public class NodeArgumentsTests
{
    private const string Signature = "NodeArgumentsTestFunction";

    [ClassInitialize]
    public static void LoadCatalogs(TestContext _)
        => CatalogSetup.EnsureLoaded();

    [TestMethod]
    [DataRow("a,b,c", "a=1,b=2,c=3", DisplayName = "The same arguments")]
    [DataRow("c,a,b", "c=3,a=1,b=2", DisplayName = "Another order")]
    [DataRow("a,b,c,d", "a=1,b=2,c=3,d=default d", DisplayName = "One at the end is new")]
    [DataRow("a,b", "a=1,b=2", DisplayName = "The last one is gone")]
    [DataRow("b,c", "b=2,c=3", DisplayName = "The first one is gone")]
    [DataRow("a,c", "a=1,c=3", DisplayName = "One in the middle is gone")]
    [DataRow("a,renamed,c", "a=1,renamed=default renamed,c=3", DisplayName = "One in the middle has another name")]
    [DataRow("c,new,b", "c=3,new=default new,b=2", DisplayName = "One is gone, one is new and the order is another")]
    [DataRow("", "", DisplayName = "None is left")]
    public void AValueStaysWithTheNameOfItsArgument(string catalog, string expected)
        => Assert.AreEqual(expected, WithFunction(catalog, () => Text(Load(Save(Node("a=1", "b=2", "c=3"))))));

    [TestMethod]
    public void ANodeThatFitsItsFunction_IsSavedWithTheSameBytesAgain()
    {
        byte[] saved = Save(Node("a=1", "b=2", "c=3"));
        byte[] again = WithFunction("a,b,c", () => Save(Load(saved)));

        CollectionAssert.AreEqual(saved, again);
    }

    [TestMethod]
    [DataRow("a,b", "a=1,b=2", DisplayName = "The same number")]
    [DataRow("a", "a=1", DisplayName = "Fewer arguments")]
    [DataRow("a,b,c", "a=1,b=2,c=default c", DisplayName = "More arguments")]
    public void ValuesWithoutNames_KeepTheOrderOfTheFunction(string catalog, string expected)
    {
        byte[] saved = Save(new TriggerNodeAction { Function = Signature, Name = NameThatIsReplaced });
        ReplaceNameByOldArguments(saved, "1", "2");

        Assert.AreEqual(expected, WithFunction(catalog, () => Text(Load(saved))));
    }

    // An old file has a chunk with the bare value for each argument. Two of them with one character each are as long as the chunk of this name.
    private const string NameThatIsReplaced = "twelve chars";

    private static void ReplaceNameByOldArguments(byte[] file, params string[] values)
    {
        byte[] name = Chunk("TeNodeName", NameThatIsReplaced);
        byte[] arguments = [.. values.SelectMany(static value => Chunk("TeNodeArg", value))];
        int start = file.AsSpan().IndexOf(name);

        Assert.IsTrue(start >= 0, "The name of the node is in the file.");
        Assert.AreEqual(name.Length, arguments.Length);
        arguments.CopyTo(file, start);
    }

    private static byte[] Chunk(string id, string value)
        => [(byte)id.Length, .. Encoding.ASCII.GetBytes(id), (byte)value.Length, .. Encoding.UTF8.GetBytes(value)];

    private static TriggerNodeAction Node(params string[] arguments)
    {
        var node = new TriggerNodeAction { Function = Signature };

        foreach (string argument in arguments)
        {
            string[] parts = argument.Split('=');

            node.Arguments.Add(new TriggerNodeArgument { Name = parts[0], Value = parts[1] });
        }

        return node;
    }

    private static string Text(TriggerNode node)
        => string.Join(',', node.Arguments.Select(static argument => argument.Name + "=" + argument.Value));

    private static T WithFunction<T>(string argumentNames, Func<T> action)
    {
        var function = new NodeFunction { Name = Signature, Signature = Signature, Section = string.Empty };

        foreach (string name in argumentNames.Split(',', StringSplitOptions.RemoveEmptyEntries))
            function.Arguments.Add(new ArgumentLayout { Name = name, DefaultValue = "default " + name });

        ScriptingUtils.NodeFunctions.Add(function);

        try
        {
            return action();
        }
        finally
        {
            ScriptingUtils.NodeFunctions.Remove(function);
        }
    }

    private static byte[] Save(TriggerNode node)
    {
        Level level = Level.CreateSimpleLevel(TRVersion.Game.TombEngine);
        var set = new VolumeEventSet { Name = "Set" };

        set.Events[EventType.OnVolumeEnter] = new Event { Mode = EventSetMode.NodeEditor, Nodes = [node] };
        level.Settings.VolumeEventSets.Add(set);

        using var stream = new MemoryStream();

        Prj2Writer.SaveToPrj2(stream, level);

        return stream.ToArray();
    }

    private static TriggerNode Load(byte[] file)
    {
        using var stream = new MemoryStream(file, writable: false);
        Level level = Prj2Loader.LoadFromPrj2("level.prj2", stream, new ProgressReporterSimple(), CancellationToken.None, new Prj2Loader.Settings());

        return level.Settings.VolumeEventSets[0].Events[EventType.OnVolumeEnter].Nodes[0];
    }
}
