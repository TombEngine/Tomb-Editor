using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using Nickelony.Toolkit.Commands;
using Nickelony.Toolkit.UserPipes;
using System.IO;
using TombLib.Workbench.AgentBridge;
using TombLib.Workbench.AgentBridge.Instances;
using TombLib.Workbench.Commands;
using TombLib.Workbench.DependencyInjection;

namespace TombLib.Workbench.Tests.AgentBridge;

/// <summary>
/// The bridge end to end: a stock MCP client connects over the pipe the way an agent does through the relay, and the tests check
/// that the allow rule and the approval are enforced and that the bridge is off until it is started.
/// </summary>
[TestClass]
public class AgentBridgeHostTests
{
    [TestMethod]
    public async Task TheBridgeIsOffByDefaultAndRegisteringItStartsNothing()
    {
        string name = $"t{Guid.NewGuid():N}"[..20];
        var services = new ServiceCollection();

        services
            .AddWorkbenchCommands()
            .AddAgentBridge(static _ => AgentAllowRule.None, _ => new AgentBridgeOptions { Name = name })
            .AddSingleton<IAgentApprovalPrompt>(new AgentBridgeTestKit.FakePrompt());

        await using ServiceProvider provider = services.BuildServiceProvider();

        var host = provider.GetRequiredService<AgentBridgeHost>();

        Assert.IsFalse(host.IsRunning);
        Assert.IsNull(host.Name);
        Assert.IsFalse(UserPipeOperations.IsServed(UserPipeOperations.PipeName("nmcp", name)), "No pipe exists until the bridge is started.");

        await host.DisposeAsync();
    }

    [TestMethod]
    public async Task StartRefusesWithoutAnApprovalPromptSoNothingIsServedUnattended()
    {
        await using var kit = new AgentBridgeTestKit(withPrompt: false);

        AgentBridgeStartResult result = kit.Host.Start();

        Assert.AreEqual(AgentBridgeStartOutcome.NoApprovalPrompt, result.Outcome);
        Assert.IsFalse(result.IsRunning);
        Assert.IsNull(result.Message, "The text for the user is the studio's, made from the outcome.");
        Assert.IsFalse(kit.Host.IsRunning);
        Assert.IsFalse(UserPipeOperations.IsServed(kit.PipeName));
    }

    [TestMethod]
    public async Task StartRefusesWithoutAUiDispatcherSoNoCommandRunsOnABridgeThread()
    {
        await using var kit = new AgentBridgeTestKit(withDispatcher: false);

        AgentBridgeStartResult result = kit.Host.Start();

        Assert.AreEqual(AgentBridgeStartOutcome.NoUiDispatcher, result.Outcome);
        Assert.IsFalse(kit.Host.IsRunning);
        Assert.IsFalse(UserPipeOperations.IsServed(kit.PipeName));
    }

    [TestMethod]
    public async Task StartNamesAnOutOfRangeTimeLimitAsAnOptionAndNotAsAName()
    {
        await using var kit = new AgentBridgeTestKit(options: new AgentBridgeOptions { ApprovalTimeout = TimeSpan.Zero });

        Assert.AreEqual(AgentBridgeStartOutcome.InvalidOptions, kit.Host.Start().Outcome);
        Assert.IsFalse(kit.Host.IsRunning);
    }

    [TestMethod]
    public async Task StartWhileTheOldBridgeIsStillStoppingNeverReportsTheNameAsTaken()
    {
        await using var kit = new AgentBridgeTestKit();

        Assert.AreEqual(AgentBridgeStartOutcome.Started, kit.Host.Start().Outcome);

        Task stopping = kit.Host.StopAsync();
        AgentBridgeStartResult restart = kit.Host.Start();

        Assert.AreNotEqual(AgentBridgeStartOutcome.NameInUse, restart.Outcome);

        await stopping;

        if (!restart.IsRunning)
            Assert.AreEqual(AgentBridgeStartOutcome.StillStopping, restart.Outcome);

        Assert.AreEqual(AgentBridgeStartOutcome.Started, (await RestartAfterStopAsync(kit)).Outcome);
    }

    [TestMethod]
    public async Task DisposeStopsTheBridgeForAContainerThatIsDisposedSynchronously()
    {
        var kit = new AgentBridgeTestKit();

        Assert.AreEqual(AgentBridgeStartOutcome.Started, kit.Host.Start().Outcome);
        Assert.IsTrue(UserPipeOperations.IsServed(kit.PipeName));

        kit.Host.Dispose();

        Assert.IsFalse(kit.Host.IsRunning);
        Assert.IsFalse(UserPipeOperations.IsServed(kit.PipeName));

        await kit.DisposeAsync();
    }

    private static async Task<AgentBridgeStartResult> RestartAfterStopAsync(AgentBridgeTestKit kit)
    {
        await kit.Host.StopAsync();

        return kit.Host.Start();
    }

    [TestMethod]
    public async Task StartServesAPerUserPipeAndStopTakesItAway()
    {
        await using var kit = new AgentBridgeTestKit();
        int changes = 0;

        kit.Host.StateChanged += (_, _) => Interlocked.Increment(ref changes);

        Assert.AreEqual(AgentBridgeStartOutcome.Started, kit.Host.Start().Outcome);
        Assert.IsTrue(kit.Host.IsRunning);
        Assert.AreEqual(kit.Name, kit.Host.Name);
        Assert.IsTrue(UserPipeOperations.IsServed(kit.PipeName));
        StringAssert.StartsWith(kit.PipeName, "nmcp." + kit.Name + ".", "The pipe name carries a tag of the current user after the name.");
        Assert.IsTrue(kit.PipeName.Length > ("nmcp." + kit.Name + ".").Length);

        Assert.AreEqual(AgentBridgeStartOutcome.AlreadyRunning, kit.Host.Start().Outcome);

        await kit.Host.StopAsync();

        Assert.IsFalse(kit.Host.IsRunning);
        Assert.IsFalse(UserPipeOperations.IsServed(kit.PipeName));
        Assert.IsTrue(changes >= 2, "Starting and stopping each raise StateChanged.");

        await kit.Host.StopAsync();
    }

    [TestMethod]
    public async Task ARunningBridgeIsListedWithTheDocumentOfItsWindow_AndLeavesTheListWhenItStops()
    {
        var registry = new AgentInstanceRegistry(Path.Combine(Path.GetTempPath(), "agent-listing-" + Guid.NewGuid().ToString("N")));

        try
        {
            await using var kit = new AgentBridgeTestKit(options: new AgentBridgeOptions { Listing = new AgentInstanceListing(registry, AgentTools.TombIdeProjectsId) });

            kit.Host.Document = "/projects/cellar";

            Assert.AreEqual(0, registry.List().Count, "A bridge that is off is not listed.");

            kit.Host.Start();

            AgentInstance listed = registry.List().Single();

            Assert.AreEqual(kit.Name, listed.Bridge);
            Assert.AreEqual(AgentTools.TombIdeProjectsId, listed.ToolId);
            Assert.AreEqual("/projects/cellar", listed.Document);

            kit.Host.Document = "/projects/attic";

            Assert.AreEqual("/projects/attic", registry.List().Single().Document, "A change of the open file reaches the list at once.");

            await kit.Host.StopAsync();
            kit.Host.Document = "/projects/vault";

            Assert.AreEqual(0, registry.List().Count, "A stopped bridge leaves the list, and a change of the file while it is off lists nothing.");
        }
        finally
        {
            if (Directory.Exists(registry.Folder))
                Directory.Delete(registry.Folder, recursive: true);
        }
    }

    [TestMethod]
    public async Task StartNamesAProblemInsteadOfThrowing()
    {
        await using var first = new AgentBridgeTestKit();

        Assert.AreEqual(AgentBridgeStartOutcome.Started, first.Host.Start().Outcome);

        var second = new AgentBridgeHost(first.Commands, AgentAllowRule.None, first.Prompt, new AgentBridgeOptions { Name = first.Name });
        AgentBridgeStartResult taken = second.Start();

        Assert.AreEqual(AgentBridgeStartOutcome.NameInUse, taken.Outcome);

        var badName = new AgentBridgeHost(first.Commands, AgentAllowRule.None, first.Prompt, new AgentBridgeOptions { Name = "a name with spaces" });

        Assert.AreEqual(AgentBridgeStartOutcome.InvalidName, badName.Start().Outcome);
        Assert.IsFalse(badName.IsRunning);
    }

    [TestMethod]
    public async Task AgentsSeeOnlyTheListedCommandsAndNeverTheInteractiveOnes()
    {
        await using var kit = new AgentBridgeTestKit();

        kit.Host.Start();

        McpClient client = await kit.ConnectAsync();
        string listing = AgentBridgeTestKit.TextOf(await AgentBridgeTestKit.CallAsync(client, "list_commands"));

        StringAssert.Contains(listing, "doc.read");
        StringAssert.Contains(listing, "edit.insert");
        StringAssert.Contains(listing, "build.run");
        Assert.IsFalse(listing.Contains("file.delete", StringComparison.Ordinal), "A command that is not listed is not shown.");
        Assert.IsFalse(listing.Contains("agent.stop", StringComparison.Ordinal), "The commands that control the bridge are never shown.");
        Assert.IsFalse(listing.Contains("palette.commands", StringComparison.Ordinal), "An interactive command needs a user who is not there, even when the rule lists it.");
        Assert.AreEqual(0, kit.Prompt.Requests.Count, "Listing asks nothing.");
    }

    [TestMethod]
    public async Task AnUnlistedCommandIsNotFoundAndTheUserIsNeverAsked()
    {
        await using var kit = new AgentBridgeTestKit();

        kit.Prompt.Answer = static (_, _) => Task.FromResult(AgentApprovalDecision.AllowForSession);
        kit.Host.Start();

        McpClient client = await kit.ConnectAsync();
        var run = await AgentBridgeTestKit.CallAsync(client, "run_command", """{"id":"file.delete"}""");
        var agentStop = await AgentBridgeTestKit.CallAsync(client, "run_command", """{"id":"agent.stop"}""");
        var describe = await AgentBridgeTestKit.CallAsync(client, "describe_command", """{"id":"file.delete"}""");
        var interactive = await AgentBridgeTestKit.CallAsync(client, "run_command", """{"id":"palette.commands"}""");

        Assert.IsTrue(run.IsError ?? false);
        StringAssert.StartsWith(AgentBridgeTestKit.TextOf(run), "NotFound");
        StringAssert.StartsWith(AgentBridgeTestKit.TextOf(agentStop), "NotFound");
        StringAssert.StartsWith(AgentBridgeTestKit.TextOf(describe), "NotFound");
        StringAssert.StartsWith(AgentBridgeTestKit.TextOf(interactive), "Refused");
        Assert.AreEqual(0, kit.Prompt.Requests.Count, "A command the rule rejects is refused before any question.");
        Assert.AreEqual(0, kit.RunsOf("file.delete"));
        Assert.AreEqual(0, kit.RunsOf("agent.stop"));
        Assert.AreEqual(0, kit.RunsOf("palette.commands"));
    }

    [TestMethod]
    public async Task AListedCommandRunsOnlyAfterTheUserAllowsIt()
    {
        await using var kit = new AgentBridgeTestKit();

        kit.Host.Start();

        McpClient client = await kit.ConnectAsync();

        var refused = await AgentBridgeTestKit.CallAsync(client, "run_command", """{"id":"edit.insert"}""");

        Assert.IsTrue(refused.IsError ?? false);
        StringAssert.StartsWith(AgentBridgeTestKit.TextOf(refused), "Refused");
        Assert.AreEqual(0, kit.RunsOf("edit.insert"), "A refusal runs nothing.");
        Assert.AreEqual(1, kit.Prompt.Requests.Count);

        AgentApprovalRequest question = kit.Prompt.Requests[0];

        Assert.AreEqual("edit.insert", question.CommandId);
        Assert.AreEqual("Insert Text", question.Title);
        Assert.IsFalse(string.IsNullOrWhiteSpace(question.ClientName), "The question carries the name the client gave itself, as a claim.");

        kit.Prompt.Answer = static (_, _) => Task.FromResult(AgentApprovalDecision.AllowOnce);

        var first = await AgentBridgeTestKit.CallAsync(client, "run_command", """{"id":"edit.insert"}""");
        var second = await AgentBridgeTestKit.CallAsync(client, "run_command", """{"id":"edit.insert"}""");

        Assert.IsFalse(first.IsError ?? false, AgentBridgeTestKit.TextOf(first));
        Assert.IsFalse(second.IsError ?? false);
        Assert.AreEqual(2, kit.RunsOf("edit.insert"));
        Assert.AreEqual(3, kit.Prompt.Requests.Count, "Allow once is not remembered: each call asks again.");
    }

    [TestMethod]
    public async Task AllowForTheSessionAsksOncePerCommandAndEachCommandAsksForItself()
    {
        await using var kit = new AgentBridgeTestKit();

        kit.Prompt.Answer = static (_, _) => Task.FromResult(AgentApprovalDecision.AllowForSession);
        kit.Host.Start();

        McpClient client = await kit.ConnectAsync();

        await AgentBridgeTestKit.CallAsync(client, "run_command", """{"id":"edit.insert"}""");
        await AgentBridgeTestKit.CallAsync(client, "run_command", """{"id":"edit.insert"}""");
        await AgentBridgeTestKit.CallAsync(client, "run_command", """{"id":"build.run"}""");

        Assert.AreEqual(2, kit.RunsOf("edit.insert"));
        Assert.AreEqual(1, kit.RunsOf("build.run"));
        CollectionAssert.AreEqual(new[] { "edit.insert", "build.run" }, kit.Prompt.Requests.Select(static request => request.CommandId).ToArray(), "Each command asks once for the session.");
    }

    [TestMethod]
    public async Task AQueryNeverAsks_BecauseItOnlyReads()
    {
        await using var kit = new AgentBridgeTestKit();

        kit.Host.Start();

        McpClient client = await kit.ConnectAsync();
        var read = await AgentBridgeTestKit.CallAsync(client, "query_command", """{"id":"doc.read"}""");

        StringAssert.Contains(AgentBridgeTestKit.TextOf(read), "the text");
        Assert.AreEqual(0, kit.Prompt.Requests.Count, "A listed query runs without a question, even with a prompt that would refuse.");

        var refused = await AgentBridgeTestKit.CallAsync(client, "run_command", """{"id":"edit.insert"}""");

        StringAssert.StartsWith(AgentBridgeTestKit.TextOf(refused), "Refused", "An action still asks.");
        Assert.AreEqual(1, kit.Prompt.Requests.Count);
    }

    [TestMethod]
    public async Task TheModeRunsTheActionsItAllowsWithoutAQuestion_AndIsReadAtEveryCallOfEachCommand()
    {
        HashSet<string> runWithoutAsking = new(StringComparer.Ordinal) { "edit.insert", "build.run", "file.delete" };

        await using var kit = new AgentBridgeTestKit(options: new AgentBridgeOptions { RunsWithoutAsking = command => runWithoutAsking.Contains(command.Id) });

        kit.Host.Start();

        McpClient client = await kit.ConnectAsync();

        Assert.IsFalse((await AgentBridgeTestKit.CallAsync(client, "run_command", """{"id":"edit.insert"}""")).IsError ?? false);
        Assert.IsFalse((await AgentBridgeTestKit.CallAsync(client, "run_command", """{"id":"build.run"}""")).IsError ?? false);
        Assert.AreEqual(1, kit.RunsOf("edit.insert"));
        Assert.AreEqual(1, kit.RunsOf("build.run"));
        Assert.AreEqual(0, kit.Prompt.Requests.Count, "The mode asks nothing about the commands it lets run.");
        StringAssert.StartsWith(AgentBridgeTestKit.TextOf(await AgentBridgeTestKit.CallAsync(client, "run_command", """{"id":"file.delete"}""")), "NotFound", "The mode never widens the list.");

        // The user chose a mode that asks about the build: the next call of it asks, and the other command still runs.
        runWithoutAsking.Remove("build.run");

        StringAssert.StartsWith(AgentBridgeTestKit.TextOf(await AgentBridgeTestKit.CallAsync(client, "run_command", """{"id":"build.run"}""")), "Refused", "The command that the mode no longer allows asks again.");
        Assert.IsFalse((await AgentBridgeTestKit.CallAsync(client, "run_command", """{"id":"edit.insert"}""")).IsError ?? false);
        Assert.AreEqual(1, kit.Prompt.Requests.Count);
        Assert.AreEqual("build.run", kit.Prompt.Requests[0].CommandId);
        Assert.AreEqual(2, kit.RunsOf("edit.insert"));
        Assert.AreEqual(1, kit.RunsOf("build.run"));
    }

    [TestMethod]
    public async Task ACallThatChangesMoreThanItsCommandSaysAsksInAuto_AndTheQuestionNamesTheChange()
    {
        AgentCallEffect? effect = new(null);
        bool isFullControl = false;

        await using var kit = new AgentBridgeTestKit(options: new AgentBridgeOptions
        {
            RunsWithoutAsking = static _ => true,
            IsFullControl = () => isFullControl,
            DescribeCall = (command, _) => command.Id == "edit.insert" ? effect : null
        });

        kit.Host.Start();

        McpClient client = await kit.ConnectAsync();

        Assert.IsFalse(await IsRefusedAsync(client, "edit.insert"), "A call that changes nothing more runs as the mode says.");

        effect = new("It changes the program.", AsksInAuto: true);

        Assert.IsTrue(await IsRefusedAsync(client, "edit.insert"));
        Assert.AreEqual("It changes the program.", kit.Prompt.Requests.Single().EffectText);
        Assert.IsFalse(await IsRefusedAsync(client, "build.run"));

        isFullControl = true;

        Assert.IsFalse(await IsRefusedAsync(client, "edit.insert"), "Full control asks about nothing.");
        Assert.AreEqual(1, kit.Prompt.Requests.Count);
    }

    [TestMethod]
    public async Task AnApprovalForTheSessionOfADescribedCallEndsWhenTheCallWouldDoSomethingElse()
    {
        string program = "C:\\Game\\Tomb4.exe";

        await using var kit = new AgentBridgeTestKit(options: new AgentBridgeOptions
        {
            DescribeCall = (command, _) => command.Id == "build.run" ? new AgentCallEffect(program) : null
        });

        kit.Prompt.Answer = static (_, _) => Task.FromResult(AgentApprovalDecision.AllowForSession);
        kit.Host.Start();

        McpClient client = await kit.ConnectAsync();

        Assert.IsFalse(await IsRefusedAsync(client, "build.run"));
        Assert.IsFalse(await IsRefusedAsync(client, "build.run"));
        Assert.AreEqual(1, kit.Prompt.Requests.Count, "The same program is approved for the session.");

        program = "C:\\Other\\Other.exe";
        kit.Prompt.Answer = static (_, _) => Task.FromResult(AgentApprovalDecision.Deny);

        Assert.IsTrue(await IsRefusedAsync(client, "build.run"));
        Assert.AreEqual(program, kit.Prompt.Requests[1].EffectText, "Another program is another question.");
    }

    [TestMethod]
    public async Task AnApprovalForTheSessionOfADescribedCallNeverCoversAnotherAgent()
    {
        await using var kit = new AgentBridgeTestKit(options: new AgentBridgeOptions { DescribeCall = static (_, _) => new AgentCallEffect("The same file.") });

        kit.Prompt.Answer = static (_, _) => Task.FromResult(AgentApprovalDecision.AllowForSession);
        kit.Host.Start();

        // Both clients call themselves the same.
        McpClient first = await kit.ConnectAsync();
        McpClient second = await kit.ConnectAsync();

        Assert.IsFalse(await IsRefusedAsync(first, "build.run"));

        kit.Prompt.Answer = static (_, _) => Task.FromResult(AgentApprovalDecision.Deny);

        Assert.IsTrue(await IsRefusedAsync(second, "build.run"));
    }

    private static async Task<bool> IsRefusedAsync(McpClient client, string id)
        => (await AgentBridgeTestKit.CallAsync(client, "run_command", $$"""{"id":"{{id}}"}""")).IsError ?? false;

    [TestMethod]
    public async Task AllowAllForTheSessionAnswersEveryListedCommand_UntilAnAgentConnectsOrLeaves()
    {
        await using var kit = new AgentBridgeTestKit();

        kit.Prompt.Answer = static (_, _) => Task.FromResult(AgentApprovalDecision.AllowAllForSession);
        kit.Host.Start();

        McpClient client = await kit.ConnectAsync();

        await AgentBridgeTestKit.CallAsync(client, "run_command", """{"id":"edit.insert"}""");
        await AgentBridgeTestKit.CallAsync(client, "run_command", """{"id":"build.run"}""");
        await AgentBridgeTestKit.CallAsync(client, "run_command", """{"id":"edit.insert"}""");

        Assert.AreEqual(2, kit.RunsOf("edit.insert"));
        Assert.AreEqual(1, kit.RunsOf("build.run"));
        Assert.AreEqual(1, kit.Prompt.Requests.Count, "One answer allowed every listed command of the session.");
        StringAssert.StartsWith(AgentBridgeTestKit.TextOf(await AgentBridgeTestKit.CallAsync(client, "run_command", """{"id":"file.delete"}""")), "NotFound", "Allow all covers the listed commands only.");

        // Another agent connects: the answer was given for the agents that were there, so the next action asks again.
        kit.Prompt.Answer = static (_, _) => Task.FromResult(AgentApprovalDecision.Deny);
        _ = await kit.ConnectAsync();

        for (int i = 0; i < 100 && kit.Host.ConnectedAgents < 2; i++)
            await Task.Delay(20);

        StringAssert.StartsWith(AgentBridgeTestKit.TextOf(await AgentBridgeTestKit.CallAsync(client, "run_command", """{"id":"build.run"}""")), "Refused");
        Assert.AreEqual(2, kit.Prompt.Requests.Count);
        Assert.AreEqual(1, kit.RunsOf("build.run"));
    }

    [TestMethod]
    public async Task ARequestThatWaitedBehindTheBoxThatAllowedAll_RunsWithoutABoxOfItsOwn()
    {
        await using var kit = new AgentBridgeTestKit();

        var answer = new TaskCompletionSource<AgentApprovalDecision>(TaskCreationOptions.RunContinuationsAsynchronously);

        kit.Prompt.Answer = (_, _) => answer.Task;
        kit.Host.Start();

        McpClient client = await kit.ConnectAsync();
        Task<CallToolResult> first = AgentBridgeTestKit.CallAsync(client, "run_command", """{"id":"edit.insert"}""");

        for (int i = 0; i < 100 && kit.Prompt.Requests.Count == 0; i++)
            await Task.Delay(20);

        // The second request comes while the box of the first is open. The library asks one question at a time, so it calls the approval of the host for the second
        // request only when the box of the first has closed, and the host decides it then.
        Task<CallToolResult> second = AgentBridgeTestKit.CallAsync(client, "run_command", """{"id":"build.run"}""");

        await Task.Delay(200);

        Assert.AreEqual(1, kit.Prompt.Requests.Count, "One box is open at a time.");

        answer.SetResult(AgentApprovalDecision.AllowAllForSession);

        await Task.WhenAll(first, second);

        Assert.AreEqual(1, kit.Prompt.Requests.Count, "The answer allowed the request that waited too.");
        Assert.AreEqual(1, kit.RunsOf("edit.insert"));
        Assert.AreEqual(1, kit.RunsOf("build.run"));
    }

    [TestMethod]
    public async Task AStopAndAStartEndTheSessions_SoEveryApprovalIsAskedAnew()
    {
        await using var kit = new AgentBridgeTestKit();

        kit.Prompt.Answer = static (_, _) => Task.FromResult(AgentApprovalDecision.AllowForSession);
        kit.Host.Start();

        McpClient client = await kit.ConnectAsync();

        await AgentBridgeTestKit.CallAsync(client, "run_command", """{"id":"edit.insert"}""");

        for (int i = 0; i < 100 && kit.Host.ConnectedAgents == 0; i++)
            await Task.Delay(20);

        await kit.Host.StopAsync();

        Assert.AreEqual(0, kit.Host.ConnectedAgents, "The agent was disconnected.");

        AgentBridgeStartResult restart = kit.Host.Start();

        Assert.IsTrue(restart.IsRunning, restart.Message);

        McpClient again = await kit.ConnectAsync();

        await AgentBridgeTestKit.CallAsync(again, "run_command", """{"id":"edit.insert"}""");

        Assert.AreEqual(2, kit.Prompt.Requests.Count, "The approval of the session that ended is gone.");
        Assert.IsNull(kit.Host.ActiveCommandTitle, "No command runs now.");
    }

    [TestMethod]
    public async Task TheOpenCheckIsNullByDefaultSoEveryListedCommandIsOpen_AndAFalseAnswerMakesACommandNotFound()
    {
        Assert.IsNull(new AgentBridgeOptions().IsOpenFor, "No check by default: every host that sets none is unchanged.");

        await using (var defaults = new AgentBridgeTestKit())
        {
            defaults.Prompt.Answer = static (_, _) => Task.FromResult(AgentApprovalDecision.AllowForSession);
            defaults.Host.Start();

            McpClient first = await defaults.ConnectAsync();

            StringAssert.Contains(AgentBridgeTestKit.TextOf(await AgentBridgeTestKit.CallAsync(first, "query_command", """{"id":"doc.read"}""")), "the text");
        }

        bool open = true;

        await using var kit = new AgentBridgeTestKit(options: new AgentBridgeOptions { IsOpenFor = _ => open });

        kit.Prompt.Answer = static (_, _) => Task.FromResult(AgentApprovalDecision.AllowForSession);
        kit.Host.Start();

        McpClient client = await kit.ConnectAsync();

        StringAssert.Contains(AgentBridgeTestKit.TextOf(await AgentBridgeTestKit.CallAsync(client, "query_command", """{"id":"doc.read"}""")), "the text");
        StringAssert.Contains(AgentBridgeTestKit.TextOf(await AgentBridgeTestKit.CallAsync(client, "list_commands")), "doc.read", "An open command is listed.");

        open = false;

        StringAssert.StartsWith(AgentBridgeTestKit.TextOf(await AgentBridgeTestKit.CallAsync(client, "query_command", """{"id":"doc.read"}""")), "NotFound");

        string closedList = AgentBridgeTestKit.TextOf(await AgentBridgeTestKit.CallAsync(client, "list_commands"));

        StringAssert.Contains(closedList, "No command is available", "The list itself still works and says that nothing is open.");
        Assert.IsFalse(closedList.Contains("doc.read", StringComparison.Ordinal), "A closed command is not listed either.");

        open = true;

        StringAssert.Contains(AgentBridgeTestKit.TextOf(await AgentBridgeTestKit.CallAsync(client, "query_command", """{"id":"doc.read"}""")), "the text");
    }

    [TestMethod]
    public async Task TheQuestionShowsTheArgumentsOfTheCall()
    {
        await using var kit = new AgentBridgeTestKit();

        kit.Prompt.Answer = static (_, _) => Task.FromResult(AgentApprovalDecision.Deny);
        kit.Host.Start();

        McpClient client = await kit.ConnectAsync();

        await AgentBridgeTestKit.CallAsync(client, "run_command", """{"id":"build.run","arguments":{"configuration":"Release"}}""");

        StringAssert.Contains(kit.Prompt.Requests.Single().ArgumentsText, "Release");
    }

    [TestMethod]
    public async Task APromptThatThrowsOrDoesNotAnswerRefuses()
    {
        await using var kit = new AgentBridgeTestKit(options: new AgentBridgeOptions { ApprovalTimeout = TimeSpan.FromMilliseconds(300) });

        kit.Host.Start();

        McpClient client = await kit.ConnectAsync();

        kit.Prompt.Answer = static (_, _) => throw new InvalidOperationException("the dialog broke");

        var thrown = await AgentBridgeTestKit.CallAsync(client, "run_command", """{"id":"edit.insert"}""");

        StringAssert.StartsWith(AgentBridgeTestKit.TextOf(thrown), "Refused");

        kit.Prompt.Answer = static async (_, token) =>
        {
            // A prompt that nobody answers; it ends when the bridge stops waiting.
            await Task.Delay(Timeout.InfiniteTimeSpan, token).ConfigureAwait(false);

            return AgentApprovalDecision.AllowForSession;
        };

        var silent = await AgentBridgeTestKit.CallAsync(client, "run_command", """{"id":"edit.insert"}""");

        StringAssert.StartsWith(AgentBridgeTestKit.TextOf(silent), "Refused");
        Assert.AreEqual(0, kit.RunsOf("edit.insert"), "A missing answer and a fault never run the command.");
    }

    [TestMethod]
    public async Task AnUnknownDecisionIsARefusal()
    {
        await using var kit = new AgentBridgeTestKit();

        kit.Prompt.Answer = static (_, _) => Task.FromResult((AgentApprovalDecision)42);
        kit.Host.Start();

        McpClient client = await kit.ConnectAsync();
        var result = await AgentBridgeTestKit.CallAsync(client, "run_command", """{"id":"edit.insert"}""");

        StringAssert.StartsWith(AgentBridgeTestKit.TextOf(result), "Refused");
        Assert.AreEqual(0, kit.RunsOf("edit.insert"));
    }

    [TestMethod]
    public async Task ChangingTheRuleAppliesToTheRunningBridge()
    {
        await using var kit = new AgentBridgeTestKit(new AgentAllowRule(["doc.read"]));

        kit.Prompt.Answer = static (_, _) => Task.FromResult(AgentApprovalDecision.AllowForSession);
        kit.Host.Start();

        McpClient client = await kit.ConnectAsync();

        StringAssert.StartsWith(AgentBridgeTestKit.TextOf(await AgentBridgeTestKit.CallAsync(client, "run_command", """{"id":"build.run"}""")), "NotFound");

        kit.Host.AllowRule = kit.Host.AllowRule.With(["build.run"]);

        Assert.IsFalse((await AgentBridgeTestKit.CallAsync(client, "run_command", """{"id":"build.run"}""")).IsError ?? false);
        Assert.AreEqual(1, kit.RunsOf("build.run"));

        kit.Host.AllowRule = AgentAllowRule.None;

        StringAssert.StartsWith(AgentBridgeTestKit.TextOf(await AgentBridgeTestKit.CallAsync(client, "run_command", """{"id":"build.run"}""")), "NotFound");
    }

    [TestMethod]
    public async Task TheAgentRunsHaveATrailOfTheirOwnApartFromTheHostRunner()
    {
        await using var kit = new AgentBridgeTestKit();
        var agentRuns = new List<CommandRunCompletedEventArgs>();
        var hostRuns = new List<CommandRunCompletedEventArgs>();

        kit.Host.AgentCommandRunCompleted += (_, e) => agentRuns.Add(e);
        kit.Commands.CommandRunCompleted += (_, e) => hostRuns.Add(e);
        kit.Prompt.Answer = static (_, _) => Task.FromResult(AgentApprovalDecision.AllowForSession);
        kit.Host.Start();

        McpClient client = await kit.ConnectAsync();

        await AgentBridgeTestKit.CallAsync(client, "run_command", """{"id":"build.run"}""");
        await kit.Commands.RunAsync(new CommandRunRequest("edit.insert"));

        Assert.AreEqual("build.run", agentRuns.Single().Request.CommandId);
        Assert.AreEqual(CommandRunOutcome.Completed, agentRuns.Single().Result.Outcome);
        Assert.AreEqual("edit.insert", hostRuns.Single().Request.CommandId, "The runs of a key or a menu are not the agent's.");
    }

    [TestMethod]
    public async Task StopEndsTheSessionsAndAnAgentCannotReconnect()
    {
        await using var kit = new AgentBridgeTestKit();

        kit.Host.Start();

        await kit.ConnectAsync();

        for (int i = 0; i < 100 && kit.Host.ConnectedAgents == 0; i++)
            await Task.Delay(20);

        Assert.AreEqual(1, kit.Host.ConnectedAgents);

        await kit.Host.StopAsync();

        Assert.AreEqual(0, kit.Host.ConnectedAgents);
        Assert.IsFalse(UserPipeOperations.IsServed(kit.PipeName));
        await Assert.ThrowsExceptionAsync<TimeoutException>(async () =>
        {
            await using var pipe = UserPipeOperations.CreateClient(kit.PipeName);

            await pipe.ConnectAsync(300);
        });
    }
}
