using System.IO;
using Nickelony.Toolkit.Commands;
using TombLib.Workbench.AgentBridge;

namespace TombLib.Workbench.Tests.AgentBridge;

/// <summary>
/// The guard in front of the actions of an agent: the switch and the mode of the tool in the settings file and the work of the user refuse a run, a run that passes is marked as the agent's (the author of
/// its undo step), and the approval question waits for the run of the user to end and is never asked once the switch went off.
/// </summary>
[TestClass]
public class AgentRunGuardTests
{
    private const string Closed = "closed";
    private const string Busy = "busy";

    private static readonly CommandDescriptor s_action = CommandDescriptor.CreateWithoutResult("rooms.rename", CommandKind.Action, (_, _) => Task.CompletedTask);
    private static readonly CommandDescriptor s_undo = CommandDescriptor.CreateWithoutResult("edit.undo", CommandKind.Action, (_, _) => Task.CompletedTask);

    private string _folder = string.Empty;
    private SuiteAgentSettingsStore? _store;

    [TestInitialize]
    public void CreateFolder()
    {
        _folder = Path.Combine(Path.GetTempPath(), "agent-guard-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_folder);
        _store = new SuiteAgentSettingsStore(Path.Combine(_folder, "AgentSettings.json"));
        _store.Load();
    }

    [TestCleanup]
    public void DeleteFolder()
    {
        _store?.Dispose();

        if (Directory.Exists(_folder))
            Directory.Delete(_folder, recursive: true);
    }

    [TestMethod]
    public void ARunOfTheUserRefusesTheAgent_AndARunThatPassesIsTheAgentsAndIsNotCountedAsTheUsers()
    {
        var activity = new UserRunActivity();
        AgentRunGuard guard = CreateGuard(activity, switchOn: true);

        using (activity.Begin(s_action))
        {
            var refused = Assert.ThrowsException<AgentCallRefusedException>(() => guard.Begin(s_action));

            Assert.AreEqual(Busy, refused.Message);
        }

        Assert.IsFalse(AgentRunOrigin.IsAgentRun);
        Assert.AreEqual(AgentRunOrigin.UserAuthor, AgentRunOrigin.UndoAuthor);

        using (guard.Begin(s_action))
        {
            Assert.IsTrue(AgentRunOrigin.IsAgentRun);
            Assert.AreEqual(AgentRunOrigin.AgentAuthor, AgentRunOrigin.UndoAuthor, "The undo step of the run records the agent.");
            Assert.IsNull(activity.Begin(s_action), "The run of an agent is not a run of the user, so the agent never blocks itself.");
            Assert.IsFalse(activity.IsUserRunInProgress);
        }

        Assert.IsFalse(AgentRunOrigin.IsAgentRun, "The mark ends with the run.");
    }

    [TestMethod]
    public void TheGateRefusesWhileTheSwitchIsOff_WhileTheToolSaysTheUserIsBusy_OrOutsideFullControlForACommandOnlyItReaches()
    {
        var activity = new UserRunActivity();
        bool modal = false;
        AgentRunGuard off = CreateGuard(activity, switchOn: false);

        Assert.AreEqual(Closed, Assert.ThrowsException<AgentCallRefusedException>(() => off.Begin(s_action)).Message);

        AgentRunGuard on = CreateGuard(activity, switchOn: true, () => modal);

        modal = true;
        Assert.AreEqual(Busy, Assert.ThrowsException<AgentCallRefusedException>(() => on.Begin(s_action)).Message, "A dialog that no run counts is work of the user too.");

        modal = false;
        on.Begin(s_action)?.Dispose();

        Assert.AreEqual(Closed, Assert.ThrowsException<AgentCallRefusedException>(() => on.Begin(s_undo)).Message, "Only Full control reaches the undo of any step.");
        Assert.IsTrue(_store!.Update(AgentTools.TombEditorId, static current => current with { Mode = AgentMode.FullControl }).IsSaved);
        on.Begin(s_undo)?.Dispose();
    }

    [TestMethod]
    public void TheGateOfABatchRefusesWhileTheSwitchIsOffOrTheUserIsBusy_AndMarksTheBatchAsTheAgents()
    {
        var activity = new UserRunActivity();
        bool modal = false;

        Assert.AreEqual(Closed, Assert.ThrowsException<AgentCallRefusedException>(() => CreateGuard(activity, switchOn: false).BeginBatch()).Message);

        AgentRunGuard guard = CreateGuard(activity, switchOn: true, () => modal);

        using (activity.Begin(s_action))
            Assert.AreEqual(Busy, Assert.ThrowsException<AgentCallRefusedException>(guard.BeginBatch).Message);

        modal = true;
        Assert.AreEqual(Busy, Assert.ThrowsException<AgentCallRefusedException>(guard.BeginBatch).Message);

        modal = false;

        using (guard.BeginBatch())
            Assert.AreEqual(AgentRunOrigin.AgentAuthor, AgentRunOrigin.UndoAuthor, "The step of the batch records the agent.");

        Assert.IsFalse(AgentRunOrigin.IsAgentRun, "The mark ends with the batch.");
    }

    [TestMethod]
    public async Task TheQuestionWaitsForTheRunOfTheUser_AndIsNeverAskedOnceTheSwitchIsOff()
    {
        var activity = new UserRunActivity();
        var inner = new AgentBridgeTestKit.FakePrompt { Answer = static (_, _) => Task.FromResult(AgentApprovalDecision.AllowOnce) };
        IAgentApprovalPrompt prompt = CreateGuard(activity, switchOn: true).Wrap(inner);
        var request = new AgentApprovalRequest("rooms.rename", "Rename room", null, "client", null);

        Task<AgentApprovalDecision> waiting;

        using (activity.BeginUserRun())
        {
            waiting = prompt.AskAsync(request, CancellationToken.None);

            Assert.IsFalse(waiting.IsCompleted, "No box is put over the work of the user.");
            Assert.AreEqual(0, inner.Requests.Count);
        }

        Assert.AreEqual(AgentApprovalDecision.AllowOnce, await waiting.WaitAsync(TimeSpan.FromSeconds(10)));
        Assert.AreEqual(1, inner.Requests.Count);

        Assert.IsTrue(_store!.Update(AgentTools.TombEditorId, static current => current with { Enabled = false }).IsSaved);

        await Assert.ThrowsExceptionAsync<AgentCallRefusedException>(() => prompt.AskAsync(request, CancellationToken.None));
        Assert.AreEqual(1, inner.Requests.Count, "The user is not asked while the switch is off.");
    }

    private AgentRunGuard CreateGuard(UserRunActivity activity, bool switchOn, Func<bool>? isUserBusy = null)
    {
        SuiteAgentSettingsStore store = _store ?? throw new InvalidOperationException("The store is made before each test.");

        if (switchOn)
            Assert.IsTrue(store.Update(AgentTools.TombEditorId, static current => current with { Enabled = true }).IsSaved);

        var agentSwitch = new AgentToolSwitch(store, AgentTools.TombEditor, static () => AgentPermissionSet.FromCatalog([s_action, s_undo], [s_action.Id], [], [s_undo.Id]));

        return new AgentRunGuard(agentSwitch, activity, static () => Closed, static () => Busy, isUserBusy);
    }
}
