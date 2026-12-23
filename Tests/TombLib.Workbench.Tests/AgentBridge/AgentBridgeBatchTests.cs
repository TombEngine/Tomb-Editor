using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using Nickelony.Toolkit.Commands;
using TombLib.Workbench.AgentBridge;
using TombLib.Workbench.Wpf.AgentBridge;

namespace TombLib.Workbench.Tests.AgentBridge;

/// <summary>
/// The batches of an agent end to end (the <c>run_batch</c> tool), over the pipe as an agent calls them: one question for the whole batch that lists every command of it, one undo step
/// kept or taken back, the gate of the batch, and no batch for a tool whose history cannot take one back.
/// </summary>
[TestClass]
public class AgentBridgeBatchTests
{
    private const string InsertAndBuild = """{"title":"Insert and build","commands":[{"id":"edit.insert"},{"id":"build.run"},{"id":"doc.read"}]}""";

    [TestMethod]
    public async Task TheBridgeOffersBatchesOnlyWhenTheToolKeepsAHistoryThatCanTakeOneBack()
    {
        await using (var plain = new AgentBridgeTestKit())
        {
            plain.Host.Start();

            McpClient client = await plain.ConnectAsync();

            CollectionAssert.DoesNotContain((await client.ListToolsAsync()).Select(static tool => tool.Name).ToArray(), "run_batch");
        }

        await using var kit = new AgentBridgeTestKit();
        var steps = new List<string>();

        AddHistory(kit, steps);
        kit.Host.Start();

        McpClient agent = await kit.ConnectAsync();

        CollectionAssert.Contains((await agent.ListToolsAsync()).Select(static tool => tool.Name).ToArray(), "run_batch");
    }

    [TestMethod]
    public async Task ABatchAsksOnceWithEveryCommandOfIt_AndRunsThemAsOneStepThatIsKept()
    {
        await using var kit = new AgentBridgeTestKit();
        var steps = new List<string>();
        string? titleWhileOpening = null;

        kit.Commands.AddUndoGroupSource(descriptor => new Recorder(steps, descriptor.Id));
        kit.Commands.AddBatchUndoSource(title =>
        {
            titleWhileOpening = kit.Host.ActiveCommandTitle;

            return new Step(steps, title);
        });

        kit.Prompt.Answer = static (_, _) => Task.FromResult(AgentApprovalDecision.AllowOnce);
        kit.Host.Start();

        McpClient client = await kit.ConnectAsync();
        CallToolResult result = await AgentBridgeTestKit.CallAsync(client, "run_batch", InsertAndBuild);

        Assert.IsFalse(result.IsError ?? false, AgentBridgeTestKit.TextOf(result));
        StringAssert.Contains(AgentBridgeTestKit.TextOf(result), "\"kept\":true");
        Assert.AreEqual(1, kit.RunsOf("edit.insert"));
        Assert.AreEqual(1, kit.RunsOf("build.run"));
        Assert.AreEqual(1, kit.RunsOf("doc.read"));

        AgentApprovalRequest question = kit.Prompt.Requests.Single();
        AgentApprovalBatch batch = question.Batch ?? throw new AssertFailedException("The question names the batch.");

        Assert.AreEqual("Insert and build", batch.Title);
        Assert.IsFalse(batch.IsPreview);
        CollectionAssert.AreEqual(new[] { "Insert Text", "Build", "Read Document" }, batch.Commands.Select(static command => command.Title).ToArray(), "The question lists every command, in order.");

        CollectionAssert.AreEqual(
            new[] { "open Insert and build", "open edit.insert", "close edit.insert", "open build.run", "close build.run", "close Insert and build" },
            steps,
            "The runs are inside one step, which is kept.");
        Assert.AreEqual("Insert and build", titleWhileOpening, "The status of the agent names the batch.");
        Assert.IsNull(kit.Host.ActiveCommandTitle, "Nothing runs once the batch ended.");
    }

    [TestMethod]
    public async Task TheUserRefusingTheBatchRunsNoneOfIt_AndTheQuestionShowsTheArgumentsOfEachCommand()
    {
        await using var kit = new AgentBridgeTestKit();
        var steps = new List<string>();

        AddHistory(kit, steps);
        kit.Host.Start();

        McpClient client = await kit.ConnectAsync();
        CallToolResult result = await AgentBridgeTestKit.CallAsync(
            client,
            "run_batch",
            """{"commands":[{"id":"edit.insert"},{"id":"build.run","arguments":{"configuration":"Release"}}]}""");

        Assert.IsTrue(result.IsError ?? false);
        StringAssert.StartsWith(AgentBridgeTestKit.TextOf(result), "Refused");
        StringAssert.Contains(AgentBridgeTestKit.TextOf(result), "No command of the batch ran.");
        Assert.AreEqual(0, kit.RunsOf("edit.insert"));
        Assert.AreEqual(0, kit.RunsOf("build.run"));
        Assert.AreEqual(0, steps.Count, "No step opened.");

        AgentApprovalBatch batch = kit.Prompt.Requests.Single().Batch ?? throw new AssertFailedException("The question names the batch.");

        Assert.IsNull(batch.Commands[0].ArgumentsText);
        StringAssert.Contains(batch.Commands[1].ArgumentsText, "Release");
    }

    [TestMethod]
    public async Task AllowForTheSessionInTheQuestionOfABatchAllowsEachOfItsCommands()
    {
        await using var kit = new AgentBridgeTestKit();
        var steps = new List<string>();

        AddHistory(kit, steps);
        kit.Prompt.Answer = static (_, _) => Task.FromResult(AgentApprovalDecision.AllowForSession);
        kit.Host.Start();

        McpClient client = await kit.ConnectAsync();

        Assert.IsFalse((await AgentBridgeTestKit.CallAsync(client, "run_batch", InsertAndBuild)).IsError ?? false);
        Assert.IsFalse((await AgentBridgeTestKit.CallAsync(client, "run_command", """{"id":"edit.insert"}""")).IsError ?? false);
        Assert.IsFalse((await AgentBridgeTestKit.CallAsync(client, "run_command", """{"id":"build.run"}""")).IsError ?? false);

        Assert.AreEqual(1, kit.Prompt.Requests.Count, "The one answer covered every command of the batch for the session.");
        Assert.AreEqual(2, kit.RunsOf("edit.insert"));
        Assert.AreEqual(2, kit.RunsOf("build.run"));
    }

    [TestMethod]
    public async Task AllowOnceInTheQuestionOfABatchCoversThatBatchOnly()
    {
        await using var kit = new AgentBridgeTestKit();
        var steps = new List<string>();

        AddHistory(kit, steps);
        kit.Prompt.Answer = static (_, _) => Task.FromResult(AgentApprovalDecision.AllowOnce);
        kit.Host.Start();

        McpClient client = await kit.ConnectAsync();

        await AgentBridgeTestKit.CallAsync(client, "run_batch", InsertAndBuild);
        await AgentBridgeTestKit.CallAsync(client, "run_batch", InsertAndBuild);

        Assert.AreEqual(2, kit.Prompt.Requests.Count, "Each batch asks once.");
        Assert.AreEqual(2, kit.RunsOf("build.run"));
    }

    [TestMethod]
    public async Task APreviewSaysSoInTheQuestion_RunsEveryCommand_AndTakesTheStepBack()
    {
        await using var kit = new AgentBridgeTestKit();
        var steps = new List<string>();

        AddHistory(kit, steps);
        kit.Prompt.Answer = static (_, _) => Task.FromResult(AgentApprovalDecision.AllowOnce);
        kit.Host.Start();

        McpClient client = await kit.ConnectAsync();
        CallToolResult result = await AgentBridgeTestKit.CallAsync(
            client,
            "run_batch",
            """{"preview":true,"title":"Try","commands":[{"id":"edit.insert"},{"id":"doc.read"}]}""");

        string text = AgentBridgeTestKit.TextOf(result);

        Assert.IsFalse(result.IsError ?? false, text);
        StringAssert.Contains(text, "\"kept\":false");
        StringAssert.Contains(text, "the text", "The answers of the commands come back.");
        Assert.IsTrue(kit.Prompt.Requests.Single().Batch?.IsPreview);
        CollectionAssert.Contains(steps, "revert Try");
    }

    [TestMethod]
    public async Task TheGateOfTheBatchReceivesItsTitleAndCanRefuseIt_SoNoCommandRuns()
    {
        var titles = new List<string>();

        await using var kit = new AgentBridgeTestKit(options: new AgentBridgeOptions
        {
            BeginBatch = title =>
            {
                titles.Add(title);

                throw new AgentCallRefusedException("The user is working.");
            }
        });

        var steps = new List<string>();

        AddHistory(kit, steps);
        kit.Prompt.Answer = static (_, _) => Task.FromResult(AgentApprovalDecision.AllowOnce);
        kit.Host.Start();

        McpClient client = await kit.ConnectAsync();
        CallToolResult result = await AgentBridgeTestKit.CallAsync(client, "run_batch", InsertAndBuild);

        Assert.IsTrue(result.IsError ?? false);
        StringAssert.Contains(AgentBridgeTestKit.TextOf(result), "The user is working.");
        CollectionAssert.AreEqual(new[] { "Insert and build" }, titles);
        Assert.AreEqual(0, kit.RunsOf("edit.insert"));
        Assert.AreEqual(0, steps.Count);
        Assert.IsNull(kit.Host.ActiveCommandTitle);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task ABatchWithACommandThatCannotBeUndoneIsRefusedBeforeAnyCommandRuns_WithoutAQuestion(bool preview)
    {
        var titles = new List<string>();

        await using var kit = new AgentBridgeTestKit(
            options: new AgentBridgeOptions
            {
                BeginBatch = title =>
                {
                    titles.Add(title);

                    return null;
                }
            },
            cannotBeUndone: static id => id == "build.run");

        var steps = new List<string>();

        AddHistory(kit, steps);
        kit.Prompt.Answer = static (_, _) => Task.FromResult(AgentApprovalDecision.AllowOnce);
        kit.Host.Start();

        McpClient client = await kit.ConnectAsync();

        // A list of the commands that names the build does not count for the batches after it.
        await AgentBridgeTestKit.CallAsync(client, "list_commands");

        CallToolResult result = await AgentBridgeTestKit.CallAsync(
            client,
            "run_batch",
            $$"""{"preview":{{(preview ? "true" : "false")}},"commands":[{"id":"edit.insert"},{"id":"build.run"}]}""");

        string text = AgentBridgeTestKit.TextOf(result);

        Assert.IsTrue(result.IsError ?? false, text);
        StringAssert.Contains(text, "no command ran");
        StringAssert.Contains(text, "'Build' (build.run) cannot be undone");
        StringAssert.Contains(text, "Run it on its own with run_command");
        Assert.AreEqual(0, kit.RunsOf("edit.insert"), "The command before it did not run either.");
        Assert.AreEqual(0, kit.RunsOf("build.run"));
        Assert.AreEqual(0, steps.Count, "No step opened, so nothing had to be taken back.");
        Assert.AreEqual(0, titles.Count, "The gate of the application saw no batch.");
        Assert.AreEqual(0, kit.Prompt.Requests.Count, "The user is not asked about a batch that cannot run.");

        CallToolResult without = await AgentBridgeTestKit.CallAsync(client, "run_batch", """{"commands":[{"id":"edit.insert"}]}""");
        CallToolResult alone = await AgentBridgeTestKit.CallAsync(client, "run_command", """{"id":"build.run"}""");

        Assert.IsFalse(without.IsError ?? false, AgentBridgeTestKit.TextOf(without));
        Assert.IsFalse(alone.IsError ?? false, AgentBridgeTestKit.TextOf(alone));
        Assert.AreEqual(1, kit.RunsOf("edit.insert"));
        Assert.AreEqual(1, kit.RunsOf("build.run"), "On its own it runs, after its own question.");
    }

    [TestMethod]
    public async Task TheQuestionShowsTheCommandsThatNeedTheApprovalFirst_WhateverTheirPlaceAndNumber()
    {
        await using var kit = new AgentBridgeTestKit(options: new AgentBridgeOptions { RunsWithoutAsking = static command => command.Id == "edit.insert" });
        var steps = new List<string>();

        AddHistory(kit, steps);
        kit.Host.Start();

        McpClient client = await kit.ConnectAsync();

        await AgentBridgeTestKit.CallAsync(client, "run_batch", Batch([.. Enumerable.Repeat("edit.insert", 20), "build.run", "doc.read"]));
        await AgentBridgeTestKit.CallAsync(client, "run_batch", Batch([.. Enumerable.Repeat("build.run", 30), "edit.insert"]));

        AgentApprovalBatch hidden = kit.Prompt.Requests[0].Batch ?? throw new AssertFailedException("The question names the batch.");
        AgentApprovalBatch many = kit.Prompt.Requests[1].Batch ?? throw new AssertFailedException("The question names the batch.");

        CollectionAssert.AreEqual(new[] { 21 }, hidden.Commands.Where(static command => command.NeedsApproval).Select(static command => command.Position).ToArray(), "A query and an allowed edit need none.");
        CollectionAssert.AreEqual(Enumerable.Range(1, 19).Prepend(21).ToArray(), hidden.PickListed(20).Select(static command => command.Position).ToArray());
        CollectionAssert.AreEqual(Enumerable.Range(1, 30).ToArray(), many.PickListed(20).Select(static command => command.Position).ToArray(), "Not one of them is cut.");

        string text = new AgentApprovalTexts().FormatMessage(kit.Prompt.Requests[0]);
        int asking = text.IndexOf("21. Build (build.run)", StringComparison.Ordinal);

        Assert.IsTrue(asking >= 0 && asking < text.IndexOf("1. Insert Text (edit.insert)", StringComparison.Ordinal), text);
        StringAssert.Contains(text, "... and 2 more.");
    }

    private static string Batch(IEnumerable<string> ids)
        => $$"""{"commands":[{{string.Join(',', ids.Select(static id => $$"""{"id":"{{id}}"}"""))}}]}""";

    private static void AddHistory(AgentBridgeTestKit kit, List<string> steps)
    {
        kit.Commands.AddUndoGroupSource(descriptor => new Recorder(steps, descriptor.Id));
        kit.Commands.AddBatchUndoSource(title => new Step(steps, title));
    }

    private sealed class Recorder : IDisposable
    {
        private readonly List<string> _steps;
        private readonly string _label;

        public Recorder(List<string> steps, string label)
        {
            _steps = steps;
            _label = label;

            lock (steps)
                steps.Add($"open {label}");
        }

        public void Dispose()
        {
            lock (_steps)
                _steps.Add($"close {_label}");
        }
    }

    private sealed class Step(List<string> steps, string title) : ICommandUndoHandle
    {
        private readonly Recorder _recorder = new(steps, title);

        public ValueTask RevertAsync(CancellationToken cancellationToken)
        {
            lock (steps)
                steps.Add($"revert {title}");

            return ValueTask.CompletedTask;
        }

        public void Dispose()
            => _recorder.Dispose();
    }
}
