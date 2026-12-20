using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using Nickelony.Toolkit.EditorGroups;
using Nickelony.Toolkit.MessageBox;
using Nickelony.Toolkit.UserPipes;
using System.IO;
using System.IO.Compression;
using System.IO.Pipes;
using System.Text.Json;
using TombIDE.ScriptingStudio.Agent;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Features.ScriptCatalog;
using TombIDE.ScriptingStudio.Settings;
using TombIDE.ScriptingStudio.Tests.Infrastructure;
using TombLib.Workbench.AgentBridge;
using TombLib.Workbench.Commands;
using TombLib.Workbench.Dialogs;
using TombLib.Workbench.Wpf.AgentBridge;
using TombLib.WPF.Services;

namespace TombIDE.ScriptingStudio.Tests.Agent;

/// <summary>
/// The agent bridge of the studio, with a stock MCP client over the pipe the way an agent connects through the relay: it is off until the user turns it on in the agent settings
/// of the suite, an agent reaches only the commands that the settings allow (a command that is not listed does not exist for it, and the commands that control the bridge can never be listed), the user is asked
/// first, and a change that an agent proposes is reviewed and stays unsaved.
/// </summary>
[TestClass]
public class AgentBridgeTests
{
	private const string PipePrefix = "nmcp";

	// The commands that the permissions of earlier versions stood for, which the tests allow together.
	private static class Allow
	{
		public static readonly string[] OpenFile = [AgentCommandIds.OpenDocument];
		public static readonly string[] ReadDocument = [AgentCommandIds.GetContext];
		public static readonly string[] ListProblems = [AgentCommandIds.GetDiagnostics, AgentCommandIds.GetWorkspaceDiagnostics];
		public static readonly string[] Build = [AgentCommandIds.Build];
		public static readonly string[] FindInFiles = [AgentCommandIds.FindInFiles];
		public static readonly string[] GoTo = [AgentCommandIds.GoTo, AgentCommandIds.Select, AgentCommandIds.RevealLine];
		public static readonly string[] ProposeChange = [AgentCommandIds.ProposeChange];
	}

	private sealed class Prompt : IAgentApprovalPrompt
	{
		public List<AgentApprovalRequest> Requests { get; } = [];

		public AgentApprovalDecision Answer { get; set; } = AgentApprovalDecision.AllowForSession;

		public Task<AgentApprovalDecision> AskAsync(AgentApprovalRequest request, CancellationToken cancellationToken)
		{
			lock (Requests)
				Requests.Add(request);

			return Task.FromResult(Answer);
		}
	}

	private sealed class Kit(StudioHarness studio, Prompt prompt, ScriptedMessageBox messages, ScriptedAgentChangePrompt review, string name) : IAsyncDisposable
	{
		private readonly List<(McpClient Client, NamedPipeClientStream Pipe)> _clients = [];

		public StudioHarness Studio { get; } = studio;

		public Prompt Prompt { get; } = prompt;

		public ScriptedMessageBox Messages { get; } = messages;

		public ScriptedAgentChangePrompt Review { get; } = review;

		public AgentBridgeHost Bridge => Studio.Provider.GetRequiredService<AgentBridgeHost>();

		public SuiteAgentSettingsStore Agents => Studio.Services.GetRequiredService<SuiteAgentSettingsStore>();

		public AgentToolController Controller => Studio.Services.GetRequiredService<AgentToolController>();

		/// <summary>Turns the switch of TombIDE on or off in the agent settings of the suite.</summary>
		public Task SwitchAsync(bool value)
		{
			Assert.IsTrue(Agents.Update(AgentTools.TombIdeId, current => current with { Enabled = value }).IsSaved);

			return Task.CompletedTask;
		}

		/// <summary>Allows or refuses commands of TombIDE in the agent settings of the suite.</summary>
		public Task AllowAsync(string[] commandIds, bool value)
		{
			AgentPermission[] permissions = [.. commandIds.Select(id => Controller.Permissions.Find(id) ?? throw new AssertFailedException(id + " is not a command an agent can reach."))];

			Assert.IsTrue(Agents.Update(AgentTools.TombIdeId, current => permissions.Aggregate(current, (settings, permission) => settings.WithCommand(permission, value))).IsSaved);

			return Task.CompletedTask;
		}

		/// <summary>Turns every command off, so a test allows exactly the ones it names.</summary>
		public Task RefuseEveryCommandAsync()
			=> AllowAsync([.. Controller.Permissions.Permissions.Select(static permission => permission.CommandId)], false);

		public async Task<McpClient> ConnectAsync()
		{
			NamedPipeClientStream pipe = UserPipeOperations.CreateClient(UserPipeOperations.PipeName(PipePrefix, name));

			await pipe.ConnectAsync(5000);

			McpClient client = await McpClient.CreateAsync(new StreamClientTransport(pipe, pipe));

			_clients.Add((client, pipe));

			return client;
		}

		public async ValueTask DisposeAsync()
		{
			foreach ((McpClient client, NamedPipeClientStream pipe) in _clients)
			{
				try
				{
					await client.DisposeAsync();
					await pipe.DisposeAsync();
				}
				catch (Exception)
				{
					// The bridge may have stopped under a test that checks what a client sees then.
				}
			}

			await Studio.DisposeAsync();
		}
	}

	private static Task<Kit> StartAsync(Action<StudioHarness>? seed = null, params MessageBoxOutcome[] answers)
		=> StartAsync(seed, existingRoot: null, answers);

	// The kit refuses every command first, so a test allows exactly the commands that it names; the recommended commands have a test of their own.
	private static async Task<Kit> StartAsync(Action<StudioHarness>? seed, string? existingRoot, params MessageBoxOutcome[] answers)
	{
		string name = $"t{Guid.NewGuid():N}"[..20];
		var prompt = new Prompt();
		var messages = new ScriptedMessageBox(answers);
		var review = new ScriptedAgentChangePrompt();

		StudioHarness studio = await StudioHarness.StartAsync(
			seed: seed,
			existingRoot: existingRoot,
			configure: services =>
			{
				services.AddSingleton<IMessageBoxService>(messages);
				services.AddSingleton<IAgentChangePrompt>(review);

				// The bridge of the test is on a pipe of its own and asks a prompt that the test answers.
				services.RemoveAll<AgentBridgeHost>();
				services.AddSingleton(provider => new AgentBridgeHost(
					provider.GetRequiredService<CommandHost>(),
					AgentAllowRule.None,
					prompt,
					new AgentBridgeOptions { Name = name, Instructions = "test", RefusalCooldown = TimeSpan.Zero }));
			});

		var kit = new Kit(studio, prompt, messages, review, name);

		await kit.RefuseEveryCommandAsync();

		return kit;
	}

	private static async Task<CallToolResult> CallAsync(McpClient client, string tool, string argumentsJson = "{}")
	{
		using var document = JsonDocument.Parse(argumentsJson);

		var arguments = document.RootElement.EnumerateObject().ToDictionary(static property => property.Name, static property => property.Value.Clone());

		return await client.CallToolAsync(new CallToolRequestParams { Name = tool, Arguments = arguments });
	}

	private static string TextOf(CallToolResult result)
		=> ((TextContentBlock)result.Content[0]).Text;

	private static Task<CallToolResult> RunAsync(McpClient client, string id, string argumentsJson = "{}")
		=> CallAsync(client, "run_command", $"{{\"id\":\"{id}\",\"arguments\":{argumentsJson}}}");

	[TestMethod]
	public void TheBridge_IsOffByDefault_AndTheRecommendedCommandsAreTheOnesThatReadOrThatTheUserReviews() => WpfTestHost.RunAsync(async () =>
	{
		await using Kit kit = await StartAsync();

		Assert.IsFalse(kit.Bridge.IsRunning, "Opening a project never turns the bridge on.");
		Assert.IsFalse(kit.Agents.Get(AgentTools.TombIdeId).Enabled, "The switch is off by default.");
		Assert.IsFalse(kit.Agents.Get(AgentTools.TombIdeId).AutoMode, "Auto mode is off by default.");

		// The choices of the kit go back to the recommendations.
		Assert.IsTrue(kit.Agents.Update(AgentTools.TombIdeId, static current => current.WithRecommendedCommands()).IsSaved);

		CollectionAssert.AreEquivalent(
			StudioAgentDefinition.CommandIds.Where(static id => id != AgentCommandIds.Build).ToArray(),
			kit.Bridge.AllowRule.CommandIds.ToArray(),
			"Every command that reads, opens, moves the caret or proposes a change that the user reviews is recommended; the build, which saves the files, starts off.");
		Assert.IsFalse(kit.Controller.Permissions.Find(AgentCommandIds.Build)!.IsRecommended);
	});

	[TestMethod]
	public void TheRule_FollowsTheChoicesOfTheUser_AndNoRuleCanNameACommandThatControlsTheBridge() => WpfTestHost.RunAsync(async () =>
	{
		await using Kit kit = await StartAsync();

		Assert.AreEqual(0, kit.Bridge.AllowRule.CommandIds.Count, "The kit refused every command.");

		await kit.AllowAsync(Allow.ListProblems, true);
		await kit.AllowAsync(Allow.Build, true);

		CollectionAssert.AreEquivalent(new[] { "editor.getDiagnostics", "editor.getWorkspaceDiagnostics", "build.start" }, kit.Bridge.AllowRule.CommandIds.ToArray());

		// The rule changes with the settings, without a restart of the bridge.
		await kit.AllowAsync(Allow.Build, false);
		await WpfTestHost.WaitUntilAsync(() => !kit.Bridge.AllowRule.CommandIds.Contains("build.start"), "the build permission is taken away");

		Assert.IsFalse(StudioAgentDefinition.CommandIds.Any(static id => id.StartsWith(AgentAllowRule.ReservedPrefix, StringComparison.Ordinal)), "The setup command and the switch are the user's, never an agent's.");
		Assert.ThrowsException<ArgumentException>(() => new AgentAllowRule(["agent.copySetup"]));
		Assert.ThrowsException<ArgumentException>(() => new AgentAllowRule(["agent.toggle"]));
	});

	[TestMethod]
	public void ResetOnTheAgentsPage_DropsTheCommandChoicesOfEveryTool_AndKeepsTheChoicesMadeAfterIt() => WpfTestHost.RunAsync(async () =>
	{
		await using Kit kit = await StartAsync();

		Assert.IsTrue(kit.Agents.Update(AgentTools.WadToolId, static current => current with { Enabled = true, CommandChoices = new Dictionary<string, bool> { ["wad.info"] = false } }).IsSaved);

		var page = new AgentSuiteViewModel(kit.Agents, kit.Controller.Tool, [new AgentToolPermissions(kit.Controller.Tool, kit.Controller.Permissions)], static () => new LocalizationService(), copyText: static _ => true);

		page.ResetToDefaults();

		Assert.IsTrue(page.HasChanges, "The command choices that the page does not list are a change too.");

		// After the reset the user refuses one recommended command of TombIDE again.
		page.HomeTool.Permissions.First(static item => item.Permission.CommandId == AgentCommandIds.GetContext).IsAllowed = false;

		Assert.IsNull(page.Apply());

		AgentToolSettings wadTool = kit.Agents.Get(AgentTools.WadToolId);
		AgentToolSettings tombIde = kit.Agents.Get(AgentTools.TombIdeId);

		Assert.IsFalse(wadTool.Enabled);
		Assert.AreEqual(0, wadTool.CommandChoices.Count, "The choices of a tool that this process does not run are dropped.");
		CollectionAssert.AreEquivalent(new[] { AgentCommandIds.GetContext }, tombIde.CommandChoices.Keys.ToArray(), "Only the choice made after the reset is kept.");
	});

	[TestMethod]
	public void TheAgentSettingsOfAnEarlierVersion_MoveIntoTheAgentSettingsOfTheSuiteOnce() => WpfTestHost.RunAsync(async () =>
	{
		string folder = Path.Combine(Path.GetTempPath(), "studio-tests", Guid.NewGuid().ToString("N"));
		string agentFile = Path.Combine(folder, "AgentSettings.json");
		string earlierFile = Path.Combine(folder, StudioSettingsOptions.EarlierAgentFileName);

		Directory.CreateDirectory(folder);
		File.WriteAllText(earlierFile, """{ "version": 1, "agent.enabled": true, "agent.allow.readDocument": true, "agent.allow.build": true }""");

		try
		{
			await using (StudioHarness studio = await StudioHarness.StartAsync(configure: services => services.AddSingleton(new StudioSettingsOptions(Path.Combine(folder, "settings.json"), agentFile) { EarlierAgentSettingsFile = earlierFile })))
			{
				AgentToolSettings moved = studio.Services.GetRequiredService<SuiteAgentSettingsStore>().Get(AgentTools.TombIdeId);
				AgentAllowRule rule = studio.Services.GetRequiredService<AgentToolController>().Permissions.CreateRule(moved);

				Assert.IsTrue(moved.Enabled, "The switch moved in.");
				Assert.IsFalse(moved.AutoMode);
				CollectionAssert.AreEquivalent(new[] { AgentCommandIds.GetContext, AgentCommandIds.Build }, rule.CommandIds.ToArray(), "Exactly what the user had allowed, and nothing that the earlier version had off.");
			}

			// The user turns the bridge off; the earlier file, which still says on, does not move in again.
			using (var store = new SuiteAgentSettingsStore(agentFile))
			{
				store.Load();
				_ = store.Update(AgentTools.TombIdeId, static current => current with { Enabled = false });
			}

			await using (StudioHarness studio = await StudioHarness.StartAsync(configure: services => services.AddSingleton(new StudioSettingsOptions(Path.Combine(folder, "settings.json"), agentFile) { EarlierAgentSettingsFile = earlierFile })))
				Assert.IsFalse(studio.Services.GetRequiredService<SuiteAgentSettingsStore>().Get(AgentTools.TombIdeId).Enabled);
		}
		finally
		{
			Directory.Delete(folder, recursive: true);
		}
	});

	[TestMethod]
	public void AnAgent_SeesOnlyTheCommandsThatAreAllowed_AndTheOthersDoNotExistForIt() => WpfTestHost.RunAsync(async () =>
	{
		await using Kit kit = await StartAsync();

		await kit.AllowAsync(Allow.ReadDocument, true);
		await kit.SwitchAsync(true);
		await WpfTestHost.WaitUntilAsync(() => kit.Bridge.IsRunning, "the bridge is on");

		McpClient agent = await kit.ConnectAsync();
		string listed = TextOf(await CallAsync(agent, "list_commands"));

		StringAssert.Contains(listed, "editor.getContext");
		Assert.IsFalse(listed.Contains("build.start", StringComparison.Ordinal), listed);
		Assert.IsFalse(listed.Contains("editor.proposeChange", StringComparison.Ordinal), listed);
		Assert.IsFalse(listed.Contains("file.save", StringComparison.Ordinal), "No command of the studio but the allowed ones: " + listed);

		// A command that is not allowed answers like a command that does not exist, and asks nothing.
		foreach (string id in new[] { "build.start", "search.query", "search.findInFiles", "editor.openDocument", "editor.proposeChange", "file.save", "file.exit", "agent.copySetup", "build.run" })
		{
			CallToolResult refused = await RunAsync(agent, id);

			Assert.IsTrue(refused.IsError == true, id + " ran.");
			StringAssert.StartsWith(TextOf(refused), "NotFound", id);
		}

		Assert.AreEqual(0, kit.Prompt.Requests.Count, "A refused call never asks the user.");
	});

	[TestMethod]
	public void TheUser_IsAskedFirst_ForTheFirstRunOfACommandInASession_AndARefusalRunsNothing() => WpfTestHost.RunAsync(async () =>
	{
		await using Kit kit = await StartAsync(static studio => File.WriteAllText(Path.Combine(studio.ScriptFolder, "Script.txt"), "[Language]\r\nFile= 0,English.txt\r\n"));

		await kit.AllowAsync(Allow.ReadDocument, true);
		await kit.SwitchAsync(true);
		await WpfTestHost.WaitUntilAsync(() => kit.Bridge.IsRunning, "the bridge is on");

		McpClient agent = await kit.ConnectAsync();

		kit.Prompt.Answer = AgentApprovalDecision.Deny;

		CallToolResult refused = await RunAsync(agent, "editor.getContext");

		Assert.IsTrue(refused.IsError == true);
		StringAssert.StartsWith(TextOf(refused), "Refused");
		Assert.AreEqual(1, kit.Prompt.Requests.Count);
		Assert.AreEqual("editor.getContext", kit.Prompt.Requests[0].CommandId);

		kit.Prompt.Answer = AgentApprovalDecision.AllowForSession;

		CallToolResult allowed = await RunAsync(agent, "editor.getContext");

		Assert.IsTrue(allowed.IsError != true, TextOf(allowed));
		StringAssert.Contains(TextOf(allowed), "Script.txt", "The agent reads the active document.");

		_ = await RunAsync(agent, "editor.getContext");

		Assert.AreEqual(2, kit.Prompt.Requests.Count, "An allowance for the session is not asked again.");
	});

	[TestMethod]
	public void AChangeThatAnAgentProposes_IsReviewedByTheUser_AppliedUnsaved_AndOneUndoStep() => WpfTestHost.RunAsync(async () =>
	{
		await using Kit kit = await StartAsync(static studio => File.WriteAllText(Path.Combine(studio.ScriptFolder, "Script.txt"), "[Language]\r\nFile= 0,English.txt\r\n"));

		// The user rejects the first proposal and applies the second.
		kit.Review.Answer = static _ => Task.FromResult(false);

		await kit.AllowAsync(Allow.ProposeChange, true);
		await kit.SwitchAsync(true);
		await WpfTestHost.WaitUntilAsync(() => kit.Bridge.IsRunning, "the bridge is on");

		var documents = kit.Studio.Services.GetRequiredService<DocumentSession>();
		EditorTab tab = documents.Layout.ActiveTab!;
		var view = DocumentSession.GetView(tab)!;
		string scriptPath = Path.Combine(kit.Studio.ScriptFolder, "Script.txt");
		McpClient agent = await kit.ConnectAsync();

		string arguments = $$"""{ "description": "Name the language file", "edits": [ { "path": "{{scriptPath.Replace("\\", "\\\\", StringComparison.Ordinal)}}", "oldText": "English.txt", "newText": "German.txt" } ] }""";

		// The user rejects first: nothing changes.
		CallToolResult rejected = await RunAsync(agent, "editor.proposeChange", arguments);

		Assert.IsTrue(rejected.IsError != true, TextOf(rejected));
		Assert.AreEqual("[Language]\r\nFile= 0,English.txt\r\n", view.Editor.Text);
		Assert.AreEqual(1, kit.Review.Shown.Count);
		CollectionAssert.AreEqual(new[] { "- File= 0,English.txt", "+ File= 0,German.txt" }, kit.Review.Shown[0].Documents[0].Hunks[0].Lines.Select(static line => line.Marker + line.Text).ToArray(), "The review shows what changes.");
		Assert.AreEqual("Name the language file", kit.Review.Shown[0].Description);

		kit.Review.Answer = static _ => Task.FromResult(true);

		// Then the user applies it: the open document has the text, unsaved, and the file on disk is untouched.
		CallToolResult applied = await RunAsync(agent, "editor.proposeChange", arguments);

		Assert.IsTrue(applied.IsError != true, TextOf(applied));
		StringAssert.Contains(view.Editor.Text, "German.txt");
		Assert.IsTrue(documents.IsModified(tab.DocumentUri), "An applied change stays unsaved: the user saves it.");
		StringAssert.Contains(File.ReadAllText(scriptPath), "English.txt");
		Assert.IsFalse(File.ReadAllText(scriptPath).Contains("German.txt", StringComparison.Ordinal));

		_ = await documents.Undo.UndoAsync(documents.Undo.GetOrCreateHistory(tab.DocumentUri));

		await WpfTestHost.WaitUntilAsync(() => view.Editor.Text == "[Language]\r\nFile= 0,English.txt\r\n", "one undo step takes the change back");
	});

	[TestMethod]
	public void AnAgent_CanFindInFilesAndBuild_WhenTheUserAllowedIt() => WpfTestHost.RunAsync(async () =>
	{
		string preset = Path.Combine(AppContext.BaseDirectory, "TIDE", "Templates", "Presets", "TRNG.zip");

		await using Kit kit = await StartAsync(studio => ZipFile.ExtractToDirectory(preset, studio.Root));

		await kit.AllowAsync(Allow.FindInFiles, true);
		await kit.AllowAsync(Allow.Build, true);
		await kit.AllowAsync(Allow.ListProblems, true);
		await kit.SwitchAsync(true);
		await WpfTestHost.WaitUntilAsync(() => kit.Bridge.IsRunning, "the bridge is on");

		McpClient agent = await kit.ConnectAsync();

		CallToolResult found = await RunAsync(agent, "search.query", """{ "text": "[Language]", "matchCase": true }""");

		Assert.IsTrue(found.IsError != true, TextOf(found));
		StringAssert.Contains(TextOf(found), "Script.txt");

		CallToolResult problems = await RunAsync(agent, "editor.getWorkspaceDiagnostics");

		Assert.IsTrue(problems.IsError != true, TextOf(problems));
	});

	[TestMethod]
	public void TheGoToPermission_AllowsSelectAndRevealToo_SoItsTextIsTrue() => WpfTestHost.RunAsync(async () =>
	{
		await using Kit kit = await StartAsync();

		await kit.AllowAsync(Allow.GoTo, true);
		await kit.SwitchAsync(true);
		await WpfTestHost.WaitUntilAsync(() => kit.Bridge.IsRunning, "the bridge is on");

		McpClient agent = await kit.ConnectAsync();
		string listed = TextOf(await CallAsync(agent, "list_commands"));

		foreach (string id in new[] { "editor.goTo", "editor.select", "editor.revealLine" })
			StringAssert.Contains(listed, id, "The permission names " + id + ".");

		Assert.IsFalse(listed.Contains("editor.runCommand", StringComparison.Ordinal), "A permission never reaches runCommand.");
	});

	[TestMethod]
	public void APathThatLeadsOutsideTheScriptFolder_ByAJunctionOrByDots_IsRefused_AndNoFileOpens() => WpfTestHost.RunAsync(async () =>
	{
		await using Kit kit = await StartAsync();

		await kit.AllowAsync(Allow.OpenFile, true);
		await kit.AllowAsync(Allow.ReadDocument, true);
		await kit.SwitchAsync(true);
		await WpfTestHost.WaitUntilAsync(() => kit.Bridge.IsRunning, "the bridge is on");

		string outside = Path.Combine(kit.Studio.Root, "Outside");
		string junction = Path.Combine(kit.Studio.ScriptFolder, "Link");
		string inside = Path.Combine(kit.Studio.ScriptFolder, "Inside.txt");

		_ = Directory.CreateDirectory(outside);
		File.WriteAllText(Path.Combine(outside, "secret.txt"), "secret\r\n");
		File.WriteAllText(inside, "inside\r\n");

		JunctionHelper.Create(junction, outside);

		try
		{
			var documents = kit.Studio.Services.GetRequiredService<DocumentSession>();
			McpClient agent = await kit.ConnectAsync();

			static string Json(string path)
				=> $$"""{ "path": "{{path.Replace("\\", "\\\\", StringComparison.Ordinal)}}" }""";

			CallToolResult ok = await RunAsync(agent, "editor.openDocument", Json(inside));

			Assert.IsTrue(ok.IsError != true, TextOf(ok));
			Assert.IsNotNull(documents.Layout.FindTab(Nickelony.Toolkit.LocalPaths.DocumentUri.FromLocalPath(inside)), "An ordinary file of the folder opens.");

			foreach (string refused in new[] { Path.Combine(junction, "secret.txt"), Path.Combine(kit.Studio.ScriptFolder, "..", "Outside", "secret.txt"), @"C:\Windows\win.ini" })
			{
				CallToolResult result = await RunAsync(agent, "editor.openDocument", Json(refused));

				Assert.IsTrue(result.IsError == true || !TextOf(result).Contains("secret", StringComparison.Ordinal), refused + ": " + TextOf(result));
				Assert.IsNull(documents.Layout.FindTab(Nickelony.Toolkit.LocalPaths.DocumentUri.FromLocalPath(Path.Combine(outside, "secret.txt"))), refused + " opened the file outside.");
				Assert.IsNull(documents.Layout.FindTab(Nickelony.Toolkit.LocalPaths.DocumentUri.FromLocalPath(Path.Combine(junction, "secret.txt"))), refused + " opened the file behind the link.");
			}
		}
		finally
		{
			JunctionHelper.Delete(junction);
		}
	});

	[TestMethod]
	public void AScriptFolderOnAJunction_OpensEachFileOnce_UnderTheSpellingOfTheWorkspace() => WpfTestHost.RunAsync(async () =>
	{
		string real = Path.Combine(Path.GetTempPath(), "studio-tests", Guid.NewGuid().ToString("N"));
		string alias = real + "-alias";

		_ = Directory.CreateDirectory(Path.Combine(real, "Script"));
		File.WriteAllText(Path.Combine(real, "Script", "Inside.txt"), "inside" + Environment.NewLine);
		JunctionHelper.Create(alias, real);

		try
		{
			// The workspace spells its script folder through the junction.
			await using Kit kit = await StartAsync(seed: null, existingRoot: alias);

			await kit.AllowAsync(Allow.OpenFile, true);
			await kit.AllowAsync(Allow.ReadDocument, true);
			await kit.SwitchAsync(true);
			await WpfTestHost.WaitUntilAsync(() => kit.Bridge.IsRunning, "the bridge is on");

			var documents = kit.Studio.Services.GetRequiredService<DocumentSession>();
			McpClient agent = await kit.ConnectAsync();
			string spelled = Path.Combine(kit.Studio.ScriptFolder, "Inside.txt");

			static string Json(string path)
				=> $$"""{ "path": "{{path.Replace("\\", "\\\\", StringComparison.Ordinal)}}" }""";

			Assert.IsTrue(spelled.StartsWith(alias, StringComparison.OrdinalIgnoreCase), "The folder of the workspace is spelled through the junction.");

			// Once by the spelling of the workspace and once by the real spelling of the same file.
			foreach (string path in new[] { spelled, Path.Combine(real, "Script", "Inside.txt") })
			{
				CallToolResult result = await RunAsync(agent, "editor.openDocument", Json(path));

				Assert.IsTrue(result.IsError != true, TextOf(result));
			}

			Assert.IsNotNull(documents.Layout.FindTab(Nickelony.Toolkit.LocalPaths.DocumentUri.FromLocalPath(spelled)), "The tab has the URI of the workspace spelling.");
			Assert.AreEqual(1, documents.Layout.Groups.SelectMany(static group => group.Tabs).Count(), "The file is open once.");
		}
		finally
		{
			JunctionHelper.Delete(alias);

			if (Directory.Exists(real))
				Directory.Delete(real, recursive: true);
		}
	});

	[TestMethod]
	public void AChangeProposedByTheRealPath_OfAFileOpenUnderTheAlias_GoesIntoTheUnsavedBufferOfTheOneTab() => WpfTestHost.RunAsync(async () =>
	{
		string real = Path.Combine(Path.GetTempPath(), "studio-tests", Guid.NewGuid().ToString("N"));
		string alias = real + "-alias";

		_ = Directory.CreateDirectory(Path.Combine(real, "Script"));
		File.WriteAllText(Path.Combine(real, "Script", "Inside.txt"), "on disk" + Environment.NewLine);
		JunctionHelper.Create(alias, real);

		try
		{
			await using Kit kit = await StartAsync(seed: null, existingRoot: alias);

			await kit.AllowAsync(Allow.OpenFile, true);
			await kit.AllowAsync(Allow.ProposeChange, true);
			await kit.SwitchAsync(true);
			await WpfTestHost.WaitUntilAsync(() => kit.Bridge.IsRunning, "the bridge is on");

			kit.Review.Answer = static _ => Task.FromResult(true);

			var documents = kit.Studio.Services.GetRequiredService<DocumentSession>();
			string spelled = Path.Combine(kit.Studio.ScriptFolder, "Inside.txt");
			string realPath = Path.Combine(real, "Script", "Inside.txt");
			EditorTab tab = await documents.OpenAsync(spelled) ?? throw new AssertFailedException("The file did not open.");
			var editor = (DocumentSession.GetView(tab) ?? throw new AssertFailedException("The tab has no editor.")).Editor;

			// The user has typed, and has not saved.
			editor.Document.Text = "in the buffer" + Environment.NewLine;

			Assert.IsTrue(documents.IsModified(tab.DocumentUri), "The buffer is dirty.");

			McpClient agent = await kit.ConnectAsync();

			// The agent names the file by its real path and edits text that only the buffer has: the disk text would not hold it.
			string arguments = $$"""{ "description": "Edit the buffer", "edits": [ { "path": "{{realPath.Replace("\\", "\\\\", StringComparison.Ordinal)}}", "oldText": "in the buffer", "newText": "in the edited buffer" } ] }""";

			CallToolResult applied = await RunAsync(agent, "editor.proposeChange", arguments);

			Assert.IsTrue(applied.IsError != true, TextOf(applied));
			StringAssert.Contains(editor.Text, "in the edited buffer");
			Assert.AreEqual(1, documents.Layout.Groups.SelectMany(static group => group.Tabs).Count(), "The edit went into the open tab; no second tab was opened.");
			Assert.IsTrue(documents.IsModified(tab.DocumentUri));
			Assert.IsFalse(File.ReadAllText(realPath).Contains("buffer", StringComparison.Ordinal), "The file on disk is untouched.");
		}
		finally
		{
			JunctionHelper.Delete(alias);

			if (Directory.Exists(real))
				Directory.Delete(real, recursive: true);
		}
	});

	// A script folder on a junction: the studio spells its files through the alias, and an agent may name them by the real path.
	private static async Task WithAliasedScriptFolderAsync(Func<Kit, string, Task> body)
	{
		string real = Path.Combine(Path.GetTempPath(), "studio-tests", Guid.NewGuid().ToString("N"));
		string alias = real + "-alias";

		try
		{
			_ = Directory.CreateDirectory(Path.Combine(real, "Script"));
			File.WriteAllText(Path.Combine(real, "Script", "Inside.txt"), "on disk" + Environment.NewLine);
			JunctionHelper.Create(alias, real);

			await using Kit kit = await StartAsync(seed: null, existingRoot: alias);

			await kit.AllowAsync(Allow.OpenFile, true);
			await kit.AllowAsync(Allow.ProposeChange, true);
			await kit.SwitchAsync(true);
			await WpfTestHost.WaitUntilAsync(() => kit.Bridge.IsRunning, "the bridge is on");

			kit.Review.Answer = static _ => Task.FromResult(true);

			await body(kit, real);
		}
		finally
		{
			JunctionHelper.Delete(alias);

			if (Directory.Exists(real))
				Directory.Delete(real, recursive: true);
		}
	}

	private static string ProposeJson(string path, string oldText, string newText)
		=> $$"""{ "description": "Edit", "edits": [ { "path": "{{path.Replace("\\", "\\\\", StringComparison.Ordinal)}}", "oldText": "{{oldText}}", "newText": "{{newText}}" } ] }""";

	private static int TabCount(DocumentSession documents)
		=> documents.Layout.Groups.SelectMany(static group => group.Tabs).Count();

	[TestMethod]
	public void ATabThatTheUserOpenedByTheRealPath_IsTheTabOfTheAlias_AndTheAgentEditsItsBuffer() => WpfTestHost.RunAsync(() => WithAliasedScriptFolderAsync(async (kit, real) =>
	{
		var documents = kit.Studio.Services.GetRequiredService<DocumentSession>();
		string spelled = Path.Combine(kit.Studio.ScriptFolder, "Inside.txt");
		string realPath = Path.Combine(real, "Script", "Inside.txt");

		// The user opens the file by the real path (the Open dialog, a drag from Explorer); the studio keys the tab by the spelling of the workspace.
		EditorTab tab = await documents.OpenAsync(realPath) ?? throw new AssertFailedException("The file did not open.");
		var editor = (DocumentSession.GetView(tab) ?? throw new AssertFailedException("The tab has no editor.")).Editor;

		Assert.AreEqual(Nickelony.Toolkit.LocalPaths.DocumentUri.FromLocalPath(spelled), tab.DocumentUri, "The tab has the URI of the workspace spelling.");

		editor.Document.Text = "in the buffer" + Environment.NewLine;

		McpClient agent = await kit.ConnectAsync();
		CallToolResult applied = await RunAsync(agent, "editor.proposeChange", ProposeJson(realPath, "in the buffer", "in the edited buffer"));

		Assert.IsTrue(applied.IsError != true, TextOf(applied));
		StringAssert.Contains(editor.Text, "in the edited buffer");
		Assert.AreEqual(1, TabCount(documents), "One tab holds the file.");
		Assert.IsFalse(File.ReadAllText(realPath).Contains("buffer", StringComparison.Ordinal), "The file on disk is untouched.");
	}));

	[TestMethod]
	public void ATabOfTheAlias_IsFound_WhenTheUserOpensTheRealPathAfterwards() => WpfTestHost.RunAsync(() => WithAliasedScriptFolderAsync(async (kit, real) =>
	{
		var documents = kit.Studio.Services.GetRequiredService<DocumentSession>();
		string spelled = Path.Combine(kit.Studio.ScriptFolder, "Inside.txt");

		EditorTab first = await documents.OpenAsync(spelled) ?? throw new AssertFailedException("The file did not open.");
		EditorTab second = await documents.OpenAsync(Path.Combine(real, "Script", "Inside.txt")) ?? throw new AssertFailedException("The file did not open again.");

		Assert.AreSame(first, second);
		Assert.AreEqual(1, TabCount(documents));
	}));

	[TestMethod]
	public void AFileOutsideTheScriptFolder_OpensWithTheSpellingOfTheUser() => WpfTestHost.RunAsync(() => WithAliasedScriptFolderAsync(async (kit, _) =>
	{
		var documents = kit.Studio.Services.GetRequiredService<DocumentSession>();
		string notes = Path.Combine(kit.Studio.Root, "Notes.txt");

		File.WriteAllText(notes, "notes");

		EditorTab tab = await documents.OpenAsync(notes) ?? throw new AssertFailedException("The file did not open.");

		Assert.AreEqual(Nickelony.Toolkit.LocalPaths.DocumentUri.FromLocalPath(notes), tab.DocumentUri);
	}));

	[TestMethod]
	public void OneFileNamedTwiceInAProposal_BySpellingsOfOnePath_IsRefusedWithoutAReview() => WpfTestHost.RunAsync(() => WithAliasedScriptFolderAsync(async (kit, real) =>
	{
		var documents = kit.Studio.Services.GetRequiredService<DocumentSession>();
		string spelled = Path.Combine(kit.Studio.ScriptFolder, "Inside.txt");
		string realPath = Path.Combine(real, "Script", "Inside.txt");
		int tabs = TabCount(documents);
		McpClient agent = await kit.ConnectAsync();

		static string Escaped(string path)
			=> path.Replace("\\", "\\\\", StringComparison.Ordinal);

		string arguments = $$"""{ "description": "Edit", "edits": [ { "path": "{{Escaped(spelled)}}", "oldText": "on disk", "newText": "on disk plus" }, { "path": "{{Escaped(realPath)}}", "oldText": "on disk", "newText": "on disk plus" } ] }""";

		CallToolResult result = await RunAsync(agent, "editor.proposeChange", arguments);

		Assert.IsTrue(result.IsError == true, TextOf(result));
		StringAssert.Contains(TextOf(result), "Inside.txt is named twice in one change");
		Assert.AreEqual(0, kit.Review.Shown.Count, "The user is not asked.");
		Assert.AreEqual(tabs, TabCount(documents), "Nothing opened.");
		Assert.AreEqual("on disk" + Environment.NewLine, File.ReadAllText(realPath));
	}));

	// The link is swapped while the user reviews, which is the window that the apply must close: it looks at the links again before it opens anything.
	private static async Task SwapWhileReviewingAsync(string expectedMessage, bool outsideTarget)
	{
		await using Kit kit = await StartAsync(static studio =>
		{
			_ = Directory.CreateDirectory(Path.Combine(studio.ScriptFolder, "Sub"));
			File.WriteAllText(Path.Combine(studio.ScriptFolder, "Sub", "x.txt"), "hello" + Environment.NewLine);
			File.WriteAllText(Path.Combine(studio.ScriptFolder, "Script.txt"), "[Language]\r\nFile= 0,English.txt\r\n");
		});

		await kit.AllowAsync(Allow.ProposeChange, true);
		await kit.SwitchAsync(true);
		await WpfTestHost.WaitUntilAsync(() => kit.Bridge.IsRunning, "the bridge is on");

		string script = kit.Studio.ScriptFolder;
		string sub = Path.Combine(script, "Sub");
		string moved = Path.Combine(script, "SubMoved");
		string target = outsideTarget ? Path.Combine(kit.Studio.Root, "Outside") : Path.Combine(script, "Other");

		try
		{
			_ = Directory.CreateDirectory(target);
			File.WriteAllText(Path.Combine(target, "x.txt"), "hello" + Environment.NewLine);

			var documents = kit.Studio.Services.GetRequiredService<DocumentSession>();
			int tabs = TabCount(documents);

			kit.Review.Answer = _ =>
			{
				Directory.Move(sub, moved);
				JunctionHelper.Create(sub, target);

				return Task.FromResult(true);
			};

			McpClient agent = await kit.ConnectAsync();
			CallToolResult result = await RunAsync(agent, "editor.proposeChange", ProposeJson(Path.Combine(sub, "x.txt"), "hello", "changed"));

			Assert.AreEqual(1, kit.Review.Shown.Count, "The user was asked once.");
			Assert.IsTrue(result.IsError == true, TextOf(result));
			StringAssert.Contains(TextOf(result), Path.Combine("Sub", "x.txt") + expectedMessage);
			Assert.IsFalse(TextOf(result).Contains(Path.GetFileName(target), StringComparison.Ordinal), "The message does not name where the link leads.");
			Assert.AreEqual(tabs, TabCount(documents), "Nothing was opened.");
			Assert.AreEqual("hello" + Environment.NewLine, File.ReadAllText(Path.Combine(target, "x.txt")), "The file behind the link is untouched.");
			Assert.AreEqual("hello" + Environment.NewLine, File.ReadAllText(Path.Combine(moved, "x.txt")), "The file that was reviewed is untouched.");
		}
		finally
		{
			// Only a junction goes: when the swap did not happen, the folder is the real one and the cleanup of the harness removes it, so the assertion above is the one that shows.
			if (Directory.Exists(sub) && new DirectoryInfo(sub).Attributes.HasFlag(FileAttributes.ReparsePoint))
				JunctionHelper.Delete(sub);
		}
	}

	[TestMethod]
	public void AFolderThatBecomesALinkOutOfTheScriptFolder_WhileTheUserReviews_IsRefused_AndNothingOpens() => WpfTestHost.RunAsync(()
		=> SwapWhileReviewingAsync(" could not be opened, so nothing was applied.", outsideTarget: true));

	[TestMethod]
	public void AFolderThatBecomesALinkToAnotherFolderOfTheScript_WhileTheUserReviews_IsRefusedAsChanged() => WpfTestHost.RunAsync(()
		=> SwapWhileReviewingAsync(" changed while the change was under review, so nothing was applied.", outsideTarget: false));

	[TestMethod]
	public void ATabThatTheApplyOpened_IsClosedAgain_WhenTheChangeIsRefusedAfterwards_AndATabOfTheUserStays() => WpfTestHost.RunAsync(async () =>
	{
		await using Kit kit = await StartAsync(static studio =>
		{
			File.WriteAllText(Path.Combine(studio.ScriptFolder, "Script.txt"), "[Language]\r\nFile= 0,English.txt\r\n");
			File.WriteAllText(Path.Combine(studio.ScriptFolder, "Opened.txt"), "hello" + Environment.NewLine);
			File.WriteAllText(Path.Combine(studio.ScriptFolder, "Closed.txt"), "hello" + Environment.NewLine);
		});

		await kit.AllowAsync(Allow.ProposeChange, true);
		await kit.SwitchAsync(true);
		await WpfTestHost.WaitUntilAsync(() => kit.Bridge.IsRunning, "the bridge is on");

		var documents = kit.Studio.Services.GetRequiredService<DocumentSession>();
		string opened = Path.Combine(kit.Studio.ScriptFolder, "Opened.txt");
		string closed = Path.Combine(kit.Studio.ScriptFolder, "Closed.txt");

		// One of the two files is a tab of the user already.
		_ = await documents.OpenAsync(opened) ?? throw new AssertFailedException("The file did not open.");

		int tabs = TabCount(documents);

		// The text of the file that no tab shows changes while the user reviews, so the apply, which opened the tab, finds another text than the one that was reviewed.
		kit.Review.Answer = _ =>
		{
			File.WriteAllText(closed, "hello, changed" + Environment.NewLine);

			return Task.FromResult(true);
		};

		static string Escaped(string path)
			=> path.Replace("\\", "\\\\", StringComparison.Ordinal);

		McpClient agent = await kit.ConnectAsync();
		string arguments = $$"""{ "description": "Edit", "edits": [ { "path": "{{Escaped(opened)}}", "oldText": "hello", "newText": "bye" }, { "path": "{{Escaped(closed)}}", "oldText": "hello", "newText": "bye" } ] }""";

		CallToolResult result = await RunAsync(agent, "editor.proposeChange", arguments);

		Assert.IsTrue(result.IsError == true, TextOf(result));
		StringAssert.Contains(TextOf(result), "changed while the change was under review");
		Assert.AreEqual(tabs, TabCount(documents), "The tab that the apply opened is closed again, and the tab of the user stays.");
		Assert.IsNotNull(documents.Layout.FindTab(Nickelony.Toolkit.LocalPaths.DocumentUri.FromLocalPath(opened)));
		Assert.IsNull(documents.Layout.FindTab(Nickelony.Toolkit.LocalPaths.DocumentUri.FromLocalPath(closed)));
	});

	[TestMethod]
	public void FindInFiles_StopsAtItsCap_AndSaysThereIsMore() => WpfTestHost.RunAsync(async () =>
	{
		await using Kit kit = await StartAsync(static studio =>
		{
			for (int file = 0; file < 6; file++)
				File.WriteAllText(Path.Combine(studio.ScriptFolder, $"Many{file}.txt"), string.Concat(Enumerable.Repeat("needle\r\n", 100)));
		});

		await kit.AllowAsync(Allow.FindInFiles, true);
		await kit.SwitchAsync(true);
		await WpfTestHost.WaitUntilAsync(() => kit.Bridge.IsRunning, "the bridge is on");

		McpClient agent = await kit.ConnectAsync();
		CallToolResult found = await RunAsync(agent, "search.query", """{ "text": "needle", "matchCase": true }""");

		Assert.IsTrue(found.IsError != true, TextOf(found));

		using var answer = JsonDocument.Parse(TextOf(found));
		JsonElement root = answer.RootElement;

		Assert.AreEqual(200, root.GetProperty("matches").GetArrayLength());
		Assert.IsTrue(root.GetProperty("hasMore").GetBoolean());
	});

	[TestMethod]
	public void TurningTheBridgeOff_StopsIt_AndAnAgentIsGone() => WpfTestHost.RunAsync(async () =>
	{
		await using Kit kit = await StartAsync();

		await kit.SwitchAsync(true);
		await WpfTestHost.WaitUntilAsync(() => kit.Bridge.IsRunning, "the bridge is on");

		await kit.SwitchAsync(false);
		await WpfTestHost.WaitUntilAsync(() => !kit.Bridge.IsRunning, "the bridge is off");

		using NamedPipeClientStream pipe = UserPipeOperations.CreateClient(UserPipeOperations.PipeName(PipePrefix, kit.Bridge.Name ?? "none"));

		await Assert.ThrowsExceptionAsync<TimeoutException>(() => pipe.ConnectAsync(300));
	});

	[TestMethod]
	public void CopyAgentSetup_PutsTheEntriesOfEveryToolOfTheSuiteOnTheClipboard_AndTheMenuSwitchFollowsTheFile() => WpfTestHost.RunAsync(async () =>
	{
		var clipboard = new RecordingClipboard();

		string name = $"t{Guid.NewGuid():N}"[..20];

		await using StudioHarness studio = await StudioHarness.StartAsync(configure: services =>
		{
			services.AddSingleton<IStudioClipboard>(clipboard);
			services.AddSingleton<IMessageBoxService>(new ScriptedMessageBox());
			services.RemoveAll<AgentBridgeHost>();
			services.AddSingleton(provider => new AgentBridgeHost(provider.GetRequiredService<CommandHost>(), AgentAllowRule.None, new Prompt(), new AgentBridgeOptions { Name = name }));
		});

		var host = studio.Provider.GetRequiredService<CommandHost>();
		var agents = studio.Services.GetRequiredService<SuiteAgentSettingsStore>();

		Assert.IsTrue(host.CanRun(AgentCommandIds.CopySetup), "The setup names the executables, so it is there whether the bridge runs or not.");

		_ = await host.RunAsync(new Nickelony.Toolkit.Commands.CommandRunRequest(AgentCommandIds.CopySetup));

		StringAssert.Contains(clipboard.Text, "--mcp-relay", "The entries name the relay argument of the executables.");

		foreach (AgentTool tool in AgentTools.All.Where(static tool => tool.IsAvailable))
			StringAssert.Contains(clipboard.Text, tool.ExecutableName, tool.Id);

		// The menu switch turns the bridge on in the agent settings of the suite, and shows a check mark while it is on.
		Assert.IsTrue(host.Catalog.TryGetDescriptor(AgentCommandIds.Toggle, out Nickelony.Toolkit.Commands.CommandDescriptor? toggle));
		Assert.IsFalse(toggle.IsChecked());

		_ = await host.RunAsync(new Nickelony.Toolkit.Commands.CommandRunRequest(AgentCommandIds.Toggle));
		await WpfTestHost.WaitUntilAsync(() => studio.Provider.GetRequiredService<AgentBridgeHost>().IsRunning, "the bridge is on");

		Assert.IsTrue(agents.Get(AgentTools.TombIdeId).Enabled);
		Assert.IsTrue(toggle.IsChecked());

		_ = await host.RunAsync(new Nickelony.Toolkit.Commands.CommandRunRequest(AgentCommandIds.Toggle));
		await WpfTestHost.WaitUntilAsync(() => !studio.Provider.GetRequiredService<AgentBridgeHost>().IsRunning, "the bridge is off");
	});

	private sealed class RecordingClipboard : IStudioClipboard
	{
		public string Text { get; private set; } = string.Empty;

		public void SetText(string text)
			=> Text = text;
	}
}
