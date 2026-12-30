#nullable enable

using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Nickelony.Toolkit.Commands;
using Nickelony.Toolkit.Undo;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using TestSupport;
using TombLib.Extensions;
using TombLib.Extensions.Hosting;
using TombLib.Extensions.Wpf;
using TombLib.Utils;
using TombLib.Wad;
using TombLib.Workbench.Commands;
using TombLib.Workbench.Keys;
using TombLib.Workbench.Wpf.Extensions;
using TombLib.Workbench.Wpf.Extensions.Panels;
using TombLib.WPF.Dialogs;
using TombLib.WPF.Services;
using WadTool.Commands;
using WadTool.Composition;
using WadTool.Extensions;
using WadTool.Features.Dialogs;
using WadTool.Features.Dialogs.Options;
using WadTool.Notifications;
using WadTool.Operations;
using WadTool.Sessions;
using WadTool.Settings;
using WadTool.Tests.Characterization;
using WadTool.Tests.Infrastructure;

namespace WadTool.Tests;

/// <summary>
/// The extensions in WadTool: their commands in the main window, their messages, and their page in the options.
/// </summary>
[TestClass]
[DoNotParallelize]
public class WadToolExtensionTests
{
    private const string OneCommand = """
        public sealed class Entry(IExtensionMessages messages, IProgram program) : IExtension
        {
            public void Register(IExtensionRegistration registration)
            {
                registration.Add(new SwitchOption("Loud", "Say it loudly"));
                registration.Add(new ExtensionCommand("Run", "Say hello", _ => { messages.Show("Hello from " + program.Name, MessageKind.Warning); return Task.CompletedTask; })
                {
                    DefaultKey = "Ctrl+Alt+R",
                    MenuPath = ["Greetings"]
                });
                registration.Add(new ExtensionCommand("Save", "Save too", _ => Task.CompletedTask) { DefaultKey = "Ctrl+S" });
                registration.Add(new ExtensionCommand("Letter", "Letter", _ => Task.CompletedTask) { DefaultKey = "Shift+K" });
                registration.Add(new ExtensionCommand("Function", "Function", _ => Task.CompletedTask) { DefaultKey = "Shift+F11" });
            }
        }
        """;

    [TestMethod]
    [Timeout(60000)]
    public void AFileCommandOfWadTool_TellsAnExtensionHowItEnded()
        => StaUiThread.Run(static () =>
        {
            using var folder = new ExtensionFolder();
            using var host = new WadToolTestHost();
            string file = Path.Combine(folder.Path, "saved.wad2");
            string broken = Path.Combine(folder.Path, "broken.wad2");
            var commands = host.Provider.GetRequiredService<IProgramCommands>();

            host.Provider.GetRequiredService<ExtensionProgram>().AnnounceReady();
            File.WriteAllText(broken, "This is no wad.");
            host.Wads.Destination = WadFixture.Create();

            Assert.AreEqual(CommandOutcomeKind.Cancelled, Run(WadToolCommandIds.FileSaveAs).Kind);

            host.Dialogs.SavePath = Path.Combine(folder.Path, "missing", "saved.wad2");
            AssertHasReason(CommandOutcomeKind.Failed, Run(WadToolCommandIds.FileSaveAs));

            host.Dialogs.SavePath = file;
            Assert.AreEqual(CommandOutcomeKind.Done, Run(WadToolCommandIds.FileSaveAs).Kind);
            Assert.IsTrue(File.Exists(file));

            Assert.AreEqual(CommandOutcomeKind.Cancelled, Run(WadToolCommandIds.FileOpenDestination).Kind);
            AssertHasReason(CommandOutcomeKind.Failed, Open(broken));
            Assert.AreEqual(file, host.Wads.Destination.FileName);

            int calls = host.Dialogs.Calls;

            Assert.AreEqual(CommandOutcomeKind.Done, Open(file).Kind);
            Assert.AreEqual(calls, host.Dialogs.Calls, "A command with its value asks nothing.");
            CollectionAssert.AreEqual(
                new[] { "file.openDestination path", "file.openSource path", "reference.load path" },
                commands.GetAll().Where(static command => command.Values.Count > 0).Select(static command => command.Id + " " + command.Values.Single().Name).Order().ToArray());

            CommandOutcome Open(string path)
                => Run(WadToolCommandIds.FileOpenDestination, new Dictionary<string, object> { ["path"] = path });

            CommandOutcome Run(string id, IReadOnlyDictionary<string, object>? values = null)
            {
                Task<CommandOutcome> run = commands.RunAsync(id, values);

                while (!run.IsCompleted)
                    Dispatcher.CurrentDispatcher.Invoke(static () => { }, DispatcherPriority.ApplicationIdle);

                return run.Result;
            }

            static void AssertHasReason(CommandOutcomeKind kind, CommandOutcome outcome)
            {
                Assert.AreEqual(kind, outcome.Kind, outcome.Reason);
                Assert.IsFalse(string.IsNullOrEmpty(outcome.Reason));
            }
        });

    [TestMethod]
    [Timeout(60000)]
    public void AnExtensionForBothEditors_HasItsCommandsInTheMenuAndUnderFreeKeys()
        => StaUiThread.Run(static () =>
        {
            using var folder = new ExtensionFolder();
            using WadToolTestHost host = Create(folder, folder.AddForBothEditors("Both", SuiteUserData.WadTool, OneCommand));
            var shown = new List<string>();

            host.Provider.GetRequiredService<NotificationService>().Posted += message => shown.Add($"{message.Type}: {message.Text}");

            MenuItem menu = host.Provider.GetRequiredService<MainWindow>().extensionsMenu;
            MenuItem[] items = [.. menu.Items.Cast<MenuItem>()];

            Assert.AreEqual(Visibility.Visible, menu.Visibility);
            Assert.AreEqual("Greetings, Save too, Letter, Function", string.Join(", ", items.Select(static item => item.Header)));

            ((MenuItem)items[0].Items[0]!).Command.Execute(null);
            Assert.AreEqual("Warning: Both: Hello from WadTool", string.Join("\n", shown));

            WorkbenchKeyBinding[] keys = [.. host.Provider.GetServices<IKeyBindingContributor>().SelectMany(static contributor => contributor.CreateKeyBindings(Nickelony.Toolkit.KeyBindings.PrimaryModifierProfile.Windows))];

            Assert.AreEqual(1, Count("Run"));
            Assert.AreEqual(0, Count("Save"), "WadTool saves with that key.");
            Assert.AreEqual(0, Count("Letter"), "The user types it into the search box.");
            Assert.AreEqual(1, Count("Function"));

            int Count(string command)
                => keys.Single(key => key.CommandId == "extension.test.both." + command.ToLowerInvariant()).DefaultBindings.Count;
        });

    [TestMethod]
    [Timeout(60000)]
    public void ACommandWithValues_AsksForThemInAWindowThatRemembersThem()
        => StaUiThread.Run(static () =>
        {
            const string Code = """
                public sealed class Entry(IExtensionMessages messages) : IExtension
                {
                    private static readonly NumberOption s_steps = new("steps", "Steps", 4, 1, 9) { Unit = "steps" };
                    private static readonly ChoiceOption s_side = new("side", "Side", "a", [new("a", "Left"), new("b", "Right")]);

                    public void Register(IExtensionRegistration registration)
                        => registration.Add(new ExtensionCommand("Build", "Build stairs", run => { messages.Show($"{run.Get(s_steps)} {run.Get(s_side)}"); return Task.CompletedTask; })
                        {
                            Values = [s_steps, s_side, new SwitchOption("mirrored", "Mirrored"), new FileOption("file", "File", FileOptionKind.FileToSave)]
                        });
                }
                """;

            using var folder = new ExtensionFolder();
            using WadToolTestHost host = Create(folder, folder.AddForBothEditors("Both", SuiteUserData.WadTool, Code));
            var shown = new List<string>();

            host.Provider.GetRequiredService<NotificationService>().Posted += message => shown.Add(message.Text);

            MenuItem item = host.Provider.GetRequiredService<MainWindow>().extensionsMenu.Items.Cast<MenuItem>().Single();

            Answer(dialog =>
            {
                Assert.AreEqual("Build stairs", dialog.Title);
                Assert.AreEqual(4, dialog.Rows.Count);
                dialog.Rows[0].Value = 7.0;
                dialog.Rows[1].Value = "b";
                dialog.ConfirmCommand.Execute(null);
            });
            Answer(static dialog =>
            {
                Assert.AreEqual(7.0, dialog.Rows[0].Value, "The window begins with the values of the last run.");
                dialog.CancelCommand.Execute(null);
            });

            Assert.AreEqual("Both: 7 b", string.Join("\n", shown), "The cancelled run does nothing.");
            Assert.AreEqual(0, host.Messages.Errors.Count);

            void Answer(Action<CommandValuesViewModel> answer)
            {
                using var dialog = new DialogAnswer<CommandValuesViewModel>(answer);

                item.Command.Execute(null);
                Assert.IsTrue(dialog.WasAsked);
            }
        });

    [TestMethod]
    [Timeout(60000)]
    public void ALongCommand_ShowsHowFarItIsInAWindowThatCanCancelIt()
        => StaUiThread.Run(static () =>
        {
            const string Code = """
                public sealed class Entry(IExtensionMessages messages) : IExtension
                {
                    public void Register(IExtensionRegistration registration)
                        => registration.Add(new ExtensionCommand("Long", "Render all", async run =>
                        {
                            run.Progress.Report(new CommandProgress("Room 1", 0.25));
                            run.Progress.Report(new CommandProgress("Room 2", 0.5));

                            try
                            {
                                await Task.Delay(-1, run.CancellationToken);
                            }
                            finally
                            {
                                messages.Show("Stopped");
                            }
                        }));
                }
                """;

            using var folder = new ExtensionFolder();
            using WadToolTestHost host = Create(folder, folder.AddForBothEditors("Both", SuiteUserData.WadTool, Code));
            var dialogs = host.Provider.GetRequiredService<DialogHost>();
            var shown = new List<string>();

            // The program has the context of its dispatcher, in place of the one of the test host.
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());

            host.Provider.GetRequiredService<NotificationService>().Posted += message => shown.Add(message.Text);
            host.Provider.GetRequiredService<MainWindow>().extensionsMenu.Items.Cast<MenuItem>().Single().Command.Execute(null);
            Pump();

            CommandProgressViewModel window = dialogs.FindTool<CommandProgressViewModel>()!;

            Assert.AreEqual(("Render all", "Room 2", 0.5, false), (window.Title, window.Text, window.Share, window.IsShareUnknown));

            window.CancelCommand.Execute(null);
            Pump();
            Assert.IsNull(dialogs.FindTool<CommandProgressViewModel>());
            Assert.AreEqual("Both: Stopped", string.Join("\n", shown));
            Assert.AreEqual(string.Empty, string.Join("\n", host.Messages.Errors));

            static void Pump()
            {
                for (int i = 0; i < 3; i++)
                    Dispatcher.CurrentDispatcher.Invoke(static () => { }, DispatcherPriority.ApplicationIdle);
            }
        });

    [TestMethod]
    [Timeout(60000)]
    public void AnExtensionReadsTheOpenWad_AndHearsOfASaveWhenItIsDone()
        => StaUiThread.Run(static () =>
        {
            const string Code = """
                public sealed class Entry : IExtension
                {
                    public Entry(WadTool.Extensions.IOpenWads wads, IExtensionMessages messages)
                    {
                        wads.Opened += notice => ShowAsync("Opened", notice.Place);
                        wads.Saved += notice => ShowAsync("Saved", notice.Place);

                        async Task ShowAsync(string what, WadTool.Extensions.WadPlace place)
                        {
                            WadTool.Extensions.OpenWad wad = await wads.ReadAsync(place);
                            messages.Show($"{what} {System.IO.Path.GetFileName(wad.FileName)} {wad.Objects.Count} {wad.HasUnsavedChanges}");
                        }
                    }

                    public void Register(IExtensionRegistration registration)
                    { }
                }
                """;

            using var folder = new ExtensionFolder();
            using WadToolTestHost host = Create(folder, folder.AddForBothEditors("Both", SuiteUserData.WadTool, Code, typeof(IOpenWads).Assembly.Location));
            var shown = new List<string>();
            var wad = new Wad2();

            wad.Statics.Add(new WadStaticId(5), new WadStatic(new WadStaticId(5)));
            host.Provider.GetRequiredService<NotificationService>().Posted += message => shown.Add(message.Text);

            WadFileService files = host.Provider.GetRequiredService<WadFileService>();

            files.Replace(WadArea.Destination, wad);
            WaitForNotices();
            files.Write(wad, Path.Combine(folder.Path, "Objects.wad2"));
            WaitForNotices();

            Assert.AreEqual("Both: Opened  1 True\nBoth: Opened Objects.wad2 1 False\nBoth: Saved Objects.wad2 1 False", string.Join("\n", shown));

            static void WaitForNotices()
                => Dispatcher.CurrentDispatcher.Invoke(static () => { }, DispatcherPriority.ApplicationIdle);
        });

    [TestMethod]
    [Timeout(60000)]
    public void ACommandThatChangesTheWad_IsOneStepWithItsTitle()
        => StaUiThread.Run(static () =>
        {
            const string Code = """
                using WadTool.Extensions;

                public sealed class Entry(IWadEdits edits, IOpenWads wads) : IExtension
                {
                    public void Register(IExtensionRegistration registration)
                        => registration.Add(new ExtensionCommand("Clear", "Clear the wad", async _ =>
                        {
                            foreach (WadObject wadObject in (await wads.ReadAsync(WadPlace.Destination)).Objects)
                                await edits.ApplyAsync(new WadEdit("Delete one", [new DeleteObject(wadObject.Slot)]));
                        }));
                }
                """;

            using var folder = new ExtensionFolder();
            using WadToolTestHost host = Create(folder, folder.AddForBothEditors("Both", SuiteUserData.WadTool, Code, typeof(IOpenWads).Assembly.Location));

            host.Wads.Destination = WadFixture.Create();
            host.Provider.GetRequiredService<MainWindow>().extensionsMenu.Items.Cast<MenuItem>().Single().Command.Execute(null);

            Assert.AreEqual(0, host.Wads.Destination.Moveables.Count + host.Wads.Destination.Statics.Count + host.Wads.Destination.SpriteSequences.Count);
            Assert.AreEqual("Clear the wad", string.Join(", ", host.History.UndoDescriptions));
        });

    [TestMethod]
    [Timeout(60000)]
    public void WorkFromTheBackgroundForAnOldStateOfTheWad_ChangesNothing()
        => StaUiThread.Run(static () =>
        {
            const string Code = """
                using WadTool.Extensions;

                public sealed class Entry(IWadEdits edits, IOpenWads wads) : IExtension
                {
                    public void Register(IExtensionRegistration registration)
                        => registration.Add(new ExtensionCommand("Clear", "Clear the wad", run => Task.Run(async () =>
                        {
                            OpenWad wad = await wads.ReadAsync(WadPlace.Destination, run.CancellationToken);

                            // The user does something meanwhile.
                            while (wads.GetRevision(WadPlace.Destination) == wad.Revision)
                                await Task.Delay(5, run.CancellationToken);

                            WadEditOutcome late = await edits.ApplyAsync(new WadEdit("Clear", [new DeleteObject(wad.Objects[0].Slot)]) { ExpectedRevision = wad.Revision });

                            wad = await wads.ReadAsync(WadPlace.Destination);

                            WadEditOutcome again = await edits.ApplyAsync(new WadEdit("Clear", [new DeleteObject(wad.Objects[0].Slot)]) { ExpectedRevision = wad.Revision });

                            run.Answer = late.Refusal + " " + again.Kind;
                        })));
                }
                """;

            using var folder = new ExtensionFolder();
            using WadToolTestHost host = Create(folder, folder.AddForBothEditors("Both", SuiteUserData.WadTool, Code, typeof(IOpenWads).Assembly.Location));

            host.Wads.Destination = WadFixture.Create();
            host.Provider.GetRequiredService<ExtensionProgram>().AnnounceReady();

            int objects = host.Wads.Destination.Moveables.Count;
            Task<CommandOutcome> run = host.Provider.GetRequiredService<IProgramCommands>().RunAsync("extension.test.both.clear");
            var watch = Stopwatch.StartNew();

            // The work in the background needs this thread to read the wad.
            while (watch.ElapsedMilliseconds < 200)
                Dispatcher.CurrentDispatcher.Invoke(static () => { }, DispatcherPriority.ApplicationIdle);

            Assert.IsFalse(run.IsCompleted);
            host.RemoveObjects(new WadStaticId(6));

            while (!run.IsCompleted)
                Dispatcher.CurrentDispatcher.Invoke(static () => { }, DispatcherPriority.ApplicationIdle);

            Assert.AreEqual("Changed Done", run.Result.Answer, run.Result.Reason);
            Assert.AreEqual(objects - 1, host.Wads.Destination.Moveables.Count);
        });

    [TestMethod]
    [Timeout(60000)]
    public void ACommandThatWorksWithAnotherExtension_LeavesStepsWithTheTitlesOfTheCommands()
        => StaUiThread.Run(static () =>
        {
            using var folder = new ExtensionFolder();
            string program = typeof(IOpenWads).Assembly.Location;
            string library = Path.Combine(folder.Path, "Sorter.Shared.dll");

            ExtensionFolder.Compile(library, "public interface ISorter { System.Threading.Tasks.Task SortAsync(); }");

            string sorter = folder.AddForBothEditors("Sorter", SuiteUserData.WadTool, """
                using WadTool.Extensions;

                public sealed class Entry(IWadEdits edits) : IExtension, ISorter
                {
                    public Task SortAsync() => edits.ApplyAsync(new WadEdit("Sort", [new MoveObject(new WadSlot(WadObjectKind.Static, 5), new WadSlot(WadObjectKind.Static, 40))]));

                    public void Register(IExtensionRegistration registration)
                    {
                        registration.Share<ISorter>(this);
                        registration.Add(new ExtensionCommand("Clean", "Clean the wad...", _ => edits.ApplyAsync(new WadEdit("Clean", [new DeleteObject(new WadSlot(WadObjectKind.Static, 6))]))));
                    }
                }
                """, program, library);
            string user = folder.AddForBothEditors("User", SuiteUserData.WadTool, """
                using WadTool.Extensions;

                public sealed class Entry(IWadEdits edits, ISorter sorter, IProgramCommands commands) : IExtension
                {
                    public void Register(IExtensionRegistration registration)
                        => registration.Add(new ExtensionCommand("Prepare", "Prepare the wad", async _ =>
                        {
                            await edits.ApplyAsync(new WadEdit("Light", [new SetLighting(new WadSlot(WadObjectKind.Static, 5), WadLighting.Normals)]));
                            await sorter.SortAsync();
                            await commands.RunAsync("extension.test.sorter.clean");
                            await edits.ApplyAsync(new WadEdit("Move", [new MoveObject(new WadSlot(WadObjectKind.Static, 40), new WadSlot(WadObjectKind.Static, 41))]));
                        }));
                }
                """, program, library);

            File.Copy(library, Path.Combine(folder.Path, "Sorter", Path.GetFileName(library)));
            ExtensionFolder.AddToDescription(Path.Combine(folder.Path, "Sorter"), "\"shares\": \"Sorter.Shared.dll\"");
            ExtensionFolder.AddToDescription(Path.Combine(folder.Path, "User"), $"\"uses\": [{{ \"id\": \"{sorter}\", \"version\": \"1.2\" }}]");

            using WadToolTestHost host = Create(folder, sorter, user);

            host.Wads.Destination = WadFixture.Create();
            host.Provider.GetRequiredService<ExtensionProgram>().AnnounceReady();

            string before = WadTextDump.Dump(host.Wads.Destination);
            Task<CommandRunResult> run = host.Host.RunAsync(new CommandRunRequest("extension.test.user.prepare"));

            while (!run.IsCompleted)
                Dispatcher.CurrentDispatcher.Invoke(static () => { }, DispatcherPriority.ApplicationIdle);

            Assert.AreEqual(CommandRunOutcome.Completed, run.Result.Outcome, run.Result.Exception?.ToString());
            Assert.IsTrue(host.Wads.Destination.Statics.ContainsKey(new WadStaticId(41)));
            Assert.IsFalse(host.Wads.Destination.Statics.ContainsKey(new WadStaticId(6)));
            Assert.AreEqual("Prepare the wad, Clean the wad, Prepare the wad", string.Join(", ", host.History.UndoDescriptions));

            for (int i = 0; i < 3; i++)
                Assert.AreEqual(UndoOutcome.Applied, host.History.UndoAsync().AsTask().GetAwaiter().GetResult().Outcome);

            Assert.AreEqual(before, WadTextDump.Dump(host.Wads.Destination));
        });

    [TestMethod]
    [Timeout(60000)]
    public void ACommandForAnObject_IsInTheMenuOfTheObjectAndKnowsTheSelection()
        => StaUiThread.Run(static () =>
        {
            const string Code = """
                using WadTool.Extensions;

                public sealed class Entry(IWadEdits edits, IWadSelection selection) : IExtension
                {
                    public void Register(IExtensionRegistration registration)
                        => registration.Add(new ExtensionCommand("Remove", "Remove quietly", _ => edits.ApplyAsync(new WadEdit("Remove", [new DeleteObject(selection.Get(WadPlace.Destination)[0])])))
                        {
                            ContextMenus = [WadMenus.DestinationStatic, WadMenus.Source, new ContextMenuPlace("unknown")]
                        });
                }
                """;

            using var folder = new ExtensionFolder();
            using WadToolTestHost host = Create(folder, folder.AddForBothEditors("Both", SuiteUserData.WadTool, Code, typeof(IOpenWads).Assembly.Location));
            MainWindow window = host.Provider.GetRequiredService<MainWindow>();

            host.Wads.Destination = WadFixture.Create();
            window.treeDestWad.Select(new WadStaticId(5));

            MenuItem[] items = [.. window.treeDestWad.ContextMenu.Items.OfType<MenuItem>()];

            Assert.AreEqual("Delete object, Remove quietly", string.Join(", ", items[^2..].Select(static item => item.Header)));
            items[^1].Command.Execute(null);
            Assert.IsFalse(host.Wads.Destination.Statics.ContainsKey(new WadStaticId(5)));

            window.treeDestWad.Select(new WadMoveableId(WadFixture.RichMoveableId));
            Assert.AreEqual("Delete object", window.treeDestWad.ContextMenu.Items.OfType<MenuItem>().Last().Header);
            Assert.AreEqual("Remove quietly", window.treeSourceWad.ContextMenu.Items.OfType<MenuItem>().Single().Header);
        });

    [TestMethod]
    [Timeout(60000)]
    public void WhatAnExtensionSelects_IsSelectedInTheListOfTheWindow()
        => StaUiThread.Run(static () =>
        {
            using var folder = new ExtensionFolder();
            using WadToolTestHost host = Create(folder);
            MainWindow window = host.Provider.GetRequiredService<MainWindow>();
            var selection = host.Provider.GetRequiredService<IWadSelection>();

            host.Wads.Destination = WadFixture.Create();
            host.Wads.Source = WadFixture.CreateSource();
            selection.Select(WadPlace.Destination, [new WadSlot(WadObjectKind.Static, 6), new WadSlot(WadObjectKind.Static, 5)]);
            CollectionAssert.AreEqual(new IWadObjectId[] { new WadStaticId(5), new WadStaticId(6) }, window.treeDestWad.SelectedWadObjectIds.ToArray());
            Assert.AreEqual(new WadStaticId(5), host.Workspace.MainSelection?.Id);
            Assert.IsNotNull(window.treeDestWad.ContextMenu);

            selection.Select(WadPlace.Source, [new WadSlot(WadObjectKind.Static, WadFixture.SourceStaticId)]);
            CollectionAssert.AreEqual(new IWadObjectId[] { new WadStaticId(WadFixture.SourceStaticId) }, window.treeSourceWad.SelectedWadObjectIds.ToArray());
            Assert.AreEqual(WadArea.Source, host.Workspace.MainSelection?.WadArea);

            selection.Select(WadPlace.Destination, []);
            Assert.AreEqual(0, window.treeDestWad.SelectedWadObjectIds.Count());

            window.treeDestWad.Select(new WadStaticId(6));
            Assert.AreEqual(new WadSlot(WadObjectKind.Static, 6), selection.Get(WadPlace.Destination).Single());
        });

    [TestMethod]
    [Timeout(60000)]
    public void WithoutExtensionsTheMenuIsHidden()
        => StaUiThread.Run(static () =>
        {
            using var folder = new ExtensionFolder();
            using WadToolTestHost host = Create(folder);

            Assert.AreEqual(Visibility.Collapsed, host.Provider.GetRequiredService<MainWindow>().extensionsMenu.Visibility);
        });

    [TestMethod]
    [Timeout(60000)]
    public void AnItemStandsAtTheRightEndOfTheStatusBar_AndTheStatisticsAtTheLeft()
        => StaUiThread.Run(static () =>
        {
            const string Counter = """
                public sealed class Entry : IExtension
                {
                    public Entry(IExtensionStatusBar statusBar) => statusBar.Show(new StatusItem("3 of 12 checked"));

                    public void Register(IExtensionRegistration registration) { }
                }
                """;

            using var folder = new ExtensionFolder();
            using WadToolTestHost host = Create(folder, folder.AddFor([SuiteUserData.WadTool], "Counter", SuiteUserData.WadTool, Counter));
            var window = host.Provider.GetRequiredService<MainWindow>();
            using var shown = new ShownContent(window, 1184.0, 661.0);

            double height = window.statusBar.ActualHeight;
            double end = window.extensionItems.TranslatePoint(new Point(window.extensionItems.ActualWidth, 0.0), window.statusBar).X;

            Assert.AreEqual(4.0, window.labelStatistics.TranslatePoint(default, window.statusBar).X);
            Assert.AreEqual(1184.0 - 4.0, end);
            Assert.IsTrue(LayoutFit.Descendants(window.extensionItems).OfType<TextBlock>().Any(static text => text.IsVisible && text.Text == "3 of 12 checked"));

            window.extensionItems.Visibility = Visibility.Collapsed;
            window.statusBar.UpdateLayout();
            Assert.AreEqual(height, window.statusBar.ActualHeight, "An item does not make the bar higher.");
        });

    [TestMethod]
    [Timeout(60000)]
    public void ThePageOfTheOptionsStoresSwitchesAndOptions_AndTheSearchFindsThem()
        => StaUiThread.Run(static () =>
        {
            using var folder = new ExtensionFolder();
            string id = folder.AddForBothEditors("Both", SuiteUserData.WadTool, OneCommand);
            using WadToolTestHost host = Create(folder, id, "absent.extension");
            using var themes = ThemingTestHost.Create();
            var settings = host.Provider.GetRequiredService<IExtensionSettings>();

            _ = settings.SetHiddenStatusItemsAsync([id, "absent.extension"]);

            ExtensionsViewModel page = ActivatorUtilities.CreateInstance<ExtensionsViewModel>(host.Provider);
            var options = new OptionsWindowViewModel(host.Session, localizationService: new LocalizationService(), themes: themes, extensions: page);
            bool isTold = false;

            settings.OptionsChanged += () => isTold |= settings.Options.ContainsKey(id + "/Loud");
            options.SearchText = "loudly";
            Assert.AreSame(page, options.Tabs.Single(static tab => tab.IsVisible).AllItems.Single().Extensions);

            Assert.AreEqual((true, false), (page.Items.Single().HasStatusItem, page.Items.Single().IsInStatusBar));

            page.Items.Single().IsTurnedOn = false;
            page.Items.Single().IsInStatusBar = true;
            ((SwitchOptionRow)page.Options.Groups.Single().Rows.Single()).IsOn = true;
            options.ApplyCommand.ExecuteAsync(null).GetAwaiter().GetResult();

            WadToolSettings stored = host.Session.Store.Current;
            Assert.AreEqual("absent.extension", string.Join(", ", stored.ExtensionsTurnedOn));
            Assert.AreEqual("absent.extension", string.Join(", ", stored.ExtensionsHiddenInStatusBar));
            Assert.AreEqual("True", stored.ExtensionOptions[id + "/Loud"]);
            Assert.IsTrue(isTold, "An extension that runs hears of it.");

            options.OnClosed();
        });

    [TestMethod]
    [Timeout(60000)]
    public void AnOpenPageFollowsAnExtensionThatSetsItsOptions_AndKeepsWhatTheUserHasNotApplied()
        => StaUiThread.Run(static () =>
        {
            const string Code = """
                public sealed class Entry(IExtensionOptions options) : IExtension
                {
                    private static readonly TextOption s_folder = new("folder", "Folder");
                    private static readonly TextOption s_name = new("name", "Name");

                    public void Register(IExtensionRegistration registration)
                    {
                        registration.Add(s_folder);
                        registration.Add(s_name);
                        registration.Add(new ExtensionCommand("Set", "Set", _ => Task.Run(() => options.SetAsync([OptionValue.Create(s_folder, "Of the extension"), OptionValue.Create(s_name, "Of the extension")]))));
                    }
                }
                """;

            using var folder = new ExtensionFolder();
            string id = folder.AddForBothEditors("Remembers", SuiteUserData.WadTool, Code);
            using WadToolTestHost host = Create(folder, id);
            using var themes = ThemingTestHost.Create();
            ExtensionsViewModel page = ActivatorUtilities.CreateInstance<ExtensionsViewModel>(host.Provider);
            var options = new OptionsWindowViewModel(host.Session, localizationService: new LocalizationService(), themes: themes, extensions: page);
            ExtensionOptionRow[] rows = [.. page.Options.Groups.Single().Rows];

            page.BeginFollow();
            rows[1].Value = "Of the user";
            Run();
            Assert.AreEqual(("Of the extension", "Of the user"), (rows[0].Value, rows[1].Value));

            options.ApplyCommand.ExecuteAsync(null).GetAwaiter().GetResult();
            Assert.AreEqual(("Of the extension", "Of the user"), (host.Session.Store.Current.ExtensionOptions[id + "/folder"], host.Session.Store.Current.ExtensionOptions[id + "/name"]));

            Run();
            Assert.AreEqual("Of the extension", rows[1].Value, "The user has applied the page, so nothing of it is open.");

            page.EndFollow();
            options.OnClosed();

            void Run()
            {
                Task run = host.Host.RunAsync(new CommandRunRequest("extension.test.remembers.set"));

                do
                    Dispatcher.CurrentDispatcher.Invoke(static () => { }, DispatcherPriority.Background);
                while (!run.IsCompleted);

                Dispatcher.CurrentDispatcher.Invoke(static () => { }, DispatcherPriority.Background);
            }
        });

    [TestMethod]
    [Timeout(60000)]
    public void EachExtensionIsASectionOfThePage_WithItsSwitchInTheHeadingAndItsOptionsInside()
        => StaUiThread.Run(static () =>
        {
            const string Exporter = """
                public sealed class Entry : IExtension
                {
                    private static readonly OptionSection s_advanced = new("Advanced");
                    private static readonly SwitchOption s_afterSave = new("afterSave", "Export after each save") { Description = "Writes the files again whenever you save the wad." };

                    public void Register(IExtensionRegistration registration)
                    {
                        registration.Add(s_afterSave);
                        registration.Add(new FileOption("folder", "Folder", FileOptionKind.Folder) { Description = "Without a folder, the files are written beside the wad.", EnabledBy = s_afterSave });
                        registration.Add(new ChoiceOption("existing", "When the file exists", "ask",
                        [
                            new("ask", "Ask"),
                            new("keep", "Keep it") { Description = "The new file gets a number." },
                            new("replace", "Replace it") { Description = "The old file is lost." }
                        ]) { Style = ChoiceStyle.Buttons });
                        registration.Add(new CheckListOption("exported", "Objects to export", () => Entries("Room {0}", 16)) { Section = s_advanced });
                        registration.Add(new NumberOption("scale", "Scale", 1, 0.1, 100) { Decimals = 1, Section = s_advanced });
                        registration.Add(new ChoiceOption("format", "Format", "obj", [new("obj", "OBJ") { Description = "Without animations." }, new("gltf", "glTF")]) { Section = s_advanced });
                    }

                    private static CheckListEntry[] Entries(string title, int count)
                        => Array.ConvertAll(new int[count], _ => new CheckListEntry("entry" + count, string.Format(title, count--)));
                }
                """;

            using var folder = new ExtensionFolder();
            string id = folder.AddForBothEditors("Exporter", SuiteUserData.WadTool, Exporter);
            folder.AddForBothEditors("Other", SuiteUserData.WadTool, OneCommand);
            using WadToolTestHost host = Create(folder, id);
            ExtensionsViewModel page = ActivatorUtilities.CreateInstance<ExtensionsViewModel>(host.Provider);
            var window = new Window { Content = new ExtensionsView { DataContext = page }, Width = 480, SizeToContent = SizeToContent.Height, ShowInTaskbar = false };

            try
            {
                window.Show();
                Settle();

                Assert.AreEqual("Exporter Button, Turn on Exporter CheckBox, Other Button, Turn on Other CheckBox, Install extension... Button, Open extensions folder Button, Refresh Button", Describe());

                page.Items[0].IsOpen = true;
                Settle();
                Assert.AreEqual("Exporter Button, Turn on Exporter CheckBox, Export after each save CheckBox, Ask RadioButton, Keep it RadioButton, Replace it RadioButton, Advanced Button, Remove... Button", Describe(8), "The folder is gray, and the section is closed.");

                page.Options.Groups.Single().Form.Sections.Single(static section => section.HasHeading).IsOpen = true;
                Settle();
                Assert.AreEqual("Advanced Button, Select all Button, Select none Button, Search Edit, Room 16 CheckBox", Describe(5, skip: 6));

                Assert.IsTrue(FindControls().Single(static control => AutomationProperties.GetName(control) == "Room 16").Focus());
                ((UIElement)Keyboard.FocusedElement).MoveFocus(new TraversalRequest(FocusNavigationDirection.Next));
                Assert.AreEqual("Scale", AutomationProperties.GetName(FindParentWithName((DependencyObject)Keyboard.FocusedElement)), "The whole list is one stop of the Tab key.");
            }
            finally
            {
                window.Close();
            }

            string Describe(int count = 100, int skip = 0)
                => string.Join(", ", FindControls().Skip(skip).Take(count).Select(UIElementAutomationPeer.CreatePeerForElement).Select(static peer => $"{peer.GetName()} {peer.GetAutomationControlType()}"));

            // What the Tab key can reach, in its order.
            IEnumerable<Control> FindControls()
                => Descend(window).OfType<Control>().Where(static control => control is ButtonBase or TextBox && control is { Focusable: true, IsVisible: true, IsEnabled: true, TemplatedParent: null or ContentPresenter });

            static DependencyObject FindParentWithName(DependencyObject element)
                => AutomationProperties.GetName(element).Length > 0 ? element : FindParentWithName(VisualTreeHelper.GetParent(element));

            static IEnumerable<DependencyObject> Descend(DependencyObject parent)
                => Enumerable.Range(0, VisualTreeHelper.GetChildrenCount(parent)).Select(i => VisualTreeHelper.GetChild(parent, i)).SelectMany(static child => Descend(child).Prepend(child));

            static void Settle()
                => Dispatcher.CurrentDispatcher.Invoke(static () => { }, DispatcherPriority.ApplicationIdle);
        });

    [TestMethod]
    [Timeout(60000)]
    public void AnExtensionThatUsesAnother_WorksWithItAndIsNamedWhenTheOtherIsTurnedOff()
        => StaUiThread.Run(static () =>
        {
            using var folder = new ExtensionFolder();
            string[] ids = AddExporterAndUser(folder, "registration.Share<IFormats>(this);");
            using WadToolTestHost host = Create(folder, ids);
            var shown = new List<string>();

            host.Provider.GetRequiredService<NotificationService>().Posted += message => shown.Add(message.Text);
            host.Provider.GetRequiredService<MainWindow>().extensionsMenu.Items.Cast<MenuItem>().Single().Command.Execute(null);

            Assert.AreEqual("Exporter: glTF", string.Join("\n", shown));

            ExtensionsViewModel page = ActivatorUtilities.CreateInstance<ExtensionsViewModel>(host.Provider);

            Assert.IsFalse(page.NeedsRestart || page.Items.Any(static item => item.IsOpen));
            page.Items[0].IsTurnedOn = false;

            Assert.AreEqual("These extensions need Exporter and do not start without it: Formats", page.Items[0].UsersNote);
            Assert.AreEqual("This extension needs Exporter 1.2. Exporter is turned off.", page.Items[1].Problem);
            Assert.IsTrue(page.NeedsRestart);
        });

    [TestMethod]
    [Timeout(60000)]
    public void WhenAnExtensionFails_TheMessageNamesThoseThatNeedIt()
        => StaUiThread.Run(static () =>
        {
            using var folder = new ExtensionFolder();
            string[] ids = AddExporterAndUser(folder, "throw new InvalidOperationException(\"No luck.\");");
            using WadToolTestHost host = Create(folder);
            ExtensionStartup startup = ActivatorUtilities.CreateInstance<ExtensionStartup>(host.Provider);

            host.Session.Store.Update(current => current with { ExtensionsTurnedOn = ids });
            startup.Start([]);
            startup.ShowFailures();

            Assert.AreEqual(
                "The extension \"Exporter\" failed to start and was turned off:\nNo luck.\nThese extensions need Exporter and do not start without it: Formats",
                string.Join("\n\n", host.Messages.Errors));
            Assert.AreEqual(ids[1], string.Join(", ", host.Session.Store.Current.ExtensionsTurnedOn));
        });

    /// <summary>Adds an exporter that shares its formats, and an extension that needs it and adds one.</summary>
    /// <returns>The ids of both.</returns>
    private static string[] AddExporterAndUser(ExtensionFolder folder, string register)
    {
        string library = Path.Combine(folder.Path, "Exporter.Shared.dll");
        ExtensionFolder.Compile(library, "public interface IFormats { void Add(string name); }");

        string exporter = folder.AddForBothEditors("Exporter", SuiteUserData.WadTool, $$"""
            public sealed class Entry(IExtensionMessages messages) : IExtension, IFormats
            {
                private string _names = "";

                public void Add(string name) => _names += name;

                public void Register(IExtensionRegistration registration)
                {
                    registration.Add(new ExtensionCommand("Export", "Export", _ => { messages.Show(_names); return Task.CompletedTask; }));
                    {{register}}
                }
            }
            """, library);
        string user = folder.AddForBothEditors("Formats", SuiteUserData.WadTool, """
            public sealed class Entry(IFormats formats) : IExtension
            {
                public void Register(IExtensionRegistration registration) => formats.Add("glTF");
            }
            """, library);

        File.Copy(library, Path.Combine(folder.Path, "Exporter", Path.GetFileName(library)));
        ExtensionFolder.AddToDescription(Path.Combine(folder.Path, "Exporter"), "\"shares\": \"Exporter.Shared.dll\"");
        ExtensionFolder.AddToDescription(Path.Combine(folder.Path, "Formats"), $"\"uses\": [{{ \"id\": \"{exporter}\", \"version\": \"1.2\" }}]");

        return [exporter, user];
    }

    [TestMethod]
    [Timeout(60000)]
    public void AWadKeepsTheDataOfAnExtensionThatIsNotThere_AndWadToolSaysWhichOneOnce()
        => StaUiThread.Run(static () =>
        {
            using var folder = new ExtensionFolder();
            string id = folder.AddForBothEditors("Credits", SuiteUserData.WadTool, """
                public sealed class Entry(WadTool.Extensions.IWadEdits edits, WadTool.Extensions.IOwnWadData own, IExtensionMessages messages) : IExtension
                {
                    public void Register(IExtensionRegistration registration)
                    {
                        registration.Add(new ExtensionCommand("Keep", "Keep", async _ => await edits.ApplyAsync(new WadTool.Extensions.WadEdit("Keep", [new WadTool.Extensions.SetOwnData(ExtensionData.FromText(1, "By me"))]))));
                        registration.Add(new ExtensionCommand("Show", "Show", async _ => messages.Show((await own.ReadAsync(WadTool.Extensions.WadPlace.Destination))?.ReadText() ?? "Nothing")));
                    }
                }
                """, typeof(IOpenWads).Assembly.Location);
            string path = Path.Combine(folder.Path, "wad.wad2");

            Wad2Writer.SaveToFile(WadFixture.Create(), path);

            using (WadToolTestHost host = Create(folder, id))
            {
                List<string> shown = Hear(host);

                host.Shell.Load(WadArea.Destination, path);
                Run(host, "Show");
                Run(host, "Keep");
                Run(host, "Show");
                host.Shell.Save(saveAs: false);
                host.Shell.Load(WadArea.Destination, path);
                Assert.AreEqual("Credits: Nothing\nCredits: By me", string.Join("\n", shown));
            }

            byte[] file = File.ReadAllBytes(path);

            using (WadToolTestHost host = Create(folder))
            {
                List<string> shown = Hear(host);

                host.Shell.Load(WadArea.Source, path);
                Assert.AreEqual(0, shown.Count, "The source is never saved.");

                host.Shell.Load(WadArea.Destination, path);
                Assert.AreEqual("This file holds data of extensions that are not running: Credits.\nThe data is kept when you save, but the extensions do not see what you change.", shown.Single());

                host.Shell.Save(saveAs: false);
                host.Shell.Load(WadArea.Destination, path);
                Assert.AreEqual(1, shown.Count, "The user knows it.");
            }

            // The rest of the file has the time of the save in it.
            Assert.AreEqual(SectionOf(file), SectionOf(File.ReadAllBytes(path)));

            static string SectionOf(byte[] file)
                => Convert.ToHexString(file.AsSpan(file.AsSpan().LastIndexOf("W2ExtensionData"u8)));

            static List<string> Hear(WadToolTestHost host)
            {
                var shown = new List<string>();

                host.Provider.GetRequiredService<NotificationService>().Posted += message => shown.Add(message.Text);

                return shown;
            }

            static void Run(WadToolTestHost host, string command)
                => Assert.AreEqual(CommandRunOutcome.Completed, host.Host.RunAsync(new CommandRunRequest("extension.test.credits." + command.ToLowerInvariant())).GetAwaiter().GetResult().Outcome);
        });

    [TestMethod]
    [Timeout(60000)]
    public void APanelIsAWindowBesideTheMainWindow_WithItsItemInTheMenuOfTheExtensions()
        => StaUiThread.Run(static () =>
        {
            using var folder = new ExtensionFolder();
            using WadToolTestHost host = Create(folder, folder.AddForBothEditors("Panels", "WadTool", PanelExtension.Code, typeof(ExtensionPanel).Assembly.Location));
            var window = host.Provider.GetRequiredService<MainWindow>();
            ExtensionPanelEntry notes = host.Provider.GetRequiredService<ExtensionPanels>().Find("ext:test.Panels/notes")!;
            MenuItem item = window.extensionsMenu.Items.OfType<MenuItem>().Single(static item => item.Header as string == "My__Notes");

            // A window without a handle owns no other one.
            _ = new WindowInteropHelper(window).EnsureHandle();
            item.Command.Execute(null);
            Assert.IsTrue(notes.IsShown);
            Assert.IsInstanceOfType(notes.Content.Child, typeof(Canvas));
            Assert.AreEqual("1", host.Session.Store.Current.ExtensionWindows[notes.Id + "/shown"]);

            Window panel = Window.GetWindow(notes.Content);

            Assert.AreEqual("My_Notes", panel.Title);
            panel.Close();

            while (notes.IsShown)
                Dispatcher.CurrentDispatcher.Invoke(static () => { }, DispatcherPriority.ApplicationIdle);
        });

    private static WadToolTestHost Create(ExtensionFolder folder, params string[] turnedOn)
    {
        var session = WadToolSettingsSession.CreateDetached(new Configuration());
        session.Store.Update(current => current with { ExtensionsTurnedOn = turnedOn });

        var host = new WadToolTestHost(session, registerDialogs: WadToolDialogCatalog.Register, configure: services => services.AddSingleton(
            new ExtensionEnvironment(SuiteUserData.WadTool, "WadTool", folder.Path, Path.Combine(folder.Path, "Data"), static () => "en") { ProgramLibrary = typeof(IOpenWads).Assembly, MoreLibraries = [typeof(ExtensionPanel).Assembly] }));
        var extensions = host.Provider.GetRequiredService<ExtensionHost>();

        extensions.Find();
        extensions.StartAsync().GetAwaiter().GetResult();
        Assert.AreEqual(0, extensions.Failures.Count, extensions.Failures.FirstOrDefault()?.Reason);

        return host;
    }
}
