using Nickelony.Toolkit.Commands;
using TombLib.Workbench.Commands;
using TombLib.Workbench.Tests.Infrastructure;
using TombLib.Workbench.Wpf.Commands;

namespace TombLib.Workbench.Tests.Commands;

[TestClass]
public class HostCommandTests
{
    private sealed record OpenArguments(string? Path = null);

    [TestMethod]
    public void Execute_RunsTheCommandThroughTheHost()
    {
        using var kit = new HostCommandKit();

        kit.Commands["file.save"].Execute(null);

        Assert.AreEqual(1, kit.Runs);
        Assert.AreEqual(1, kit.Completed.Count, "The run is in the history of the host, which is where an undo group opens.");
        Assert.AreEqual("file.save", kit.Completed[0].Request.CommandId);
    }

    [TestMethod]
    public void CanExecute_FollowsTheAvailabilityOfTheCommand()
    {
        using var kit = new HostCommandKit();

        kit.CanSave = false;

        Assert.IsFalse(kit.Commands["file.save"].CanExecute(null));
        Assert.IsFalse(kit.Commands["no.such.command"].CanExecute(null), "A command that no contributor registered is never executable.");

        kit.CanSave = true;

        Assert.IsTrue(kit.Commands["file.save"].CanExecute(null));
    }

    [TestMethod]
    public void CanExecuteChanged_IsRaisedForTheStateNoticeOfThisCommandOrOfAnyCommand()
    {
        using var kit = new HostCommandKit();
        var command = kit.Commands["file.save"];
        int raised = 0;

        void Handler(object? sender, EventArgs e) => raised++;

        command.CanExecuteChanged += Handler;

        kit.Host.RaiseCommandStateChanged("file.save");
        kit.Host.RaiseCommandStateChanged();
        kit.Host.RaiseCommandStateChanged("file.open");

        Assert.AreEqual(2, raised, "The notice of another command does not concern this one.");

        command.CanExecuteChanged -= Handler;
        kit.Host.RaiseCommandStateChanged();

        Assert.AreEqual(2, raised, "A removed handler is not called.");
    }

    [TestMethod]
    public void Get_AnswersTheSameInstanceForAnId()
    {
        using var kit = new HostCommandKit();

        Assert.AreSame(kit.Commands["file.save"], kit.Commands.Get("file.save"));
        Assert.AreNotSame(kit.Commands["file.save"], kit.Commands["file.open"]);
    }

    [TestMethod]
    public void Create_RunsTheCommandWithItsFixedArgumentsWhateverTheParameterIs()
    {
        using var kit = new HostCommandKit();
        var command = kit.Commands.Create("file.open.path", new OpenArguments(@"C:\sounds\one.xml"));

        Assert.IsTrue(command.CanExecute("ignored"), "The availability check applies only to a run without arguments.");

        command.Execute("ignored");

        Assert.AreEqual(@"C:\sounds\one.xml", kit.OpenedPaths.Single());
    }

    [TestMethod]
    public void ACommandThatNothingListensToIsNotKeptAliveByTheHost()
    {
        using var kit = new HostCommandKit();
        WeakReference weak = CreateListenedCommandAndDropIt(kit);

        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();

        Assert.IsFalse(weak.IsAlive, "The host holds a command only while something listens to it, so a menu item that was removed lets it go.");
    }

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    private static WeakReference CreateListenedCommandAndDropIt(HostCommandKit kit)
    {
        var command = new HostCommand(kit.Host, "file.save");
        EventHandler handler = (_, _) => { };

        command.CanExecuteChanged += handler;
        command.CanExecuteChanged -= handler;

        return new WeakReference(command);
    }

    private sealed class HostCommandKit : IDisposable
    {
        public HostCommandKit()
        {
            Host = new CommandHost(new CommandHostOptions { Dispatcher = InlineUiDispatcher.Instance });
            Commands = new HostCommands(Host);

            Host.CommandRunCompleted += (_, e) => Completed.Add(e);
            Host.Register(
                "test",
                [
                    CommandDescriptor.CreateWithoutResult("file.save", CommandKind.Action, (_, _) =>
                    {
                        Runs++;

                        return Task.CompletedTask;
                    }).WithAvailability(() => CanSave ? null : "Nothing to save."),
                    CommandDescriptor.CreateWithoutResult("file.open", CommandKind.Action, (_, _) => Task.CompletedTask),
                    CommandDescriptor.Create<OpenArguments, int>("file.open.path", CommandKind.Action, (arguments, _, _) =>
                    {
                        OpenedPaths.Add(arguments.Path ?? string.Empty);

                        return Task.FromResult(0);
                    })
                ]);
        }

        public CommandHost Host { get; }

        public HostCommands Commands { get; }

        public bool CanSave { get; set; } = true;

        public int Runs { get; private set; }

        public List<CommandRunCompletedEventArgs> Completed { get; } = [];

        public List<string> OpenedPaths { get; } = [];

        public void Dispose()
            => Host.Dispose();
    }
}
