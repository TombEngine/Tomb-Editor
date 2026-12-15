using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Nickelony.Toolkit.Commands;
using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows.Input;
using TestSupport;
using TombLib.Wad;
using TombLib.Workbench.Commands;
using TombLib.Workbench.Wpf.Commands;
using WadTool.Commands;
using WadTool.Tests.Characterization;

namespace WadTool.Tests;

/// <summary>
/// What the shell tests of the earlier main window view model pinned, on the commands of the host: when the commands are available, how the state notices reach the views, and
/// that the views bind to commands that exist.
/// </summary>
[TestClass]
[DoNotParallelize]
public class WadToolShellStateTests
{
    [TestMethod]
    public void EmptyDestinationDisablesSavingAndAllowsNewWad()
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost();
            var commands = host.Provider.GetRequiredService<WadToolCommandBindings>();

            Assert.IsFalse(commands[WadToolCommandIds.FileSave].CanExecute(null));
            Assert.IsFalse(commands[WadToolCommandIds.FileSaveAs].CanExecute(null));
            Assert.IsTrue(commands[WadToolCommandIds.FileNew].CanExecute(null));
            Assert.IsTrue(commands[WadToolCommandIds.ObjectNewMoveable].CanExecute(null), "Create entries stay enabled and report the missing destination themselves.");
        });
    }

    [TestMethod]
    public void LoadedCleanDestinationAllowsCreationButSaveAsWaitsForAChange()
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost();

            // The shell follows the events from the moment that the host exists; a wad that is open and clean before that has not been dirty yet, which is what "loaded" means here.
            host.Tool.DestinationWad = new Wad2 { FileName = "loaded.wad2" };
            host.Tool.ToggleUnsavedChanges(false);

            var commands = host.Provider.GetRequiredService<WadToolCommandBindings>();

            Assert.IsFalse(commands[WadToolCommandIds.FileSave].CanExecute(null));
            Assert.IsFalse(commands[WadToolCommandIds.FileSaveAs].CanExecute(null));
            Assert.IsTrue(commands[WadToolCommandIds.ObjectNewMoveable].CanExecute(null));

            host.Tool.ToggleUnsavedChanges(true);
            Assert.IsTrue(commands[WadToolCommandIds.FileSaveAs].CanExecute(null));

            host.Tool.ToggleUnsavedChanges(false);
            Assert.IsTrue(commands[WadToolCommandIds.FileSaveAs].CanExecute(null));
        });
    }

    [TestMethod]
    public void NewUntitledDestinationAllowsSaveAsImmediately()
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost();
            var commands = host.Provider.GetRequiredService<WadToolCommandBindings>();

            host.Tool.DestinationWad = new Wad2();

            Assert.IsTrue(commands[WadToolCommandIds.FileSaveAs].CanExecute(null));
            Assert.IsTrue(commands[WadToolCommandIds.FileSave].CanExecute(null));
        });
    }

    [TestMethod]
    public void DirtyStateNotifiesTheViewsAndEnablesSavingUntilSaveCompletes()
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost();
            var commands = host.Provider.GetRequiredService<WadToolCommandBindings>();
            int availabilityChanges = 0;

            host.Tool.DestinationWad = new Wad2 { FileName = "loaded.wad2" };
            host.Tool.ToggleUnsavedChanges(false);
            commands[WadToolCommandIds.FileSave].CanExecuteChanged += (_, _) => availabilityChanges++;

            host.Tool.ToggleUnsavedChanges(true);
            Assert.IsTrue(commands[WadToolCommandIds.FileSave].CanExecute(null));

            host.Tool.ToggleUnsavedChanges(false);

            Assert.IsFalse(commands[WadToolCommandIds.FileSave].CanExecute(null));
            Assert.AreEqual(2, availabilityChanges);
        });
    }

    [TestMethod]
    public void ObjectButtonsStayAvailableAndReportProblemsThemselves()
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost();
            var commands = host.Provider.GetRequiredService<WadToolCommandBindings>();

            Assert.IsTrue(commands[WadToolCommandIds.ObjectDelete].CanExecute(null));
            Assert.IsTrue(commands[WadToolCommandIds.ObjectCopyFromSource].CanExecute(null));

            host.Tool.DestinationWad = new Wad2();

            Assert.IsTrue(commands[WadToolCommandIds.ObjectDelete].CanExecute(null));
            Assert.IsTrue(commands[WadToolCommandIds.ObjectCopyFromSource].CanExecute(null));
        });
    }

    [TestMethod]
    public void TheConversionsOfTheMenuAreAvailableWithASelection_AndRunWithTheSelectedObjectsAsTheirArgument()
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost();
            var commands = host.Provider.GetRequiredService<WadToolCommandBindings>();
            var command = commands[WadToolCommandIds.LightingToNormals];
            var runs = new System.Collections.Generic.List<CommandRunCompletedEventArgs>();

            host.Host.CommandRunCompleted += (_, e) => runs.Add(e);
            host.Tool.DestinationWad = WadFixture.Create();
            host.Tool.ToggleUnsavedChanges(false);

            Assert.IsInstanceOfType(command, typeof(SelectionActionCommand));
            Assert.IsFalse(command.CanExecute(null), "Nothing is selected.");

            host.Tool.SetSelectedObjects(WadArea.Destination, [new WadStaticId(5)]);

            Assert.IsTrue(command.CanExecute(null));

            command.Execute(null);
            WaitFor(() => runs.Count > 0);

            Assert.AreEqual(CommandRunOutcome.Completed, runs[0].Result.Outcome, runs[0].Result.Message);
            Assert.AreEqual(1, runs[0].Result.ReadValue<ConversionResult>()?.Changed, "The static 5 was converted, and it is the only object that was selected.");
            Assert.IsTrue(host.Tool.HasUnsavedChanges);
        });
    }

    [TestMethod]
    public void AUserRunOfAConversionShowsTodaysMessages_AndAnAgentRunShowsNone()
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost();
            var messages = new System.Collections.Generic.List<string>();

            _ = host.Provider.GetRequiredService<ConversionResultReporter>();
            host.Tool.EditorEventRaised += editorEvent =>
            {
                if (editorEvent is WadToolClass.MessageEvent message)
                    messages.Add(message.Type + ": " + message.Message);
            };
            host.Tool.DestinationWad = WadFixture.Create();
            host.Tool.SetSelectedObjects(WadArea.Destination, [new WadStaticId(5), new WadStaticId(6)]);

            // A menu runs the command with the selection, through the host, and the reporter shows what it did.
            var command = host.Provider.GetRequiredService<WadToolCommandBindings>()[WadToolCommandIds.LightingToNormals];

            command.Execute(null);
            WaitFor(() => messages.Count > 0);

            CollectionAssert.AreEqual(new[] { "Info: 1 mesh was converted to specified light model." }, messages.ToArray(), "Static 6 had normals already, static 5 had vertex colors.");

            command.Execute(null);
            WaitFor(() => messages.Count > 1);

            Assert.AreEqual("Info: All selected objects already have specified lighting type.\nNothing was done.", messages[1]);

            // An agent runs through a runner of its own: the run changes the wad, and no popup shows it.
            var agent = host.Host.CreateRunner();
            var result = agent.RunAsync(CommandRunRequest.Create(WadToolCommandIds.LightingToVertexColors, new ObjectIdsArguments([new(WadObjectIdArgument.Static, 6)]))).GetAwaiter().GetResult();

            Assert.AreEqual(CommandRunOutcome.Completed, result.Outcome, result.Message);
            Assert.AreEqual(1, result.ReadValue<ConversionResult>()?.Changed);
            Assert.AreEqual(2, messages.Count, "The run of an agent shows no message.");
        });
    }

    [TestMethod]
    public void TheConversionsAreUnavailableWhileTheSelectedObjectIsInTheSourceTree_AndTheViewsAreTold()
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost();
            var tool = host.Tool;
            var command = host.Provider.GetRequiredService<WadToolCommandBindings>()[WadToolCommandIds.UvToTiled];
            int notices = 0;

            command.CanExecuteChanged += (_, _) => notices++;
            tool.DestinationWad = WadFixture.Create();
            tool.SourceWad = WadFixture.CreateSource();

            Assert.IsFalse(command.CanExecute(null), "Nothing is selected.");

            tool.SetSelectedObjects(WadArea.Destination, [new WadMoveableId(35)]);
            tool.MainSelection = new MainSelection { WadArea = WadArea.Destination, Id = new WadMoveableId(35) };

            Assert.IsTrue(command.CanExecute(null));
            Assert.IsTrue(notices > 0, "The selection changed, so the menu reads the availability again.");

            int before = notices;

            // The user clicks an object of the source tree: the destination objects stay selected, but the main selection moves over, and the old menu did nothing then.
            tool.SetSelectedObjects(WadArea.Source, [new WadMoveableId(41)]);
            tool.MainSelection = new MainSelection { WadArea = WadArea.Source, Id = new WadMoveableId(41) };

            Assert.IsFalse(command.CanExecute(null), "A conversion of objects that are not the visible target is a surprise, even though it can be undone.");
            Assert.IsTrue(notices > before, "The menu was told that the main selection moved between the trees.");

            tool.MainSelection = new MainSelection { WadArea = WadArea.Destination, Id = new WadMoveableId(35) };

            Assert.IsTrue(command.CanExecute(null));
        });
    }

    [TestMethod]
    public void AFailedRunThatTheUserStartedShowsOneError_AndAFailedRunOfAnAgentShowsNone()
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost();

            _ = host.Provider.GetRequiredService<CommandFailureReporter>();

            // No destination wad is open, so the removal fails (the ids themselves are fine).
            var request = CommandRunRequest.Create(WadToolCommandIds.ObjectRemove, new RemoveObjectsArguments([new(WadObjectIdArgument.Moveable, 35)]));
            var user = host.Host.RunAsync(request).GetAwaiter().GetResult();

            Assert.AreEqual(CommandRunOutcome.Failed, user.Outcome);
            Assert.AreEqual(1, host.Messages.Errors.Count, "The user is told once.");
            Assert.IsTrue(host.Host.Catalog.TryGetDescriptor(WadToolCommandIds.ObjectRemove, out var descriptor));
            StringAssert.StartsWith(host.Messages.Errors[0], descriptor?.Title + ": ", "The box names the command that failed, then the reason.");
            StringAssert.Contains(host.Messages.Errors[0], "destination wad");

            var agent = host.Host.CreateRunner().RunAsync(request).GetAwaiter().GetResult();

            Assert.AreEqual(CommandRunOutcome.Failed, agent.Outcome);
            Assert.AreEqual(1, host.Messages.Errors.Count, "An agent gets the failed result and no box.");

            // A run with ids that cannot be used is the mistake of the caller, not a failure that the box reports.
            host.Host.RunAsync(CommandRunRequest.Create(WadToolCommandIds.ObjectRemove, new RemoveObjectsArguments([new("sound", 1)]))).GetAwaiter().GetResult();

            Assert.AreEqual(1, host.Messages.Errors.Count);
        });
    }

    [TestMethod]
    public void EveryCommandIdThatTheCodeAndTheXamlNameExistsInTheCatalog()
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost();
            string folder = Path.Combine(XamlLocalizationKeys.FindRepositoryRoot(), "WadTool");
            string[] files = [.. Directory.EnumerateFiles(folder, "*.xaml", SearchOption.AllDirectories).Where(file => !file.Contains(@"\obj\") && !file.Contains(@"\bin\"))];
            string[] ids = [.. files.SelectMany(file => Regex.Matches(File.ReadAllText(file), @"(?:Commands|Shortcuts|Titles)\[([\w.]+)\]").Select(match => match.Groups[1].Value)).Distinct()];

            Assert.IsTrue(ids.Length >= 25, "The XAML of the window names its commands.");

            foreach (string id in ids)
                Assert.IsTrue(host.Host.Catalog.TryGetDescriptor(id, out _), id + " is named in the XAML and is not a command: the item would be disabled for good.");

            // The code of the window names commands too (the context menus, the mouse gestures).
            string code = string.Concat(Directory.EnumerateFiles(folder, "MainWindow*.cs").Select(File.ReadAllText));
            string[] codeIds = [.. Regex.Matches(code, @"WadToolCommandIds\.(\w+)").Select(match => match.Groups[1].Value).Distinct()];

            foreach (string name in codeIds)
            {
                string id = (string)(typeof(WadToolCommandIds).GetField(name)?.GetRawConstantValue() ?? throw new AssertFailedException(name + " is not an id."));

                Assert.IsTrue(host.Host.Catalog.TryGetDescriptor(id, out _), id);
            }
        });
    }

    [TestMethod]
    public void EveryCommandOfTheHostIsACommandThatAViewCanBindTo()
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost();
            var commands = host.Provider.GetRequiredService<WadToolCommandBindings>();

            foreach (var descriptor in host.Host.Catalog.Descriptors)
            {
                ICommand command = commands[descriptor.Id];

                Assert.IsTrue(command is HostCommand or SelectionActionCommand, descriptor.Id + " is not a command of the host.");
                Assert.AreSame(command, commands[descriptor.Id], "One instance for every ask, so a menu and a toolbar share the state.");
            }

            Assert.IsInstanceOfType(commands.Create(WadToolCommandIds.FileOpenDestination, new OpenWadArguments("a.wad2")), typeof(HostCommand));
        });
    }

    // The runs of the host end on the dispatcher; the test lets the dispatcher work until the run has ended.
    private static void WaitFor(Func<bool> condition)
    {
        var deadline = DateTime.UtcNow.AddSeconds(10);

        while (!condition() && DateTime.UtcNow < deadline)
        {
            System.Windows.Threading.Dispatcher.CurrentDispatcher.Invoke(static () => { }, System.Windows.Threading.DispatcherPriority.Background);
            System.Threading.Thread.Sleep(5);
        }

        Assert.IsTrue(condition(), "The run did not end.");
    }
}
