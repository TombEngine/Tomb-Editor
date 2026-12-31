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
using TombLib.Workbench.Wpf.Commands;
using WadTool.Commands;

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
            host.Wads.Destination = new Wad2 { FileName = "loaded.wad2" };
            host.Wads.MarkSaved();

            var commands = host.Provider.GetRequiredService<WadToolCommandBindings>();

            Assert.IsFalse(commands[WadToolCommandIds.FileSave].CanExecute(null));
            Assert.IsFalse(commands[WadToolCommandIds.FileSaveAs].CanExecute(null));
            Assert.IsTrue(commands[WadToolCommandIds.ObjectNewMoveable].CanExecute(null));

            host.Wads.MarkUnsaved();
            Assert.IsTrue(commands[WadToolCommandIds.FileSaveAs].CanExecute(null));

            host.Wads.MarkSaved();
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

            host.Wads.Destination = new Wad2();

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

            host.Wads.Destination = new Wad2 { FileName = "loaded.wad2" };
            host.Wads.MarkSaved();
            commands[WadToolCommandIds.FileSave].CanExecuteChanged += (_, _) => availabilityChanges++;

            host.Wads.MarkUnsaved();
            Assert.IsTrue(commands[WadToolCommandIds.FileSave].CanExecute(null));

            host.Wads.MarkSaved();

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

            host.Wads.Destination = new Wad2();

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
            host.Wads.Destination = WadFixture.Create();
            host.Wads.MarkSaved();

            Assert.IsInstanceOfType(command, typeof(SelectionActionCommand));
            Assert.IsFalse(command.CanExecute(null), "Nothing is selected.");

            host.SelectInTree(WadArea.Destination, [new WadStaticId(5)]);

            Assert.IsTrue(command.CanExecute(null));

            command.Execute(null);
            WaitFor(() => runs.Count > 0);

            Assert.AreEqual(CommandRunOutcome.Completed, runs[0].Result.Outcome, runs[0].Result.Message);
            Assert.AreEqual(1, runs[0].Result.ReadValue<ConversionResult>()?.Changed, "The static 5 was converted, and it is the only object that was selected.");
            Assert.IsTrue(host.Wads.HasUnsavedChanges);
        });
    }

    [TestMethod]
    public void ARunOfAConversionShowsTodaysMessages()
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost();
            var messages = new System.Collections.Generic.List<string>();

            _ = host.Provider.GetRequiredService<ConversionResultReporter>();
            host.Notifications.Posted += notification => messages.Add(notification.Type + ": " + notification.Text);
            host.Wads.Destination = WadFixture.Create();
            host.SelectInTree(WadArea.Destination, [new WadStaticId(5), new WadStaticId(6)]);

            // A menu runs the command with the selection, through the host, and the reporter shows what it did.
            var command = host.Provider.GetRequiredService<WadToolCommandBindings>()[WadToolCommandIds.LightingToNormals];

            command.Execute(null);
            WaitFor(() => messages.Count > 0);

            CollectionAssert.AreEqual(new[] { "Info: 1 mesh was converted to specified light model." }, messages.ToArray(), "Static 6 had normals already, static 5 had vertex colors.");

            command.Execute(null);
            WaitFor(() => messages.Count > 1);

            Assert.AreEqual("Info: All selected objects already have specified lighting type.\nNothing was done.", messages[1]);
        });
    }

    [TestMethod]
    public void TheConversionsAreUnavailableWhileTheSelectedObjectIsInTheSourceTree_AndTheViewsAreTold()
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost();
            var command = host.Provider.GetRequiredService<WadToolCommandBindings>()[WadToolCommandIds.UvToTiled];
            int notices = 0;

            command.CanExecuteChanged += (_, _) => notices++;
            host.Wads.Destination = WadFixture.Create();
            host.Wads.Source = WadFixture.CreateSource();

            Assert.IsFalse(command.CanExecute(null), "Nothing is selected.");

            host.SelectInTree(WadArea.Destination, [new WadMoveableId(35)]);
            host.Workspace.MainSelection = new MainSelection { WadArea = WadArea.Destination, Id = new WadMoveableId(35) };

            Assert.IsTrue(command.CanExecute(null));
            Assert.IsTrue(notices > 0, "The selection changed, so the menu reads the availability again.");

            int before = notices;

            // The user clicks an object of the source tree: the destination objects stay selected, but the main selection moves over, and the old menu did nothing then.
            host.SelectInTree(WadArea.Source, [new WadMoveableId(41)]);
            host.Workspace.MainSelection = new MainSelection { WadArea = WadArea.Source, Id = new WadMoveableId(41) };

            Assert.IsFalse(command.CanExecute(null), "A conversion of objects that are not the visible target is a surprise, even though it can be undone.");
            Assert.IsTrue(notices > before, "The menu was told that the main selection moved between the trees.");

            host.Workspace.MainSelection = new MainSelection { WadArea = WadArea.Destination, Id = new WadMoveableId(35) };

            Assert.IsTrue(command.CanExecute(null));
        });
    }

    [TestMethod]
    public void AFailedRunShowsOneError_AndARunWithIdsThatCannotBeUsedShowsNone()
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost();
            var wad = WadFixture.Create();

            _ = host.Provider.GetRequiredService<CommandFailureReporter>();

            // A polygon without a texture cannot be converted, so the run fails (the ids themselves are fine).
            var broken = wad.Statics[new WadStaticId(6)].Mesh;
            var polygon = broken.Polys[0];

            polygon.Texture.Texture = null!;
            broken.Polys[0] = polygon;
            host.Wads.Destination = wad;

            var failed = WadToolCommandTests.Run(host, WadToolCommandIds.UvToUvMapped, new ObjectIdsArguments([new(WadObjectIdArgument.Static, 6)]));

            Assert.AreEqual(CommandRunOutcome.Failed, failed.Outcome);
            Assert.AreEqual(1, host.Messages.Errors.Count, "The user is told once.");
            Assert.IsTrue(host.Host.Catalog.TryGetDescriptor(WadToolCommandIds.UvToUvMapped, out var descriptor));
            StringAssert.StartsWith(host.Messages.Errors[0], descriptor?.Title + ": ", "The box names the command that failed, then the reason.");

            // A run with ids that cannot be used is the mistake of the caller, not a failure that the box reports.
            var refused = WadToolCommandTests.Run(host, WadToolCommandIds.UvToUvMapped, new ObjectIdsArguments([new("sound", 1)]));

            Assert.AreEqual(CommandRunOutcome.InvalidArguments, refused.Outcome);
            Assert.AreEqual(1, host.Messages.Errors.Count);
        });
    }

    [TestMethod]
    public void EveryCommandIdThatTheCodeAndTheXamlNameExistsInTheCatalog()
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost();
            string folder = Path.Combine(RepositoryLocator.FindRoot(), "WadTool");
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
