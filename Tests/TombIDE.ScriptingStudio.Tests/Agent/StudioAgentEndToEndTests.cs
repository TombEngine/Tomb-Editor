using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.EditorGroups;
using Nickelony.Toolkit.LocalPaths;
using System.IO;
using System.Text.Json;
using TestSupport;
using TombIDE.ScriptingStudio.Agent;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Tests.Infrastructure;
using TombLib.Scripting.Wpf.Editor;
using TombLib.Workbench.AgentBridge;

namespace TombIDE.ScriptingStudio.Tests.Agent;

/// <summary>
/// The studio of TombIDE end to end, as an agent reaches it: the composition of the studio serves its bridge on a named pipe and lists it beside the agent settings file of the
/// suite, and a stock MCP client goes through the relay of TombIDE. The agent lists the commands, lists the files, writes a change into a script file, and the user takes the
/// step back with Undo (an agent of the studio cannot undo).
/// </summary>
[TestClass]
public class StudioAgentEndToEndTests
{
	private const string Level = "a\r\nb\r\nc\r\n";

	private sealed class RecordingPrompt : IAgentApprovalPrompt
	{
		public List<AgentApprovalRequest> Requests { get; } = [];

		public Task<AgentApprovalDecision> AskAsync(AgentApprovalRequest request, CancellationToken cancellationToken)
		{
			lock (Requests)
				Requests.Add(request);

			return Task.FromResult(AgentApprovalDecision.Deny);
		}
	}

	[TestMethod]
	public void AnAgentThroughTheRelay_ListsTheCommands_ListsTheFiles_WritesAChange_AndTheUndoOfTheUserTakesItBack() => WpfTestHost.RunAsync(async () =>
	{
		var prompt = new RecordingPrompt();

		await using StudioHarness studio = await StudioHarness.StartAsync(
			seed: static studio =>
			{
				File.WriteAllText(Path.Combine(studio.ScriptFolder, "Script.txt"), "[Language]\r\nFile= 0,English.txt\r\n");
				File.WriteAllText(Path.Combine(studio.ScriptFolder, "Level.txt"), Level);
			},
			configure: services => services.AddSingleton<IAgentApprovalPrompt>(prompt));

		var agents = studio.Services.GetRequiredService<SuiteAgentSettingsStore>();
		var bridge = studio.Provider.GetRequiredService<AgentBridgeHost>();

		// The user turns the switch of TombIDE on, which puts it in Auto.
		Assert.IsTrue(agents.Update(AgentTools.TombIdeId, static current => current with { Enabled = true }).IsSaved);
		await WpfTestHost.WaitUntilAsync(() => bridge.IsRunning, "the bridge is on");

		using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(60));
		CancellationToken token = timeout.Token;

		await using AgentRelayClient agent = await AgentRelayClient.ConnectAsync(AgentTools.TombIde, agents.FilePath, token);

		// The agent sees exactly the commands of the list of the studio.
		IReadOnlyList<ListedCommand> commands = await agent.ListCommandsAsync(token);

		CollectionAssert.AreEquivalent(StudioAgentDefinition.CommandIds.ToArray(), commands.Select(static command => command.Id).ToArray());
		Assert.AreEqual("query", commands.Single(static command => command.Id == AgentCommandIds.ListFiles).Kind);
		Assert.AreEqual("action", commands.Single(static command => command.Id == AgentCommandIds.ApplyChange).Kind);

		JsonElement files = (await agent.QueryAsync(AgentCommandIds.ListFiles, "{}", token)).Json().GetProperty("files");

		CollectionAssert.Contains(files.EnumerateArray().Select(static file => file.GetProperty("path").GetString()).ToArray(), "Level.txt");

		// The change is written at once and answers what it left in the file.
		AgentAnswer written = await agent.RunAsync(AgentCommandIds.ApplyChange, """{"edits":[{"path":"Level.txt","oldText":"b\nc","newText":"B\nC"}]}""", token);
		JsonElement file = written.Json().GetProperty("files")[0];

		Assert.IsTrue(file.GetProperty("changed").GetBoolean() && file.GetProperty("isSaved").GetBoolean(), written.Text);
		Assert.IsNotNull(written.Json().GetProperty("undoStep").GetString(), "The answer names the undo step that takes the write back.");
		Assert.AreEqual("a\r\nB\r\nC\r\n", File.ReadAllText(Path.Combine(studio.ScriptFolder, "Level.txt")));
		Assert.AreEqual(0, prompt.Requests.Count, "Auto runs the queries and the write without asking.");

		// The user undoes the write of the agent.
		var documents = studio.Services.GetRequiredService<DocumentSession>();
		EditorTab tab = documents.Layout.FindTab(DocumentUri.FromLocalPath(Path.Combine(studio.ScriptFolder, "Level.txt"))) ?? throw new AssertFailedException("The write opens the file in a tab.");
		ScriptEditorView view = DocumentSession.GetView(tab) ?? throw new AssertFailedException("The tab shows the file.");

		_ = await documents.Undo.UndoAsync(documents.Undo.GetOrCreateHistory(tab.DocumentUri));

		await WpfTestHost.WaitUntilAsync(() => view.Editor.Text == Level, "one undo step takes the write back");
	});
}
