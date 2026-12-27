using System.IO;
using TombLib.Workbench.AgentBridge;
using TombLib.Workbench.AgentBridge.Instances;

namespace TombLib.Workbench.Tests.AgentBridge.Instances;

/// <summary>
/// Finding the running tool that has a file open: only the asked tool and the asked file count, and a wait ends with the instance that opens the file or at its limit.
/// </summary>
[TestClass]
public class AgentInstanceLookupTests
{
    private const string Tool = "tombeditor";

    private string _folder = string.Empty;
    private AgentInstanceRegistry _registry = null!;

    [TestInitialize]
    public void CreateFolder()
    {
        _folder = Path.Combine(Path.GetTempPath(), "agent-lookup-" + Guid.NewGuid().ToString("N"));
        _registry = new AgentInstanceRegistry(_folder);
    }

    [TestCleanup]
    public void DeleteFolder()
    {
        if (Directory.Exists(_folder))
            Directory.Delete(_folder, recursive: true);
    }

    private string Level(string name)
        => Path.Combine(_folder, name);

    private AgentInstanceLookup CreateLookup()
        => new(_registry, static tool => tool == Tool ? AgentSwitchState.On : AgentSwitchState.Off, TimeProvider.System);

    [TestMethod]
    public void OnlyTheAskedToolWithTheAskedFileIsFound()
    {
        AgentInstanceLookup lookup = CreateLookup();

        Assert.IsNull(lookup.Find(Tool, Level("a.prj2")), "No tool runs.");

        _registry.Publish(AgentInstance.OfCurrentProcess("tombide-projects.1", "tombide-projects", Level("a.prj2")));
        _registry.Publish(AgentInstance.OfCurrentProcess("tombeditor.1", Tool, null));
        _registry.Publish(AgentInstance.OfCurrentProcess("tombeditor.2", Tool, Level("b.prj2")));

        Assert.IsNull(lookup.Find(Tool, Level("a.prj2")));
        Assert.AreEqual("tombeditor.2", lookup.Find(Tool, Path.Combine(_folder, "sub", "..", "b.prj2"))?.Bridge, "Another spelling of the path is the same file.");
        Assert.AreEqual(AgentSwitchState.On, lookup.ReadSwitch(Tool));
    }

    [TestMethod]
    public async Task AWaitEndsWithTheInstanceThatOpensTheFile_OrAtItsLimit_OrWithItsToken()
    {
        AgentInstanceLookup lookup = CreateLookup();

        Assert.IsNull(await lookup.WaitAsync(Tool, Level("a.prj2"), TimeSpan.Zero, CancellationToken.None));

        Task<AgentInstance?> waiting = lookup.WaitAsync(Tool, Level("a.prj2"), TimeSpan.FromSeconds(30), CancellationToken.None);

        _registry.Publish(AgentInstance.OfCurrentProcess("tombeditor.3", Tool, Level("a.prj2")));

        Assert.AreEqual("tombeditor.3", (await waiting)?.Bridge);

        using var canceled = new CancellationTokenSource(TimeSpan.FromMilliseconds(50));

        await Assert.ThrowsExceptionAsync<TaskCanceledException>(() => lookup.WaitAsync(Tool, Level("c.prj2"), TimeSpan.FromSeconds(30), canceled.Token));
    }
}
