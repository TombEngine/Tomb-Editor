#nullable enable

using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using Nickelony.Toolkit.Commands;
using Nickelony.Toolkit.UserPipes;
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Pipes;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Threading;
using TestSupport;
using TombLib.Services;
using TombLib.Theming.Wpf;
using TombLib.Wad;
using TombLib.Workbench.AgentBridge;
using TombLib.Workbench.Wpf.AgentBridge;
using TombLib.WPF.Services.Abstract;
using WadTool.Agent;
using WadTool.Commands;
using WadTool.Features.Dialogs.Options;
using WadTool.Features.Main;
using WadTool.Services;
using WadTool.Settings;
using WadTool.Tests.Characterization;

namespace WadTool.Tests;

/// <summary>
/// The switch of the agent bridge when several windows share one settings file (the file is the truth), the questions that the user answers outside a command run, the retry of a window that
/// should serve, and the scope of the Options window (DECISIONS-SUITE G.26 and G.27).
/// </summary>
[TestClass]
[DoNotParallelize]
public class WadToolAgentSwitchTests
{
    private static readonly TimeSpan s_timeout = TimeSpan.FromSeconds(30);

    // The text that the agent reads when a run is refused because the user is busy; the runner of the Toolkit puts its own words before the message of the gate.
    private const string BusyRefusal = "The undo step could not start: WadTool is busy with a command, a dialog or an editor of the user. Nothing was changed: try again when it has ended.";
    private const string SwitchedOffRefusal = "The undo step could not start: The agent bridge was turned off in the settings. Nothing was changed.";

    [TestMethod]
    public void TurningTheBridgeOffInAnotherWindowStopsTheServingOneAtItsNextCall_AndNobodyIsAsked()
    {
        StaUiThread.Run(() =>
        {
            using var folder = new TempFolder();
            var storeA = Open(folder);

            storeA.Update(settings => settings with { AgentBridgeEnabled = true });

            var storeB = Open(folder);
            using var host = new WadToolTestHost(new WadToolSettingsSession(storeA));

            // This test is about the read at the call: the watcher of the file would stop the bridge before the call.
            host.Provider.GetRequiredService<WadToolAgentSwitch>().WatchesFile = false;

            var controller = host.Provider.GetRequiredService<WadToolAgentController>();

            host.Tool.DestinationWad = WadFixture.Create();
            controller.Start();

            Assert.IsTrue(controller.Bridge.IsRunning);
            Assert.IsTrue(host.Session.Configuration.Tool_AgentBridgeEnabled);

            string refusal = string.Empty;

            Pump(Task.Run(async () =>
            {
                using var timeout = new CancellationTokenSource(s_timeout);
                await using var connection = await AgentConnection.ConnectAsync(host.PipeName, timeout.Token);

                // The user unchecks the option in the other window.
                storeB.Update(settings => settings with { AgentBridgeEnabled = false });

                // The refusal stops the bridge at once, so the agent sees either the refusal or the end of the connection; it never sees the change.
                try
                {
                    var result = await CallAsync(connection.Client, "run_command", """{"id":"lighting.toNormals","arguments":{"ids":[{"kind":"static","typeId":5}]}}""", timeout.Token);

                    refusal = TextOf(result);
                }
                catch (Exception exception) when (exception is IOException or ModelContextProtocol.McpException or InvalidOperationException)
                {
                    refusal = exception.Message;
                }
            }));

            Assert.IsTrue(
                refusal.StartsWith("Refused", StringComparison.Ordinal) || refusal.Contains("server shut down", StringComparison.Ordinal),
                "The agent was refused or the connection ended; it never saw the change: " + refusal);
            Assert.AreEqual(0, host.Prompt.Requests.Count, "The user was not asked: the switch is off.");
            Assert.AreEqual(WadMeshLightingType.VertexColors, host.Tool.DestinationWad.Statics[new WadStaticId(5)].Mesh.LightingType, "Nothing changed.");
            Assert.IsFalse(host.Session.Store.Current.AgentBridgeEnabled, "The window took the switch of the file.");
            Assert.IsFalse(host.Session.Configuration.Tool_AgentBridgeEnabled, "Options of this window shows it too.");

            Pump(controller.WhenIdle);

            Assert.IsFalse(controller.Bridge.IsRunning, "The window stopped serving.");
        });
    }

    [TestMethod]
    public void TheWindowThatServesStopsAsSoonAsTheFileSaysOff_WithoutAnyCallOfAnAgent()
    {
        StaUiThread.Run(() =>
        {
            using var folder = new TempFolder();
            var storeA = Open(folder);

            storeA.Update(settings => settings with { AgentBridgeEnabled = true });

            var storeB = Open(folder);
            using var host = new WadToolTestHost(new WadToolSettingsSession(storeA));
            var controller = host.Provider.GetRequiredService<WadToolAgentController>();

            controller.Start();

            Assert.IsTrue(controller.Bridge.IsRunning);

            storeB.Update(settings => settings with { AgentBridgeEnabled = false });

            // The change of the file reaches the dispatcher, which reads the file again.
            for (int attempt = 0; attempt < 100 && controller.Bridge.IsRunning; attempt++)
                Pump(Task.Delay(100));

            Pump(controller.WhenIdle);

            Assert.IsFalse(controller.Bridge.IsRunning, "The watcher of the file stopped the bridge.");
            Assert.IsFalse(host.Session.Store.Current.AgentBridgeEnabled);
        });
    }

    [TestMethod]
    public void TheRecentFilesAndTheOtherWritesGiveBackWhatTheStoreMergedWithoutLosingTheEditsOfTheSession()
    {
        using var folder = new TempFolder();
        var storeA = Open(folder);
        var storeB = Open(folder);
        var session = new WadToolSettingsSession(storeA);

        // Another window turned the bridge on in the file; this window has edited a setting in place and not saved it yet.
        storeB.Update(settings => settings with { AgentBridgeEnabled = true });
        session.Configuration.Tool_AutoConsolidateTexturesOnCopy = true;

        Assert.IsFalse(session.Configuration.Tool_AgentBridgeEnabled, "This window has not heard of it.");

        session.AddRecentFile(Path.Combine(folder.Path, "a.wad2"));

        Assert.IsTrue(session.Configuration.Tool_AgentBridgeEnabled, "The merge was copied back, so Options shows what runs.");
        Assert.IsTrue(session.Configuration.Tool_AutoConsolidateTexturesOnCopy, "The edit of the session is still there.");
        Assert.IsTrue(storeA.Current.AutoConsolidateTexturesOnCopy, "And it was written first.");
    }

    [TestMethod]
    public void AnUnreadableOrMissingFileIsNeitherOnNorOff_AndAFileOfAnOlderVersionIsRead()
    {
        using var folder = new TempFolder();
        var store = Open(folder);

        store.Update(settings => settings with { AgentBridgeEnabled = true });
        Assert.IsTrue(store.ReadPersisted()?.AgentBridgeEnabled);

        File.WriteAllText(store.FilePath, "{ not json");
        Assert.IsNull(store.ReadPersisted());

        File.WriteAllText(store.FilePath, "{\"version\":999,\"agentBridgeEnabled\":true}");
        Assert.IsNull(store.ReadPersisted(), "A file of a newer version is not read.");

        File.WriteAllText(store.FilePath, "{\"agentBridgeEnabled\":true}");
        Assert.IsTrue(store.ReadPersisted()?.AgentBridgeEnabled, "A file with no version goes through the upgrade steps and is read.");

        File.Delete(store.FilePath);
        Assert.IsNull(store.ReadPersisted(), "Another window's save may leave no file for a moment: that is not off.");
    }

    [TestMethod]
    public void AMissingFileDuringTheCheckNeitherStopsTheBridgeNorWritesOff()
    {
        StaUiThread.Run(() =>
        {
            using var folder = new TempFolder();
            var storeA = Open(folder);

            storeA.Update(settings => settings with { AgentBridgeEnabled = true });

            using var host = new WadToolTestHost(new WadToolSettingsSession(storeA));
            var agentSwitch = host.Provider.GetRequiredService<WadToolAgentSwitch>();
            var controller = host.Provider.GetRequiredService<WadToolAgentController>();

            agentSwitch.WatchesFile = false;
            controller.Start();

            File.Delete(storeA.FilePath);

            Assert.IsTrue(agentSwitch.Verify(), "The file is missing for a moment: it is not an answer.");
            Assert.IsTrue(controller.Bridge.IsRunning);
            Assert.IsFalse(File.Exists(storeA.FilePath), "Nothing was written.");
            Assert.IsTrue(storeA.Current.AgentBridgeEnabled);

            Pump(controller.StopAsync());
        });
    }

    [TestMethod]
    public void AChangeOfThisWindowThatTheFileDoesNotHoldYetIsNotOverriddenByTheFile()
    {
        StaUiThread.Run(() =>
        {
            using var folder = new TempFolder();
            var store = Open(folder);
            using var host = new WadToolTestHost(new WadToolSettingsSession(store));
            var agentSwitch = host.Provider.GetRequiredService<WadToolAgentSwitch>();

            using (new FileStream(store.FilePath, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                // The file cannot be replaced while it is held, so the write of the user's choice fails and stays in memory.
                store.Update(settings => settings with { AgentBridgeEnabled = true });

                Assert.IsTrue(store.HasUnwrittenChanges);
                Assert.IsTrue(agentSwitch.Verify(), "The file says off only because the write failed.");
                Assert.IsTrue(store.Current.AgentBridgeEnabled);
            }

            Assert.IsTrue(agentSwitch.Verify());
            store.Flush();

            Assert.IsFalse(store.HasUnwrittenChanges, "The retry wrote the choice once the file was free.");
            Assert.IsTrue(store.ReadPersisted()?.AgentBridgeEnabled);
        });
    }

    [TestMethod]
    public void TheGateRefusesARunWhenTheFileSaysOff_WithoutAnyHelpOfTheApprovalQuestion()
    {
        StaUiThread.Run(() =>
        {
            using var folder = new TempFolder();
            var storeA = Open(folder);

            storeA.Update(settings => settings with { AgentBridgeEnabled = true });

            var storeB = Open(folder);
            using var host = new WadToolTestHost(new WadToolSettingsSession(storeA));
            var agent = host.Host.CreateRunner(host.Provider.GetRequiredService<WadToolAgentGate>().Begin);
            var wad = WadFixture.Create();

            host.Tool.DestinationWad = wad;
            storeB.Update(settings => settings with { AgentBridgeEnabled = false });

            var result = agent.RunAsync(CommandRunRequest.Create(WadToolCommandIds.ObjectRemove, new RemoveObjectsArguments([new(WadObjectIdArgument.Static, 5)]))).GetAwaiter().GetResult();

            Assert.AreEqual(CommandRunOutcome.Failed, result.Outcome);
            Assert.AreEqual(SwitchedOffRefusal, result.Message);
            Assert.IsTrue(wad.Statics.ContainsKey(new WadStaticId(5)), "Nothing changed.");
            Assert.IsFalse(host.Session.Store.Current.AgentBridgeEnabled);
        });
    }

    [TestMethod]
    public void AnUnrelatedWriteOfAnotherWindowKeepsTheServingWindowServing()
    {
        StaUiThread.Run(() =>
        {
            using var folder = new TempFolder();
            var storeA = Open(folder);

            storeA.Update(settings => settings with { AgentBridgeEnabled = true });

            var storeB = Open(folder);
            using var host = new WadToolTestHost(new WadToolSettingsSession(storeA));
            var controller = host.Provider.GetRequiredService<WadToolAgentController>();

            controller.Start();

            storeB.Update(settings => settings with { ColorThemeId = "darkui.light" });
            Pump(Task.Delay(1500));

            Assert.IsTrue(controller.Bridge.IsRunning, "The file still says on.");
            Assert.IsTrue(host.Session.Store.Current.AgentBridgeEnabled);

            Pump(controller.StopAsync());
        });
    }

    [TestMethod]
    public void AFailedWriteOfSomethingElseDoesNotHideTheOffOfTheFile()
    {
        StaUiThread.Run(() =>
        {
            using var folder = new TempFolder();
            var storeA = Open(folder);

            storeA.Update(settings => settings with { AgentBridgeEnabled = true });

            var storeB = Open(folder);
            using var host = new WadToolTestHost(new WadToolSettingsSession(storeA));
            var agentSwitch = host.Provider.GetRequiredService<WadToolAgentSwitch>();
            var controller = host.Provider.GetRequiredService<WadToolAgentController>();

            agentSwitch.WatchesFile = false;
            controller.Start();

            // A recent file is written while the file is held: the write fails and stays pending in this window. Then the other window turns the bridge off.
            using (new FileStream(storeA.FilePath, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                host.Session.AddRecentFile(Path.Combine(folder.Path, "a.wad2"));

                Assert.IsTrue(storeA.HasUnwrittenChanges);
            }

            storeB.Update(settings => settings with { AgentBridgeEnabled = false });

            Assert.IsFalse(agentSwitch.Verify(), "A pending recent file is not a choice about the bridge: the file says off.");

            Pump(controller.WhenIdle);

            Assert.IsFalse(controller.Bridge.IsRunning);
            Assert.IsFalse(host.Session.Configuration.Tool_AgentBridgeEnabled, "Options shows it.");
            Assert.AreEqual(1, storeA.Current.RecentFiles.Count, "The pending recent file was not lost.");
        });
    }

    [TestMethod]
    public void ARetriedWriteThatMergesTheOffOfAnotherWindowTellsTheController()
    {
        StaUiThread.Run(() =>
        {
            using var folder = new TempFolder();
            var storeA = Open(folder);

            storeA.Update(settings => settings with { AgentBridgeEnabled = true });

            var storeB = Open(folder);
            using var host = new WadToolTestHost(new WadToolSettingsSession(storeA));
            var controller = host.Provider.GetRequiredService<WadToolAgentController>();

            host.Provider.GetRequiredService<WadToolAgentSwitch>().WatchesFile = false;
            controller.Start();

            int changes = 0;

            storeA.Changed += (_, _) => changes++;

            using (new FileStream(storeA.FilePath, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                host.Session.AddRecentFile(Path.Combine(folder.Path, "a.wad2"));
            }

            int before = changes;

            storeB.Update(settings => settings with { AgentBridgeEnabled = false });
            storeA.Flush();

            Assert.AreEqual(before + 1, changes, "The retry that wrote the document told the followers of the settings.");
            Assert.IsFalse(storeA.Current.AgentBridgeEnabled, "The merge took the other window's choice.");

            Pump(controller.WhenIdle);

            Assert.IsFalse(controller.Bridge.IsRunning, "The controller heard of it and stopped serving.");
        });
    }

    [TestMethod]
    public void TheBridgeOfTheHostAsksThroughTheChecksAndTheRegisteredPrompt()
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost();
            var bridge = host.Provider.GetRequiredService<AgentBridgeHost>();
            object? prompt = typeof(AgentBridgeHost).GetField("_prompt", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(bridge);
            object? inner = prompt?.GetType().GetField("_inner", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(prompt);

            Assert.IsInstanceOfType(prompt, typeof(WadToolAgentPrompt));
            Assert.AreSame(host.Prompt, inner, "The question that is asked is the registered one.");
        });
    }

    [TestMethod]
    public void TheOptionsDialogDoesNotWriteBackTheBridgeValueItShowedWhenAnotherWindowChangedItMeanwhile()
    {
        StaUiThread.Run(() =>
        {
            using var themes = ThemingTestHost.Create();

            // The dialog showed off; another window turned the bridge on and this window took it back (the save of the theme and the watcher of the bridge do that while the dialog is open). The user
            // changes the field of view only.
            using (var host = new WadToolTestHost(WadToolSettingsSession.CreateDetached(new Configuration())))
            {
                var viewModel = CreateOptions(host, themes);

                host.Session.Store.Update(settings => settings with { AgentBridgeEnabled = true });
                host.Session.Sync();

                Item(viewModel, nameof(Configuration.RenderingItem_FieldOfView)).Value = 60.0;
                viewModel.OkCommand.ExecuteAsync(null).GetAwaiter().GetResult();

                Assert.IsTrue(host.Session.Store.Current.AgentBridgeEnabled, "The user changed the field of view, not the bridge: it stays on.");
                Assert.IsTrue(host.Session.Configuration.Tool_AgentBridgeEnabled);
            }

            // The dialog showed on; another window turned it off and this window took that back. The user changes the field of view only.
            using (var host = new WadToolTestHost(WadToolSettingsSession.CreateDetached(new Configuration { Tool_AgentBridgeEnabled = true })))
            {
                var viewModel = CreateOptions(host, themes);

                host.Session.Store.Update(settings => settings with { AgentBridgeEnabled = false });
                host.Session.Sync();

                Item(viewModel, nameof(Configuration.RenderingItem_FieldOfView)).Value = 60.0;
                viewModel.OkCommand.ExecuteAsync(null).GetAwaiter().GetResult();

                Assert.IsFalse(host.Session.Store.Current.AgentBridgeEnabled, "The stale check box is not written back: the other window's choice stands.");
                Assert.AreEqual(60.0f, host.Session.Store.Current.RenderingItemFieldOfView, "The change of the user was written.");
            }

            // The user turns the box off themselves, in the same dialog that showed it on: that is a change.
            using (var host = new WadToolTestHost(WadToolSettingsSession.CreateDetached(new Configuration { Tool_AgentBridgeEnabled = true })))
            {
                var viewModel = CreateOptions(host, themes);

                Item(viewModel, nameof(Configuration.Tool_AgentBridgeEnabled)).Value = false;
                viewModel.OkCommand.ExecuteAsync(null).GetAwaiter().GetResult();

                Assert.IsFalse(host.Session.Store.Current.AgentBridgeEnabled);
            }
        });
    }

    private static OptionsWindowViewModel CreateOptions(WadToolTestHost host, AppThemeService themes)
        => new(host.Tool, localizationService: host.Provider.GetRequiredService<ILocalizationService>(), themes: themes, agentRequest: host.Provider.GetRequiredService<AgentBridgeUserRequest>());

    [TestMethod]
    public void AnAgentRunIsRefusedWhileTheUserAnswersTheQuestionOfTheClose()
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost(WadToolSettingsSession.CreateDetached(new Configuration { Tool_AgentBridgeEnabled = true }));
            var shell = host.Provider.GetRequiredService<WadToolShell>();
            var agent = host.Host.CreateRunner(host.Provider.GetRequiredService<WadToolAgentGate>().Begin);
            var wad = WadFixture.Create();
            CommandRunResult? during = null;

            host.Tool.DestinationWad = wad;
            host.Tool.ToggleUnsavedChanges(true);
            host.Dialogs.SaveAnswer = DialogChoice.No;
            host.Dialogs.OnAsked = request =>
            {
                if (request == nameof(IWadToolDialogs.AskToSaveChanges))
                    during = agent.RunAsync(CommandRunRequest.Create(WadToolCommandIds.ObjectRemove, new RemoveObjectsArguments([new(WadObjectIdArgument.Static, 5)]))).GetAwaiter().GetResult();
            };

            Assert.IsTrue(shell.CanDiscardChanges());

            Assert.IsNotNull(during, "The question was asked.");
            Assert.AreEqual(CommandRunOutcome.Failed, during.Outcome);
            Assert.AreEqual(BusyRefusal, during.Message);
            Assert.IsTrue(wad.Statics.ContainsKey(new WadStaticId(5)), "The wad did not change while the user answered.");
        });
    }

    [TestMethod]
    public void AnAgentRunIsRefusedWhileAQuestionOfARecordedCommandIsOpen()
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost(WadToolSettingsSession.CreateDetached(new Configuration { Tool_AgentBridgeEnabled = true }));
            var agent = host.Host.CreateRunner(host.Provider.GetRequiredService<WadToolAgentGate>().Begin);
            var wad = WadFixture.Create();
            var source = WadFixture.CreateSource();
            CommandRunResult? during = null;

            source.Add(new WadMoveableId(37), wad.Moveables[new WadMoveableId(37)]);
            host.Tool.DestinationWad = wad;
            host.Tool.SourceWad = source;
            host.Tool.ToggleUnsavedChanges(false);
            host.Tool.SetSelectedObjects(WadArea.Source, [new WadMoveableId(37)]);
            host.Dialogs.ReplaceAnswers.Enqueue(DialogChoice.Yes);
            host.Dialogs.OnAsked = request =>
            {
                if (request == nameof(IWadToolDialogs.AskReplaceOccupiedSlot))
                    during = agent.RunAsync(CommandRunRequest.Create(WadToolCommandIds.ObjectRemove, new RemoveObjectsArguments([new(WadObjectIdArgument.Moveable, 35)]))).GetAwaiter().GetResult();
            };

            WadToolCommandTests.Run(host, WadToolCommandIds.ObjectCopyFromSource);

            Assert.IsNotNull(during);
            Assert.AreEqual(CommandRunOutcome.Failed, during.Outcome, "The agent waits for the answer of the user.");
            Assert.IsTrue(wad.Moveables.ContainsKey(new WadMoveableId(35)));
            Assert.AreEqual(1, host.History.UndoDescriptions.Count, "Only the copy of the user is a step.");
        });
    }

    [TestMethod]
    public void ARemovalOrAMoveMovesTheSelectionOfTheUserOnlyWhenItNamesTheObject()
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost();
            var shell = host.Provider.GetRequiredService<WadToolShell>();

            host.Tool.DestinationWad = WadFixture.Create();
            host.Tool.MainSelection = new MainSelection { WadArea = WadArea.Destination, Id = new WadStaticId(5) };

            shell.RemoveObjects([new WadMoveableId(37)]);

            Assert.AreEqual(new WadStaticId(5), host.Tool.MainSelection?.Id, "Another object was removed: the selection stays.");

            host.Tool.MainSelection = new MainSelection { WadArea = WadArea.Source, Id = new WadStaticId(5) };
            shell.RemoveObjects([new WadStaticId(5)]);

            Assert.AreEqual(WadArea.Source, host.Tool.MainSelection?.WadArea, "The selection in the source tree is not the destination object.");

            host.Tool.MainSelection = new MainSelection { WadArea = WadArea.Destination, Id = new WadStaticId(6) };
            shell.AssignId(new WadStaticId(6), new WadStaticId(60));

            Assert.AreEqual(new WadStaticId(60), host.Tool.MainSelection?.Id, "The selected object moved, and the selection follows it.");

            shell.RemoveObjects([new WadStaticId(60)]);

            Assert.IsNull(host.Tool.MainSelection, "The selected object left.");
        });
    }

    [TestMethod]
    public void TheUserRunScopeCountsWhatTheUserDoesOutsideACommand()
    {
        var activity = new WadToolRunActivity();

        Assert.IsFalse(activity.IsUserRunInProgress);

        using (activity.BeginUserRun())
        {
            Assert.IsTrue(activity.IsUserRunInProgress);

            using (activity.BeginUserRun())
                Assert.IsTrue(activity.IsUserRunInProgress);

            Assert.IsTrue(activity.IsUserRunInProgress, "The inner scope ended, the outer one has not.");
        }

        Assert.IsFalse(activity.IsUserRunInProgress);
    }

    [TestMethod]
    public void NoBoxIsShownWhileTheUserIsBusy_AndTheQuestionComesAfterwards()
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost(WadToolSettingsSession.CreateDetached(new Configuration { Tool_AgentBridgeEnabled = true }));
            var activity = host.Provider.GetRequiredService<WadToolRunActivity>();
            var prompt = new WadToolAgentPrompt(host.Prompt, host.Provider.GetRequiredService<WadToolAgentSwitch>(), activity);
            var request = new AgentApprovalRequest("object.remove", "Remove objects", null, "client", null);
            var user = activity.BeginUserRun();

            var asking = prompt.AskAsync(request, CancellationToken.None);

            Pump(Task.Delay(300));

            Assert.IsFalse(asking.IsCompleted, "The question waits for the user.");
            Assert.AreEqual(0, host.Prompt.Requests.Count, "No box was shown over the work of the user.");

            user.Dispose();
            Pump(asking);

            Assert.AreEqual(AgentApprovalDecision.AllowForSession, asking.Result);
            Assert.AreEqual(1, host.Prompt.Requests.Count);
        });
    }

    [TestMethod]
    public void AWindowThatShouldServeAndDoesNotTriesAgainWhenItIsActivated_WithoutAnyMessage()
    {
        StaUiThread.Run(() =>
        {
            using var first = new WadToolTestHost(WadToolSettingsSession.CreateDetached(new Configuration { Tool_AgentBridgeEnabled = true }));
            using var second = new WadToolTestHost(WadToolSettingsSession.CreateDetached(new Configuration { Tool_AgentBridgeEnabled = true }), agentBridgeName: first.AgentBridgeName);
            var running = first.Provider.GetRequiredService<WadToolAgentController>();
            var waiting = second.Provider.GetRequiredService<WadToolAgentController>();

            running.Start();
            waiting.Start();
            Settle(waiting);

            Assert.IsFalse(waiting.Bridge.IsRunning, "The name is in use.");

            // Activation while the other window serves changes nothing and shows nothing.
            waiting.NotifyActivated();
            Settle(waiting);

            Assert.IsFalse(waiting.Bridge.IsRunning);
            Assert.AreEqual(0, second.Messages.Errors.Count);

            // The window that served closes; the next activation takes over.
            Pump(running.StopAsync());
            waiting.NotifyActivated();
            Settle(waiting);

            Assert.IsTrue(waiting.Bridge.IsRunning, "The window took over.");
            Assert.AreEqual(0, second.Messages.Errors.Count);

            Pump(waiting.StopAsync());
        });
    }

    [TestMethod]
    public void TheOptionsScopeIsTheUsersRequestOnlyWhenTheCheckBoxChanged()
    {
        StaUiThread.Run(() =>
        {
            using var first = new WadToolTestHost(WadToolSettingsSession.CreateDetached(new Configuration { Tool_AgentBridgeEnabled = true }));
            var merging = new MergingStore();
            using var second = new WadToolTestHost(new WadToolSettingsSession(merging), agentBridgeName: first.AgentBridgeName);
            using var themes = ThemingTestHost.Create();
            var running = first.Provider.GetRequiredService<WadToolAgentController>();
            var blocked = second.Provider.GetRequiredService<WadToolAgentController>();
            var request = second.Provider.GetRequiredService<AgentBridgeUserRequest>();
            var localization = second.Provider.GetRequiredService<ILocalizationService>();

            running.Start();
            blocked.Start();

            // The user changes the field of view only, and the save merges in the true that another window wrote.
            var viewModel = new OptionsWindowViewModel(second.Tool, localizationService: localization, themes: themes, agentRequest: request);

            Item(viewModel, nameof(Configuration.RenderingItem_FieldOfView)).Value = 60.0;
            merging.MergeAgentBridgeOnNextUpdate = true;
            viewModel.OkCommand.ExecuteAsync(null).GetAwaiter().GetResult();
            Settle(blocked);

            Assert.IsTrue(second.Session.Store.Current.AgentBridgeEnabled, "The merge brought the other window's choice.");
            Assert.AreEqual(0, second.Messages.Errors.Count, "It is not a request of the user, so no box is shown for the start that fails.");

            // Now the user checks the box itself, in a window where the bridge is off: that start is theirs, and its failure is shown.
            using var third = new WadToolTestHost(WadToolSettingsSession.CreateDetached(new Configuration()), agentBridgeName: first.AgentBridgeName);
            var thirdController = third.Provider.GetRequiredService<WadToolAgentController>();
            var thirdOptions = new OptionsWindowViewModel(
                third.Tool,
                localizationService: third.Provider.GetRequiredService<ILocalizationService>(),
                themes: themes,
                agentRequest: third.Provider.GetRequiredService<AgentBridgeUserRequest>());

            thirdController.Start();
            Item(thirdOptions, nameof(Configuration.Tool_AgentBridgeEnabled)).Value = true;
            thirdOptions.OkCommand.ExecuteAsync(null).GetAwaiter().GetResult();
            Settle(thirdController);

            Assert.AreEqual(1, third.Messages.Errors.Count, "The user asked for it, and the name is in use.");

            Pump(running.StopAsync());
        });
    }

    [TestMethod]
    public void TheApprovalBoxSpeaksTheLanguageOfTheProgram_AndNamesTheCommandAndTheClient()
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost(useRealPrompt: true);
            var controller = host.Provider.GetRequiredService<WadToolAgentController>();
            var prompt = host.Provider.GetRequiredService<IAgentApprovalPrompt>() as AgentApprovalPrompt;

            Assert.IsNotNull(prompt);
            controller.Start();

            Assert.IsNotNull(prompt.Texts, "The controller gave the prompt its texts.");
            Assert.AreEqual("Agent request", prompt.Texts.Caption);

            string text = prompt.Texts.FormatMessage(new AgentApprovalRequest("object.remove", "Remove objects", "Removes objects.", "some client", "{\"ids\":[]}"));

            StringAssert.Contains(text, "object.remove");
            StringAssert.Contains(text, "some client");
            StringAssert.Contains(text, "WadTool");
        });
    }

    private static OptionItem Item(OptionsWindowViewModel viewModel, string configName)
        => viewModel.Tabs.SelectMany(static tab => tab.AllItems).First(item => item.ConfigName == configName);

    private static WadToolSettingsStore Open(TempFolder folder)
        => WadToolSettingsStore.Open(Path.Combine(folder.Path, "WadToolSettings.json"), static () => new WadToolSettings());

    // The commands of an agent run on the UI thread, which is the thread of the test: it pumps the messages while the client works on the pool. A task that does not end in time fails the test.
    private static void Pump(Task task)
    {
        Task timed = task.WaitAsync(s_timeout);
        var frame = new DispatcherFrame();

        _ = timed.ContinueWith(
            static (_, state) =>
            {
                if (state is DispatcherFrame waiting)
                    waiting.Continue = false;
            },
            frame,
            TaskScheduler.Default);

        if (!timed.IsCompleted)
            Dispatcher.PushFrame(frame);

        timed.GetAwaiter().GetResult();
    }

    private static void Settle(WadToolAgentController controller)
    {
        Pump(controller.WhenIdle);
        Dispatcher.CurrentDispatcher.Invoke(static () => { }, DispatcherPriority.ApplicationIdle);
        Pump(controller.WhenIdle);
    }

    private static async Task<CallToolResult> CallAsync(McpClient client, string tool, string argumentsJson, CancellationToken token)
    {
        using var document = JsonDocument.Parse(argumentsJson);

        var arguments = document.RootElement.EnumerateObject().ToDictionary(static property => property.Name, static property => property.Value.Clone());

        return await client.CallToolAsync(new CallToolRequestParams { Name = tool, Arguments = arguments }, token);
    }

    private static string TextOf(CallToolResult result)
        => result.Content[0] is TextContentBlock block ? block.Text : string.Empty;

    private sealed class TempFolder : IDisposable
    {
        public TempFolder()
        {
            Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "wadtool-agent-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Path);
        }

        public string Path { get; }

        public void Dispose()
        {
            try
            {
                Directory.Delete(Path, recursive: true);
            }
            catch (IOException)
            {
                // A watcher may still hold the folder for a moment; the temp folder is cleaned by the system.
            }
        }
    }

    // A store that, when asked to, behaves as if another window had written the bridge as on while this one saved: the merge brings the value into the settings of the save.
    private sealed class MergingStore : IWadToolSettingsStore
    {
        private readonly InMemoryWadToolSettingsStore _inner = new();

        public bool MergeAgentBridgeOnNextUpdate { get; set; }

        public string? FilePath => null;

        public bool HasUnwrittenChanges => false;

        public WadToolSettings Current => _inner.Current;

        public event EventHandler? Changed
        {
            add => _inner.Changed += value;
            remove => _inner.Changed -= value;
        }

        public void Update(Func<WadToolSettings, WadToolSettings> change)
        {
            if (!MergeAgentBridgeOnNextUpdate)
            {
                _inner.Update(change);

                return;
            }

            MergeAgentBridgeOnNextUpdate = false;
            _inner.Update(current => change(current with { AgentBridgeEnabled = true }));
        }

        public WadToolSettings? ReadPersisted()
            => _inner.ReadPersisted();

        public void Flush()
            => _inner.Flush();
    }

    private sealed class AgentConnection : IAsyncDisposable
    {
        private readonly NamedPipeClientStream _pipe;

        private AgentConnection(McpClient client, NamedPipeClientStream pipe)
        {
            Client = client;
            _pipe = pipe;
        }

        public McpClient Client { get; }

        public static async Task<AgentConnection> ConnectAsync(string pipeName, CancellationToken token)
        {
            NamedPipeClientStream pipe = UserPipeOperations.CreateClient(pipeName);

            await pipe.ConnectAsync(5000, token);

            return new AgentConnection(await McpClient.CreateAsync(new StreamClientTransport(pipe, pipe), cancellationToken: token), pipe);
        }

        public async ValueTask DisposeAsync()
        {
            await Client.DisposeAsync();
            await _pipe.DisposeAsync();
        }
    }
}
