using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.Commands;
using Nickelony.Toolkit.MessageBox;
using System.IO;
using System.Reflection;
using TombIDE.ScriptingStudio.Agent;
using TombIDE.ScriptingStudio.Building;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Features.Problems;
using TombIDE.ScriptingStudio.Hosting;
using TombIDE.ScriptingStudio.Languages.GameFlow;
using TombIDE.ScriptingStudio.Tests.Infrastructure;
using TombLib.LevelData;
using TombLib.Scripting.Building;
using TombLib.Scripting.Wpf.Editor;
using TombLib.Workbench.Commands;
using TombLib.Workbench.Dialogs;
using TombLib.Workbench.Settings;

namespace TombIDE.ScriptingStudio.Tests.Languages;

/// <summary>
/// The GameFlow module: the language of the TR2 and TR3 projects, its commands, its settings and the build.
/// </summary>
[TestClass]
public class GameFlowModuleTests
{
	private const string ScriptText = "OPTIONS:\r\n  GAME: TR3\r\nEND:\r\n\r\nLEVEL: Jungle\r\n  FILE: DATA\\JUNGLE\r\nEND:\r\n";

	private static Task<StudioHarness> StartAsync(TRVersion.Game game = TRVersion.Game.TR3, Action<IServiceCollection>? configure = null)
		=> StudioHarness.StartAsync(
			seed: static studio =>
			{
				File.WriteAllText(Path.Combine(studio.ScriptFolder, "Script.txt"), ScriptText);
				File.WriteAllText(Path.Combine(studio.ScriptFolder, "English.txt"), "Jungle\r\n");
			},
			configure: configure,
			gameVersion: game);

	private static async Task<CommandRunOutcome> RunAsync(StudioHarness studio, string id)
		=> (await studio.Provider.GetRequiredService<CommandHost>().RunAsync(new CommandRunRequest(id))).Outcome;

	[TestMethod]
	[DataRow(TRVersion.Game.TR2)]
	[DataRow(TRVersion.Game.TR3)]
	public void TheScriptOfATr2OrTr3Project_OpensWithTheGameFlowFeatures(TRVersion.Game game) => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync(game);

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		ScriptEditorView script = DocumentSession.GetView(documents.Layout.ActiveTab)!;

		Assert.AreEqual("gameFlow", script.ScriptLanguage.Id.Value);
		Assert.IsNotNull(script.Features!.Completion);
		Assert.IsNotNull(script.Features.Hover);
		Assert.IsNotNull(script.Features.Diagnostics);
		Assert.IsNotNull(script.Features.Folding);
		Assert.IsNotNull(script.Features.DocumentSymbols, "The blocks pin their header and feed the breadcrumbs and the Outline.");
		Assert.IsNull(script.Features.DiagnosticsSource, "GameFlow has no project-wide analysis.");
	});

	[TestMethod]
	public void TheModule_RegistersItsSettingsAndTheManualCommands_AndNoBuildOnSave() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		var registry = studio.Provider.GetRequiredService<ISettingsRegistry>();
		var commands = studio.Provider.GetRequiredService<CommandHost>();

		Assert.IsNotNull(registry.Find("gameFlow.build.pauseCompiler"));
		Assert.IsNull(registry.Find("gameFlow.build.onSave"), "The compilers are external programs: a save never starts them.");
		Assert.IsNull(registry.Find("irisScript.build.onSave"), "No IrisScript binding, no IrisScript page.");
		Assert.IsTrue(commands.CanRun(GameFlowCommandIds.OpenManual));
		Assert.IsTrue(commands.CanRun(GameFlowCommandIds.OpenExtraCommandsManual));
	});

	[TestMethod]
	public void TheCompilerWindowStaysOpenAfterABuild_UnlessTheUserTurnedItOff() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		var settings = studio.Services.GetRequiredService<ISettings>();

		Assert.IsTrue(settings.Get(GameFlowSettings.PauseCompiler), "The window is the only place that says why a build failed.");

		_ = await settings.SetAsync(GameFlowSettings.PauseCompiler, false);

		Assert.IsFalse(settings.Get(GameFlowSettings.PauseCompiler));
		Assert.IsTrue(settings.IsSet(GameFlowSettings.PauseCompiler, SettingScopes.User), "The choice is kept, although it was the default once.");
	});

	[TestMethod]
	public void TheManuals_OpenThroughTheShell_AndAMissingOneSaysSo() => WpfTestHost.RunAsync(async () =>
	{
		var shell = new RecordingShell();
		var messages = new ScriptedMessageBox(MessageBoxOutcome.OK);

		await using StudioHarness studio = await StartAsync(configure: services =>
		{
			services.AddSingleton<IFileShell>(shell);
			services.AddSingleton<IMessageBoxService>(messages);
		});

		_ = await RunAsync(studio, GameFlowCommandIds.OpenManual);
		_ = await RunAsync(studio, GameFlowCommandIds.OpenExtraCommandsManual);

		// Where the test output has the manuals the shell opens them; where it has not, the user is told, and never nothing happens.
		Assert.AreEqual(2, shell.Opened.Count + messages.Questions.Count);

		foreach (string opened in shell.Opened)
			StringAssert.Contains(opened, "GameFlow");
	});

	[TestMethod]
	public void TheBuild_RunsTheGameFlowBuilderOfTheProfile_AndAMissingCompilerIsAProblemNotADialog() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync(TRVersion.Game.TR3);

		var build = studio.Services.GetRequiredService<BuildService>();
		var problems = studio.Services.GetRequiredService<ProblemsService>();

		Assert.IsTrue(studio.Provider.GetRequiredService<CommandHost>().CanRun("build.run"), "A GameFlow profile has a builder.");

		BuildOutcome? outcome = await build.BuildAsync();

		Assert.IsNotNull(outcome);
		Assert.AreEqual(BuildState.Failed, build.State, "There is no GameFlow compiler in a test project, so the build fails without throwing.");
		Assert.IsTrue(problems.Tracker.Groups.Any(), "The failure is a problem of the list.");
	});

	[TestMethod]
	public void ABuildThatAnAgentAskedFor_IsOneOfAnAgent_WhichNeverWaitsAtTheCompilerWindow() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		List<ScriptBuildTrigger> triggers = Record(studio.Services);

		// The tool of the agent bridge of the studio, and the build that the agent tool of the project list asks the studio for.
		_ = await RunAsync(studio, AgentCommandIds.Build);
		CollectionAssert.AreEqual(new[] { ScriptBuildTrigger.Program }, triggers);

		IScriptingStudioHost host = studio.Provider.GetRequiredService<IScriptingStudioHostFactory>().Create(studio.Services.GetRequiredService<ProjectScope>().Source);

		try
		{
			var scope = (AsyncServiceScope)typeof(ScriptingStudioHost).GetField("_scope", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(host)!;
			triggers = Record(scope.ServiceProvider);

			_ = await host.BuildScriptAsync();
			CollectionAssert.AreEqual(new[] { ScriptBuildTrigger.Program }, triggers);
		}
		finally
		{
			await host.StopAsync();
		}

		static List<ScriptBuildTrigger> Record(IServiceProvider services)
		{
			var triggers = new List<ScriptBuildTrigger>();
			services.GetRequiredService<BuildService>().Finished += (_, e) => triggers.Add(e.Outcome.Trigger);

			return triggers;
		}
	});

	private sealed class RecordingShell : IFileShell
	{
		public List<string> Opened { get; } = [];

		public void OpenContainingFolder(string path)
		{ }

		public void Open(string path)
			=> Opened.Add(path);
	}
}
