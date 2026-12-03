using Nickelony.Toolkit.Commands;
using TombLib.Workbench.Commands;

namespace TombLib.Workbench.Tests.Commands;

[TestClass]
public class FocusDispatchedCommandTests
{
    [TestMethod]
    public async Task TheCommandRunsTheHandlerOfTheFocusContext()
    {
        using var host = new CommandHost();
        string? focus = "editor";
        var ran = new List<string>();
        var rename = new FocusDispatchedCommand("edit.rename", () => focus, host);

        host.Register("test", [rename.CreateDescriptor()]);

        using IDisposable editor = rename.Add("editor", () => Record(ran, "editor"));
        using IDisposable explorer = rename.Add("explorer", () => Record(ran, "explorer"));

        Assert.IsTrue(host.CanRun("edit.rename"));
        Assert.AreEqual(CommandRunOutcome.Completed, (await host.RunAsync(new CommandRunRequest("edit.rename"))).Outcome);

        focus = "explorer";

        await host.RunAsync(new CommandRunRequest("edit.rename"));

        CollectionAssert.AreEqual(new[] { "editor", "explorer" }, ran);
    }

    [TestMethod]
    public void TheCommandIsUnavailableWhereNoHandlerServesTheFocusSoTheKeyFallsThrough()
    {
        using var host = new CommandHost();
        string? focus = "tree";
        var rename = new FocusDispatchedCommand("edit.rename", () => focus, host, noHandlerReason: "Nicht hier.");

        host.Register("test", [rename.CreateDescriptor()]);

        using IDisposable editor = rename.Add("editor", () => Task.CompletedTask);

        Assert.IsFalse(host.CanRun("edit.rename"), "The control that has the focus keeps the key.");

        focus = null;

        Assert.IsFalse(host.CanRun("edit.rename"));

        focus = "editor";

        Assert.IsTrue(host.CanRun("edit.rename"));
    }

    [TestMethod]
    public void AHandlerCanBeUnavailableForItsOwnReasonAndIsRemovedWithItsHandle()
    {
        using var host = new CommandHost();
        var rename = new FocusDispatchedCommand("edit.rename", () => "editor", host);
        var changes = new List<string?>();

        host.Runner.CommandStateChanged += (_, e) => changes.Add(e.CommandId);
        host.Register("test", [rename.CreateDescriptor()]);

        bool readOnly = true;
        IDisposable handle = rename.Add("editor", () => Task.CompletedTask, () => readOnly ? "The document is read-only." : null);

        Assert.IsFalse(host.CanRun("edit.rename"));

        readOnly = false;

        Assert.IsTrue(host.CanRun("edit.rename"));
        CollectionAssert.Contains(changes, "edit.rename", "Adding a handler tells the surfaces to read the availability again.");

        changes.Clear();
        handle.Dispose();
        handle.Dispose();

        Assert.IsFalse(host.CanRun("edit.rename"), "A project that closed takes its handler with it.");
        Assert.AreEqual(1, changes.Count);
    }

    [TestMethod]
    public void AContextHasOneHandler()
    {
        var rename = new FocusDispatchedCommand("edit.rename", () => "editor");

        using IDisposable first = rename.Add("editor", () => Task.CompletedTask);

        Assert.ThrowsException<ArgumentException>(() => rename.Add("editor", () => Task.CompletedTask));
    }

    private static Task Record(List<string> ran, string name)
    {
        ran.Add(name);

        return Task.CompletedTask;
    }
}
