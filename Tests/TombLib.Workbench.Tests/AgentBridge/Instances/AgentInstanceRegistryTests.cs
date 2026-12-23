using System.Diagnostics;
using System.IO;
using Nickelony.Toolkit.UserPipes;
using TombLib.Workbench.AgentBridge;
using TombLib.Workbench.AgentBridge.Instances;

namespace TombLib.Workbench.Tests.AgentBridge.Instances;

/// <summary>
/// The list of the running instances: a bridge name for every window that a pipe accepts, entries that follow the bridge, and entries of ended processes that drop out.
/// </summary>
[TestClass]
public class AgentInstanceRegistryTests
{
    // No process has this id: Windows gives multiples of four and Linux stays far below it.
    private const int EndedProcessId = int.MaxValue;

    private string _folder = string.Empty;

    [TestInitialize]
    public void CreateFolder()
        => _folder = Path.Combine(Path.GetTempPath(), "agent-instances-" + Guid.NewGuid().ToString("N"));

    [TestCleanup]
    public void DeleteFolder()
    {
        if (Directory.Exists(_folder))
            Directory.Delete(_folder, recursive: true);
    }

    [TestMethod]
    public void EveryToolOfTheSuite_GetsANewBridgeNameForEachWindow_ThatAPipeAccepts()
    {
        foreach (AgentTool tool in AgentTools.All)
        {
            string first = AgentInstance.CreateBridgeName(tool.Id);
            string second = AgentInstance.CreateBridgeName(tool.Id);

            UserPipeOperations.ValidateName(first, "name");
            StringAssert.StartsWith(first, tool.Id + ".", "The name of a pipe tells which tool serves it.");
            Assert.AreNotEqual(first, second, "Two windows of a tool, or two projects of one TombIDE, serve two pipes.");
        }
    }

    [TestMethod]
    public void AnEntryFollowsItsBridge_FromThePublishThroughAChangeOfTheDocumentToTheWithdrawal()
    {
        var registry = new AgentInstanceRegistry(_folder);

        Assert.AreEqual(0, registry.List().Count, "A folder that does not exist lists nothing.");

        registry.Publish(AgentInstance.OfCurrentProcess("wadtool.aaaaaa", AgentTools.WadToolId, "/wads/first.wad2"));
        registry.Publish(AgentInstance.OfCurrentProcess("tombeditor.bbbbbb", AgentTools.TombEditorId, null));
        registry.Publish(AgentInstance.OfCurrentProcess("wadtool.aaaaaa", AgentTools.WadToolId, "/wads/second.wad2"));

        IReadOnlyList<AgentInstance> listed = registry.List();

        Assert.AreEqual(2, listed.Count, "A second publish of a bridge replaces its entry.");
        Assert.AreEqual("/wads/second.wad2", listed.Single(instance => instance.Bridge == "wadtool.aaaaaa").Document);
        Assert.IsNull(listed.Single(instance => instance.Bridge == "tombeditor.bbbbbb").Document);
        Assert.IsTrue(listed.All(instance => instance.ProcessId == Environment.ProcessId));
        Assert.AreEqual(0, Directory.GetFiles(_folder, "*.tmp").Length, "Nothing is left of the writes aside.");

        registry.Withdraw("wadtool.aaaaaa");
        registry.Withdraw("wadtool.aaaaaa");

        Assert.AreEqual("tombeditor.bbbbbb", registry.List().Single().Bridge);
    }

    [TestMethod]
    public void TheEntryOfAProcessThatEnded_OrOfAnEarlierProcessWithTheSameId_DropsOutAndIsDeleted()
    {
        var registry = new AgentInstanceRegistry(_folder);
        using var current = Process.GetCurrentProcess();
        DateTime started = current.StartTime.ToUniversalTime();

        registry.Publish(new AgentInstance("wadtool.ended1", AgentTools.WadToolId, EndedProcessId, started, null));
        registry.Publish(new AgentInstance("wadtool.reused", AgentTools.WadToolId, current.Id, started.AddHours(-1), null));
        registry.Publish(new AgentInstance("wadtool.living", AgentTools.WadToolId, current.Id, started, null));

        Assert.AreEqual("wadtool.living", registry.List().Single().Bridge);
        CollectionAssert.AreEqual(new[] { "wadtool.living.json" }, Directory.GetFiles(_folder).Select(Path.GetFileName).ToArray());
    }

    [TestMethod]
    public void AFileThatCannotBeRead_OrThatClaimsThePipeOfAnotherBridge_IsNoInstance()
    {
        var registry = new AgentInstanceRegistry(_folder);

        registry.Publish(AgentInstance.OfCurrentProcess("wadtool.honest", AgentTools.WadToolId, null));
        File.Copy(Path.Combine(_folder, "wadtool.honest.json"), Path.Combine(_folder, "soundtool.forged.json"));
        File.WriteAllText(Path.Combine(_folder, "wadtool.broken.json"), "{ not json");

        Assert.AreEqual("wadtool.honest", registry.List().Single().Bridge);
    }

    [TestMethod]
    public void TheTemporaryFileOfAWriteThatNeverFinished_IsDeletedOnceItIsOld_AndAWriteUnderWayIsLeftAlone()
    {
        var registry = new AgentInstanceRegistry(_folder);
        string abandoned = Path.Combine(_folder, "wadtool.crashed.0123456789abcdef.tmp");
        string underWay = Path.Combine(_folder, "wadtool.writing.0123456789abcdef.tmp");

        registry.Publish(AgentInstance.OfCurrentProcess("wadtool.living", AgentTools.WadToolId, null));
        File.WriteAllText(abandoned, "{}");
        File.WriteAllText(underWay, "{}");
        File.SetLastWriteTimeUtc(abandoned, DateTime.UtcNow.AddHours(-1));

        Assert.AreEqual("wadtool.living", registry.List().Single().Bridge);
        Assert.IsFalse(File.Exists(abandoned), "A process that ended in the middle of a write left the file, and nothing else removes it.");
        Assert.IsTrue(File.Exists(underWay), "A bridge that writes now moves its file over its entry in a moment.");
    }
}
