#nullable enable

using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using Nickelony.Toolkit.Commands;
using Nickelony.Toolkit.MessageBox;
using Nickelony.Toolkit.UserPipes;
using System;
using System.IO;
using System.IO.Pipes;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Threading;
using TestSupport;
using TombLib.Theming.Wpf;
using TombLib.Wad;
using TombLib.Workbench.AgentBridge;
using TombLib.Workbench.Wpf.AgentBridge;
using TombLib.WPF.Services;
using TombLib.WPF.Services.Abstract;
using WadTool.Agent;
using WadTool.Commands;
using WadTool.Features.Dialogs.Options;
using WadTool.Features.Main;
using WadTool.Services;
using WadTool.Settings;

namespace WadTool.Tests;

/// <summary>
/// The switch of the agent bridge when several windows and tools share the agent settings of the suite (the file is the truth), the questions that the user answers outside a command run,
/// the retry of a window that should serve, and the page of the agents in the Options window.
/// </summary>
[TestClass]
[DoNotParallelize]
public class WadToolAgentSwitchTests
{
    private static readonly TimeSpan s_timeout = TimeSpan.FromSeconds(30);

    // The text that the agent reads when a run is refused because the user is busy; the runner of the Toolkit puts its own words before the message of the gate.
    private const string BusyRefusal = "The undo step could not start: WadTool is busy with a command, a dialog or an editor of the user. Nothing was changed: try again when it has ended.";
    private const string ClosedReason = "Agent access is off, the settings cannot be read, or the command runs only in Full control and the mode of WadTool is another. Nothing was changed.";
    private const string ClosedRefusal = "The undo step could not start: " + ClosedReason;
    private const string Run = """{"id":"lighting.toNormals","arguments":{"ids":[{"kind":"static","typeId":5}]}}""";

    [TestMethod]
    public void AnAgentIsRefusedAtItsNextCallWhenAnotherWindowTurnedTheBridgeOff_WithoutACooldown()
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost(agentEnabled: true);
            using var other = OpenOther(host);
            var controller = host.AgentController;

            AskBeforeEveryEdit(host, other);
            host.Wads.Destination = WadFixture.Create();
            controller.Start();

            Assert.IsTrue(controller.Bridge.IsRunning);

            string refusal = string.Empty;
            string again = string.Empty;

            Pump(Task.Run(async () =>
            {
                using var timeout = new CancellationTokenSource(s_timeout);
                await using var connection = await AgentConnection.ConnectAsync(host.PipeName, timeout.Token);

                // The user turns the bridge off in another window, which this window has not heard of (it does not watch the file in this test).
                SetEnabled(other, false);

                refusal = TextOf(await CallAsync(connection.Client, "run_command", Run, timeout.Token));

                // The file says on again: the next call goes through at once, with no cooldown.
                SetEnabled(other, true);

                again = TextOf(await CallAsync(connection.Client, "run_command", Run, timeout.Token));
            }));

            // The library words the answer of a prompt that threw: the agent is told that nothing ran and that a later call asks again, and not that the user refused. The plain text is logged.
            StringAssert.Contains(refusal, "A later call asks again", refusal);
            Assert.IsFalse(refusal.Contains("did not allow", StringComparison.OrdinalIgnoreCase), refusal);

            string[] log = host.LogSnapshot();

            Assert.IsTrue(
                log.Any(line => line.StartsWith("Error: The approval callback", StringComparison.Ordinal) && line.Contains(ClosedReason, StringComparison.Ordinal)),
                "The library logs the refusal at Error level, with the plain text: " + string.Join(" || ", log));
            Assert.IsFalse(again.Contains("Agent access is off", StringComparison.Ordinal), again);
            Assert.IsFalse(again.StartsWith("Refused", StringComparison.Ordinal) || again.StartsWith("CoolingDown", StringComparison.Ordinal), "A refusal without a cooldown: " + again);
            Assert.AreEqual(1, host.Prompt.Requests.Count, "The user was asked once, at the call that went through.");
            Assert.AreEqual(WadMeshLightingType.Normals, host.Wads.Destination.Statics[new WadStaticId(5)].Mesh.LightingType, "The second call ran.");
            Assert.IsTrue(controller.Bridge.IsRunning, "The check changes no state: the pipe stays up between runs.");

            Pump(controller.StopAsync());
        });
    }

    [TestMethod]
    public void TheWindowThatServesStopsAsSoonAsTheFileSaysOff_WithoutAnyCallOfAnAgent()
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost(agentEnabled: true);
            using var other = OpenOther(host);
            var controller = host.AgentController;

            host.AgentSettings.StartWatching();
            controller.Start();

            Assert.IsTrue(controller.Bridge.IsRunning);

            SetEnabled(other, false);

            // The change of the file reaches the dispatcher, which reads the file again.
            for (int attempt = 0; attempt < 100 && controller.Bridge.IsRunning; attempt++)
                Pump(Task.Delay(100));

            Pump(controller.WhenIdle);

            Assert.IsFalse(controller.Bridge.IsRunning, "The watcher of the file stopped the bridge.");
            Assert.IsFalse(host.AgentSettings.Get(AgentTools.WadToolId).Enabled);
        });
    }

    [TestMethod]
    public void TheRecentFilesAndTheOtherWritesGiveBackWhatTheStoreMergedWithoutLosingTheEditsOfTheSession()
    {
        using var folder = new TempFolder();
        var storeA = Open(folder);
        var storeB = Open(folder);
        var session = new WadToolSettingsSession(storeA);

        // Another window changed a setting in the file; this window has edited another setting in place and not saved it yet.
        storeB.Update(settings => settings with { RenderingItemFieldOfView = 60.0f });
        session.Configuration.Tool_AutoConsolidateTexturesOnCopy = true;

        Assert.AreNotEqual(60.0f, session.Configuration.RenderingItem_FieldOfView, "This window has not heard of it.");

        session.AddRecentFile(Path.Combine(folder.Path, "a.wad2"));

        Assert.AreEqual(60.0f, session.Configuration.RenderingItem_FieldOfView, "The merge was copied back, so Options shows what is in effect.");
        Assert.IsTrue(session.Configuration.Tool_AutoConsolidateTexturesOnCopy, "The edit of the session is still there.");
        Assert.IsTrue(storeA.Current.AutoConsolidateTexturesOnCopy, "And it was written first.");
    }

    [TestMethod]
    public void ATurnOnInOptionsWhoseWriteFailsStaysOff_AndTheUserIsTold()
    {
        StaUiThread.Run(() =>
        {
            using var themes = ThemingTestHost.Create();
            using var host = new WadToolTestHost();
            using var other = OpenOther(host);

            // The file exists, so it can be held.
            SetEnabled(other, false);

            var viewModel = CreateOptions(host, themes);

            viewModel.Agents!.IsEnabled = true;

            // The file is held, so the write of the choice fails.
            using (new FileStream(host.AgentSettingsFile, FileMode.Open, FileAccess.Read, FileShare.Read))
                viewModel.OkCommand.ExecuteAsync(null).GetAwaiter().GetResult();

            Assert.IsFalse(host.AgentSettings.Get(AgentTools.WadToolId).Enabled, "The bridge stays off.");
            Assert.AreEqual(1, host.Messages.Errors.Count, "The user is told that the switch was not saved.");
            Assert.IsFalse(host.Provider.GetRequiredService<AgentToolSwitch>().IsAllowed());

            // With the file free, the same choice is written first and then counts.
            viewModel = CreateOptions(host, themes);
            viewModel.Agents!.IsEnabled = true;
            viewModel.OkCommand.ExecuteAsync(null).GetAwaiter().GetResult();

            Assert.AreEqual(AgentSwitchState.On, other.ReadSwitch(AgentTools.WadToolId));
            Assert.IsTrue(host.Provider.GetRequiredService<AgentToolSwitch>().IsAllowed());
            Assert.AreEqual(1, host.Messages.Errors.Count);
        });
    }

    [TestMethod]
    public void ARunThatWasApprovedWhileOnIsRefusedAfterAnotherWindowWritesOff_AndAQueryIsNotFound()
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost(agentEnabled: true);
            using var other = OpenOther(host);
            var controller = host.AgentController;

            AskBeforeEveryEdit(host, other);
            host.Wads.Destination = WadFixture.Create();
            controller.Start();

            string first = string.Empty;
            string second = string.Empty;
            string query = string.Empty;

            Pump(Task.Run(async () =>
            {
                using var timeout = new CancellationTokenSource(s_timeout);
                await using var connection = await AgentConnection.ConnectAsync(host.PipeName, timeout.Token);

                // On: the question is asked once and the run goes through; a query is answered without a question.
                first = TextOf(await CallAsync(connection.Client, "run_command", Run, timeout.Token));
                Assert.IsTrue(TextOf(await CallAsync(connection.Client, "query_command", """{"id":"wad.info"}""", timeout.Token)).Contains("destination", StringComparison.Ordinal));

                // The other window writes off. The command was allowed for the session, but the file is read again at every run.
                SetEnabled(other, false);

                second = TextOf(await CallAsync(connection.Client, "run_command", Run, timeout.Token));
                query = TextOf(await CallAsync(connection.Client, "query_command", """{"id":"wad.info"}""", timeout.Token));
            }));

            Assert.IsFalse(first.StartsWith("Refused", StringComparison.Ordinal) || first.StartsWith("Failed", StringComparison.Ordinal), first);
            StringAssert.Contains(second, ClosedReason, "The run is refused with the plain message.");
            StringAssert.StartsWith(query, "NotFound", "A query is refused as well: it passes the same check.");
            Assert.AreEqual(1, host.Prompt.Requests.Count, "Asked once, before the first run of the action; the query asked nothing.");
            Assert.IsTrue(controller.Bridge.IsRunning, "The pipe stays up between runs.");

            Pump(controller.StopAsync());
        });
    }

    [TestMethod]
    public void TheGateRefusesARunWhenTheFileSaysOff_WithoutAnyHelpOfTheApprovalQuestion()
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost(agentEnabled: true);
            using var other = OpenOther(host);
            var agent = host.Host.CreateRunner(host.Provider.GetRequiredService<AgentRunGuard>().Begin);
            var wad = WadFixture.Create();

            host.Wads.Destination = wad;
            SetEnabled(other, false);

            var result = agent.RunAsync(CommandRunRequest.Create(WadToolCommandIds.ObjectRemove, new RemoveObjectsArguments([new(WadObjectIdArgument.Static, 5)]))).GetAwaiter().GetResult();

            Assert.AreEqual(CommandRunOutcome.Failed, result.Outcome);
            Assert.AreEqual(ClosedRefusal, result.Message);
            Assert.IsTrue(wad.Statics.ContainsKey(new WadStaticId(5)), "Nothing changed.");
            Assert.IsTrue(host.AgentSettings.Get(AgentTools.WadToolId).Enabled, "The refusal changes no state: the watcher and the activation follow the file.");
        });
    }

    [TestMethod]
    public void ABatchOfAnAgentIsOneStepNamedForTheAgent_AndABatchThatDoesNotCompleteChangesNothing()
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost(agentEnabled: true);
            var guard = host.Provider.GetRequiredService<AgentRunGuard>();
            var agent = host.Host.CreateRunner(guard.Begin, _ => guard.BeginBatch());
            var wad = WadFixture.Create();

            host.Wads.Destination = wad;

            var kept = RunBatch(agent, new CommandBatchRequest(
            [
                CommandRunRequest.Create(WadToolCommandIds.ObjectRemove, new RemoveObjectsArguments([new(WadObjectIdArgument.Static, 5)])),
                CommandRunRequest.Create(WadToolCommandIds.ObjectRemove, new RemoveObjectsArguments([new(WadObjectIdArgument.Moveable, 35)]))
            ])
            { Title = "Clear the cellar" });

            Assert.AreEqual(CommandRunOutcome.Completed, kept.Outcome, kept.Message);
            Assert.IsFalse(wad.Statics.ContainsKey(new WadStaticId(5)));
            Assert.IsFalse(wad.Moveables.ContainsKey(new WadMoveableId(35)));
            Assert.AreEqual(1, host.History.UndoDescriptions.Count, "The batch is one undo step.");
            Assert.AreEqual("Agent: Clear the cellar", host.History.NextUndoDescription);

            // The undo of the user keeps no step of its own, so the batch ends before it and takes back the removal before it.
            var ended = RunBatch(agent, new CommandBatchRequest(
            [
                CommandRunRequest.Create(WadToolCommandIds.ObjectRemove, new RemoveObjectsArguments([new(WadObjectIdArgument.Moveable, 37)])),
                new CommandRunRequest("edit.undo")
            ]));

            Assert.AreNotEqual(CommandRunOutcome.Completed, ended.Outcome);
            Assert.AreEqual(CommandBatchRevertOutcome.Reverted, ended.Revert, ended.Message);
            Assert.IsTrue(wad.Moveables.ContainsKey(new WadMoveableId(37)), "The removal was taken back.");
            Assert.AreEqual(1, host.History.UndoDescriptions.Count, "The batch that did not complete left no step.");
            Assert.IsFalse(host.History.CanRedo);

            foreach (string id in WadToolAgentRules.CommandIds)
            {
                Assert.IsTrue(host.Host.Catalog.TryGetDescriptor(id, out CommandDescriptor? descriptor), id);
                Assert.AreEqual(!WadToolAgentDefinition.CannotBeUndone.Contains(id), host.Host.CanRunInBatch(descriptor), id + ": a batch cannot hold what no undo step takes back.");
            }
        });
    }

    [TestMethod]
    public void AnUnrelatedWriteOfAnotherToolKeepsTheServingWindowServing()
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost(agentEnabled: true);
            using var other = OpenOther(host);
            var controller = host.AgentController;

            host.AgentSettings.StartWatching();
            controller.Start();

            // The change is the only one of the test, so the event says that the watcher read it.
            var read = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

            host.AgentSettings.Changed += (_, _) => read.TrySetResult();
            _ = other.Update(AgentTools.SoundToolId, static current => current with { Enabled = true, Mode = AgentMode.FullControl });
            Pump(read.Task);

            // The controller hears the same change; whatever it does about it is on its way by then and is given time to show.
            Pump(Task.Delay(300));

            Assert.IsTrue(controller.Bridge.IsRunning, "The file still says on for WadTool.");
            Assert.AreEqual(AgentMode.FullControl, host.AgentSettings.Get(AgentTools.SoundToolId).Mode, "The watcher read the change of the other tool.");
            Assert.AreEqual(AgentMode.Auto, host.AgentSettings.Get(AgentTools.WadToolId).Mode);

            Pump(controller.StopAsync());
        });
    }

    [TestMethod]
    public void TheQuestionIsRefusedWithAThrowAndNoCooldown_AndAnAnswerOfYesCountsOnlyWhileTheFileStillSaysOn()
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost(agentEnabled: true);
            using var other = OpenOther(host);
            var guard = host.Provider.GetRequiredService<AgentRunGuard>();
            var text = host.Provider.GetRequiredService<ILocalizationService>();
            var request = new AgentApprovalRequest("object.remove", "Remove objects", null, "client", null);
            string plain = text["~WadToolCommands.AgentClosed"];

            // The file says off: the question is not asked, and the refusal is an exception (no cooldown), with the plain text.
            SetEnabled(other, false);

            var prompt = guard.Wrap(host.Prompt);
            var refused = Assert.ThrowsException<AgentCallRefusedException>(() => prompt.AskAsync(request, CancellationToken.None).GetAwaiter().GetResult());

            Assert.AreEqual(plain, refused.Message);
            Assert.AreEqual(0, host.Prompt.Requests.Count);

            // The user answers yes, and the file goes off while the box is open: the yes does not count.
            SetEnabled(other, true);

            var turnsOff = new HookPrompt(() => SetEnabled(other, false));
            var late = Assert.ThrowsException<AgentCallRefusedException>(() => guard.Wrap(turnsOff).AskAsync(request, CancellationToken.None).GetAwaiter().GetResult());

            Assert.AreEqual(plain, late.Message);
            Assert.AreEqual(1, turnsOff.Asked, "The question was asked while the file said on.");

            // A no stays a no: it is the user's answer, with the cooldown of the library.
            SetEnabled(other, true);

            var denies = new HookPrompt(static () => { }) { Decision = AgentApprovalDecision.Deny };

            Assert.AreEqual(AgentApprovalDecision.Deny, guard.Wrap(denies).AskAsync(request, CancellationToken.None).GetAwaiter().GetResult());
        });
    }

    [TestMethod]
    public void TheControllerDoesNotOpenThePipeWhileTheFileCannotBeRead_AndOpensItWhenTheWindowIsActivatedLater()
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost(agentEnabled: true);
            var controller = host.AgentController;

            // The settings say on, and the file cannot be read at the start (another program holds it).
            using (new FileStream(host.AgentSettingsFile, FileMode.Open, FileAccess.Read, FileShare.None))
            {
                controller.Start();
                Settle(controller);

                Assert.IsFalse(controller.Bridge.IsRunning, "The file does not clearly say on: nothing serves.");
                Assert.IsFalse(WadToolAgentBridgeTests.PipeAcceptsConnections(host.PipeName));
            }

            controller.NotifyActivated();
            Settle(controller);

            Assert.IsTrue(controller.Bridge.IsRunning, "The file says on now and this window is activated: the pipe opens.");
            Assert.AreEqual(0, host.Messages.Errors.Count);

            Pump(controller.StopAsync());
        });
    }

    [TestMethod]
    public void TheBridgeOfTheHostAsksThroughTheChecksOfTheGuardAndTheRegisteredPrompt()
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost(agentEnabled: true);
            using var other = OpenOther(host);
            var bridge = host.Provider.GetRequiredService<AgentBridgeHost>();
            var prompt = typeof(AgentBridgeHost).GetField("_prompt", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(bridge) as IAgentApprovalPrompt;
            var request = new AgentApprovalRequest("object.remove", "Remove objects", null, "client", null);

            Assert.IsNotNull(prompt, "The bridge has a question to ask.");

            Task<AgentApprovalDecision> asking = prompt.AskAsync(request, CancellationToken.None);

            Pump(asking);
            Assert.AreEqual(1, host.Prompt.Requests.Count, "The question that is asked is the registered one.");

            SetEnabled(other, false);

            Assert.ThrowsException<AgentCallRefusedException>(() => prompt.AskAsync(request, CancellationToken.None).GetAwaiter().GetResult(), "The checks of the guard stand in front of it.");
            Assert.AreEqual(1, host.Prompt.Requests.Count);
        });
    }

    [TestMethod]
    public void TheOptionsDialogDoesNotWriteBackTheAgentValuesItShowedWhenAnotherWindowChangedThemMeanwhile()
    {
        StaUiThread.Run(() =>
        {
            using var themes = ThemingTestHost.Create();

            // The dialog showed off; another window turned the bridge on and this window read it. The user changes the field of view only.
            using (var host = new WadToolTestHost())
            using (var other = OpenOther(host))
            {
                var viewModel = CreateOptions(host, themes);

                SetEnabled(other, true);
                host.AgentSettings.Reload();

                Item(viewModel, nameof(Configuration.RenderingItem_FieldOfView)).Value = 60.0;
                viewModel.OkCommand.ExecuteAsync(null).GetAwaiter().GetResult();

                Assert.IsTrue(host.AgentSettings.Get(AgentTools.WadToolId).Enabled, "The user changed the field of view, not the bridge: it stays on.");
                Assert.AreEqual(AgentSwitchState.On, other.ReadSwitch(AgentTools.WadToolId));
                Assert.AreEqual(60.0f, host.Session.Store.Current.RenderingItemFieldOfView, "The change of the user was written.");
            }

            // The dialog showed on; another window turned it off. The user chooses Full control, and not the switch: the switch of the other window stands.
            using (var host = new WadToolTestHost(agentEnabled: true))
            using (var other = OpenOther(host))
            {
                var viewModel = CreateOptions(host, themes);

                SetEnabled(other, false);
                host.AgentSettings.Reload();

                viewModel.Agents!.IsFullControl = true;
                viewModel.OkCommand.ExecuteAsync(null).GetAwaiter().GetResult();

                Assert.IsFalse(host.AgentSettings.Get(AgentTools.WadToolId).Enabled, "The stale switch is not written back: the other window's choice stands.");
                Assert.AreEqual(AgentMode.FullControl, host.AgentSettings.Get(AgentTools.WadToolId).Mode, "The change of the user was written.");
            }

            // The user turns the switch off themselves, in the same dialog that showed it on: that is a change.
            using (var host = new WadToolTestHost(agentEnabled: true))
            {
                var viewModel = CreateOptions(host, themes);

                viewModel.Agents!.IsEnabled = false;
                viewModel.OkCommand.ExecuteAsync(null).GetAwaiter().GetResult();

                Assert.IsFalse(host.AgentSettings.Get(AgentTools.WadToolId).Enabled);
            }
        });
    }

    [TestMethod]
    public void AnAgentRunIsRefusedWhileTheUserAnswersTheQuestionOfTheClose()
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost(agentEnabled: true);
            var shell = host.Provider.GetRequiredService<WadToolShell>();
            var agent = host.Host.CreateRunner(host.Provider.GetRequiredService<AgentRunGuard>().Begin);
            var wad = WadFixture.Create();
            CommandRunResult? during = null;

            host.Wads.Destination = wad;
            host.Wads.MarkUnsaved();
            host.Dialogs.SaveAnswer = MessageBoxOutcome.No;
            host.Dialogs.OnAsked = request =>
            {
                if (request == nameof(IWadFilePrompts.AskToSaveChanges))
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
            using var host = new WadToolTestHost(agentEnabled: true);
            var agent = host.Host.CreateRunner(host.Provider.GetRequiredService<AgentRunGuard>().Begin);
            var wad = WadFixture.Create();
            var source = WadFixture.CreateSource();
            CommandRunResult? during = null;

            source.Add(new WadMoveableId(37), wad.Moveables[new WadMoveableId(37)]);
            host.Wads.Destination = wad;
            host.Wads.Source = source;
            host.Wads.MarkSaved();
            host.SelectInTree(WadArea.Source, [new WadMoveableId(37)]);
            host.Dialogs.ReplaceAnswers.Enqueue(MessageBoxOutcome.Yes);
            host.Dialogs.OnAsked = request =>
            {
                if (request == nameof(IWadObjectPrompts.AskReplaceOccupiedSlot))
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

            host.Wads.Destination = WadFixture.Create();
            host.Workspace.MainSelection = new MainSelection { WadArea = WadArea.Destination, Id = new WadStaticId(5) };

            shell.RemoveObjects([new WadMoveableId(37)]);

            Assert.AreEqual(new WadStaticId(5), host.Workspace.MainSelection?.Id, "Another object was removed: the selection stays.");

            host.Workspace.MainSelection = new MainSelection { WadArea = WadArea.Source, Id = new WadStaticId(5) };
            shell.RemoveObjects([new WadStaticId(5)]);

            Assert.AreEqual(WadArea.Source, host.Workspace.MainSelection?.WadArea, "The selection in the source tree is not the destination object.");

            host.Workspace.MainSelection = new MainSelection { WadArea = WadArea.Destination, Id = new WadStaticId(6) };
            shell.AssignId(new WadStaticId(6), new WadStaticId(60));

            Assert.AreEqual(new WadStaticId(60), host.Workspace.MainSelection?.Id, "The selected object moved, and the selection follows it.");

            shell.RemoveObjects([new WadStaticId(60)]);

            Assert.IsNull(host.Workspace.MainSelection, "The selected object left.");
        });
    }

    [TestMethod]
    public void AFileThatGoesOffWhileTheQuestionWaitsForTheUserIsRefusedBeforeAnyBoxIsShown()
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost(agentEnabled: true);
            using var other = OpenOther(host);
            var activity = host.Provider.GetRequiredService<UserRunActivity>();
            var text = host.Provider.GetRequiredService<ILocalizationService>();
            var prompt = host.Provider.GetRequiredService<AgentRunGuard>().Wrap(host.Prompt);
            var request = new AgentApprovalRequest("object.remove", "Remove objects", null, "client", null);
            var user = activity.BeginUserRun();

            // The file says on at the start, so the first check passes and the question waits for the user.
            var asking = prompt.AskAsync(request, CancellationToken.None);

            Pump(Task.Delay(300));
            Assert.IsFalse(asking.IsCompleted, "The question waits for the user.");

            SetEnabled(other, false);
            user.Dispose();

            var refused = Assert.ThrowsException<AgentCallRefusedException>(() => Pump(asking));

            Assert.AreEqual(text["~WadToolCommands.AgentClosed"], refused.Message);
            Assert.AreEqual(0, host.Prompt.Requests.Count, "The check after the wait refused before any box was shown.");
        });
    }

    [TestMethod]
    public void NoBoxIsShownWhileTheUserIsBusy_AndTheQuestionComesAfterwards()
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost(agentEnabled: true);
            var activity = host.Provider.GetRequiredService<UserRunActivity>();
            var prompt = host.Provider.GetRequiredService<AgentRunGuard>().Wrap(host.Prompt);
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
            using var first = new WadToolTestHost(agentEnabled: true);
            using var second = new WadToolTestHost(agentBridgeName: first.AgentBridgeName, agentSettingsFile: first.AgentSettingsFile);
            var running = first.AgentController;
            var waiting = second.AgentController;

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
    public void TheStopOfTheStatusAsksBeforeEveryEditFromNowOnAndListensAgain_ButNotWhenTheFileSaysOffWhileThePipeCloses()
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost(agentEnabled: true);
            using var other = OpenOther(host);
            var controller = host.AgentController;

            controller.Start();

            // Another window chooses Full control, which this window has not heard of (it does not watch the file in this test).
            Assert.IsTrue(other.Update(AgentTools.WadToolId, static current => current with { Mode = AgentMode.FullControl }).IsSaved, "The test wrote the file.");

            Pump(controller.StopAgentsAsync());

            Assert.IsTrue(controller.Bridge.IsRunning, "The switch is on, so the bridge listens again.");
            Assert.AreEqual(AgentMode.AskBeforeEveryEdit, other.ReadFresh(AgentTools.WadToolId)?.Mode, "The Stop set WadTool to ask before every edit in the file.");

            // The switch goes off in another window: the Stop closes the pipe and does not open it again, although this window still thinks it is on.
            SetEnabled(other, false);
            Pump(controller.StopAgentsAsync());

            Assert.IsFalse(controller.Bridge.IsRunning, "The file says off, so the pipe stays closed.");

            Pump(controller.StopAsync());
        });
    }

    [TestMethod]
    public void AStartIsTheUsersRequestOnlyWhenTheUserTurnedTheSwitchOnInThisWindow()
    {
        StaUiThread.Run(() =>
        {
            using var first = new WadToolTestHost(agentEnabled: true);
            using var second = new WadToolTestHost(agentBridgeName: first.AgentBridgeName);
            using var other = OpenOther(second);
            using var themes = ThemingTestHost.Create();
            var running = first.AgentController;
            var blocked = second.AgentController;

            running.Start();
            blocked.Start();

            // Another tool turns WadTool on in the file of the second window: its start fails (the name is in use), and it is not a request of this user here, so no box is shown.
            SetEnabled(other, true);
            second.AgentSettings.Reload();
            Settle(blocked);

            Assert.IsTrue(second.AgentSettings.Get(AgentTools.WadToolId).Enabled);
            Assert.AreEqual(0, second.Messages.Errors.Count, "It is not a request of the user, so no box is shown for the start that fails.");

            // Now the user turns the switch on in Options of a window where the bridge is off: that start is theirs, and its failure is shown.
            using var third = new WadToolTestHost(agentBridgeName: first.AgentBridgeName);
            var thirdController = third.AgentController;
            var thirdOptions = CreateOptions(third, themes);

            thirdController.Start();
            thirdOptions.Agents!.IsEnabled = true;
            thirdOptions.OkCommand.ExecuteAsync(null).GetAwaiter().GetResult();
            Settle(thirdController);

            Assert.AreEqual(1, third.Messages.Errors.Count, "The user asked for it, and the name is in use.");

            // The menu switch is the user's request as well.
            using var fourth = new WadToolTestHost(agentBridgeName: first.AgentBridgeName);
            var fourthController = fourth.AgentController;

            fourthController.Start();
            fourth.Provider.GetRequiredService<AgentSwitchViewModel>().IsOn = true;
            Settle(fourthController);

            Assert.AreEqual(1, fourth.Messages.Errors.Count, "The click on the menu asked for the start.");

            Pump(running.StopAsync());
        });
    }

    [TestMethod]
    public void TheApprovalBoxSpeaksTheLanguageOfTheProgram_AndNamesTheCommandAndTheClient()
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost(useRealPrompt: true);
            var controller = host.AgentController;
            var prompt = host.Provider.GetRequiredService<IAgentApprovalPrompt>() as AgentApprovalPrompt;

            Assert.IsNotNull(prompt);
            controller.Start();

            Assert.IsNotNull(prompt.Texts, "The controller gave the prompt its texts.");
            Assert.AreEqual("AI agent request", prompt.Texts.Caption);
            Assert.IsFalse(string.IsNullOrEmpty(prompt.Texts.AllowAll), "The prompt offers to allow every listed command for the session.");

            string text = prompt.Texts.FormatMessage(new AgentApprovalRequest("object.remove", "Remove objects", "Removes objects.", "some client", "{\"ids\":[]}"));

            StringAssert.Contains(text, "object.remove");
            StringAssert.Contains(text, "some client");
            StringAssert.Contains(text, "WadTool");

            // A batch of twenty edits that run without a question, and behind them the one that the question is about.
            AgentApprovalBatchCommand[] commands =
            [
                .. Enumerable.Range(1, 20).Select(static i => new AgentApprovalBatchCommand(i, "object.rename", "Rename", null, NeedsApproval: false)),
                new AgentApprovalBatchCommand(21, "object.remove", "Remove objects", "{\"ids\":[1]}", NeedsApproval: true, EffectText: "It removes one object.")
            ];

            string batch = prompt.Texts.FormatMessage(new AgentApprovalRequest("object.remove", "Remove objects", null, "some client", null) { Batch = new AgentApprovalBatch(null, true, commands) });
            int asking = batch.IndexOf("21. Remove objects (object.remove): {\"ids\":[1]}" + Environment.NewLine + "It removes one object.", StringComparison.Ordinal);

            Assert.IsTrue(asking >= 0 && asking < batch.IndexOf("1. Rename (object.rename)", StringComparison.Ordinal), batch);
            StringAssert.Contains(batch, "... and 1 more.");
        });
    }

    private static OptionsWindowViewModel CreateOptions(WadToolTestHost host, AppThemeService themes)
    {
        var controller = host.AgentController;
        var agents = new AgentToolOptionsViewModel(controller.Settings, controller.Tool, controller.Permissions, new LocalizationService(), host.Provider.GetRequiredService<AgentBridgeUserRequest>());

        return new(host.Session, localizationService: host.Provider.GetRequiredService<ILocalizationService>(), themes: themes, agents: agents, messages: host.Messages);
    }

    private static OptionItem Item(OptionsWindowViewModel viewModel, string configName)
        => viewModel.Tabs.SelectMany(static tab => tab.AllItems).First(item => item.ConfigName == configName);

    private static WadToolSettingsStore Open(TempFolder folder)
        => WadToolSettingsStore.Open(Path.Combine(folder.Path, "WadToolSettings.json"), static () => new WadToolSettings());

    // Another window or tool of the suite: a store of its own over the agent settings file of the host.
    private static SuiteAgentSettingsStore OpenOther(WadToolTestHost host)
    {
        var store = new SuiteAgentSettingsStore(host.AgentSettingsFile);

        store.Load();

        return store;
    }

    private static void SetEnabled(SuiteAgentSettingsStore store, bool enabled)
        => Assert.IsTrue(store.Update(AgentTools.WadToolId, current => current with { Enabled = enabled }).IsSaved, "The test wrote the file.");

    // Auto, the mode of a switch that was just turned on, runs the listed edits without a question; a test of the question chooses the mode that asks.
    private static void AskBeforeEveryEdit(WadToolTestHost host, SuiteAgentSettingsStore other)
    {
        Assert.IsTrue(other.Update(AgentTools.WadToolId, static current => current with { Mode = AgentMode.AskBeforeEveryEdit }).IsSaved, "The test wrote the file.");
        host.AgentSettings.Reload();
    }

    // The batch runs from the pool, as the bridge runs it, while the thread of the test pumps the messages of the UI thread that runs the commands.
    private static CommandBatchResult RunBatch(CommandRunner runner, CommandBatchRequest batch)
    {
        Task<CommandBatchResult> running = Task.Run(() => runner.RunBatchAsync(batch));

        Pump(running);

        return running.Result;
    }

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

    private static void Settle(AgentToolController controller)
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

    // An approval question that does something while the user reads it, and then answers.
    private sealed class HookPrompt(Action whileAsked) : IAgentApprovalPrompt
    {
        public AgentApprovalDecision Decision { get; set; } = AgentApprovalDecision.AllowOnce;

        public int Asked { get; private set; }

        public Task<AgentApprovalDecision> AskAsync(AgentApprovalRequest request, CancellationToken cancellationToken)
        {
            Asked++;
            whileAsked();

            return Task.FromResult(Decision);
        }
    }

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
