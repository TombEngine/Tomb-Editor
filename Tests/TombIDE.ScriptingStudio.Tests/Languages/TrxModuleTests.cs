using Microsoft.Extensions.DependencyInjection;
using Nickelony.CodeKit.LanguageFeatures.Diagnostics;
using Nickelony.CodeKit.Text.Diagnostics;
using System.IO;
using TombIDE.ScriptingStudio.Automation;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Hosting;
using TombIDE.ScriptingStudio.Languages.Trx;
using TombIDE.ScriptingStudio.Tests.Infrastructure;
using TombLib.LevelData;
using TombLib.Scripting.Integration;
using TombLib.Scripting.Wpf.Editor;
using TombLib.Workbench.Settings;

namespace TombIDE.ScriptingStudio.Tests.Languages;

/// <summary>
/// The TRX module (plan phase 6): the JSON5 game flow files of the TRX engines, their editor features, the comma closers, the engine version of the project, the
/// document symbols and the level registration.
/// </summary>
[TestClass]
public class TrxModuleTests
{
	private const string GameFlow =
		"{\n"
		+ "    \"engine\": 2,\n"
		+ "    \"levels\": [\n"
		+ "        // Level 1: First level\n"
		+ "        {\n"
		+ "            \"path\": \"level1.tr2\",\n"
		+ "            \"lara_outfit\": \"tr2_classic\",\n"
		+ "        },\n"
		+ "    ],\n"
		+ "}\n";

	private static Task<StudioHarness> StartAsync(string gameFlow = GameFlow, Version? engineVersion = null, Action<IServiceCollection>? configure = null)
		=> StudioHarness.StartAsync(
			seed: studio => File.WriteAllText(Path.Combine(studio.ScriptFolder, "gameflow.json5"), gameFlow),
			configure: configure,
			gameVersion: TRVersion.Game.TR2X,
			mainScriptName: "gameflow.json5",
			hasLanguageFile: false,
			engineVersion: engineVersion);

	private static ScriptEditorView ScriptOf(StudioHarness studio)
		=> DocumentSession.GetView(studio.Services.GetRequiredService<DocumentSession>().Layout.ActiveTab)!;

	[TestMethod]
	public void TheGameFlowFile_OpensWithTheTrxFeatures() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		ScriptEditorView script = ScriptOf(studio);

		Assert.AreEqual("trx", script.ScriptLanguage.Id.Value);
		Assert.IsNotNull(script.Features!.Completion);
		Assert.IsNotNull(script.Features.Hover);
		Assert.IsNotNull(script.Features.Folding);
		Assert.IsNotNull(script.Features.DocumentSymbols, "The level objects pin their header and feed the Outline.");
		Assert.IsNull(script.Features.Diagnostics, "The removed-keyword rules need the engine version of the project, and this one has none.");
	});

	[TestMethod]
	public void TheEngineVersionOfTheProject_ReachesTheOptionsOfTheBinding_AndTheRemovedKeywordsAreReported() => WpfTestHost.RunAsync(async () =>
	{
		const string Removed = "{\n    \"engine\": 2,\n    \"levels\": [],\n    \"file\": \"level1\",\n}\n";

		await using StudioHarness studio = await StartAsync(Removed, new Version(4, 8));

		ScriptEditorView script = ScriptOf(studio);

		Assert.IsNotNull(script.Features!.Diagnostics, "The version of the project is in the options of the binding.");

		IReadOnlyList<Diagnostic> diagnostics = await script.Features.Diagnostics.GetDiagnosticsAsync(new DiagnosticsRequest(script.DocumentUri!, Removed));

		Assert.IsTrue(diagnostics.Any(static diagnostic => diagnostic.Message.Contains("has been removed", StringComparison.Ordinal)), "A removed keyword is reported.");
	});

	[TestMethod]
	public void AnEngineOlderThanTheRemovals_HasTheProviderButNoDiagnostics() => WpfTestHost.RunAsync(async () =>
	{
		const string Removed = "{\n    \"engine\": 2,\n    \"levels\": [],\n    \"file\": \"level1\",\n}\n";

		await using StudioHarness studio = await StartAsync(Removed, new Version(4, 7));

		ScriptEditorView script = ScriptOf(studio);

		Assert.IsNotNull(script.Features!.Diagnostics);
		Assert.AreEqual(0, (await script.Features.Diagnostics.GetDiagnosticsAsync(new DiagnosticsRequest(script.DocumentUri!, Removed))).Count, "Before 4.8 no rule applies.");
	});

	[TestMethod]
	public void TypingABracket_InsertsTheCommaCloser_WhileTheSettingIsOn_AndAPlainOneWhenItIsOff() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		ScriptEditorView script = ScriptOf(studio);

		script.Editor.Text = string.Empty;
		script.Editor.TextArea.PerformTextInput("{");

		Assert.AreEqual("{},", script.Editor.Text);
		Assert.AreEqual(1, script.Editor.CaretOffset, "The caret stays between the brackets.");

		var settings = studio.Services.GetRequiredService<ISettings>();

		_ = await settings.SetAsync(TrxSettings.AutoAddCommas, false);

		script.Editor.Text = string.Empty;
		script.Editor.TextArea.PerformTextInput("{");

		Assert.AreEqual("{}", script.Editor.Text);
		Assert.AreEqual(1, script.Editor.CaretOffset);

		script.Editor.Text = string.Empty;
		_ = await settings.SetAsync(TrxSettings.AutoAddCommas, true);
		script.Editor.TextArea.PerformTextInput("[");

		Assert.AreEqual("[],", script.Editor.Text, "The setting works on a view that is open.");
	});

	[TestMethod]
	public void RegisteringALevel_InsertsTheEntryInTheOpenFile_InOneUndoStep_AndNothingElseChanges() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		IScriptingStudioRequests requests = studio.Services.GetRequiredService<ScriptRequestRouter>();
		ScriptEditorView script = ScriptOf(studio);

		Assert.AreEqual(new LevelScriptStatus(true, true), await requests.GetLevelStatusAsync("First level"));
		Assert.AreEqual(new LevelScriptStatus(false, false), await requests.GetLevelStatusAsync("Temple"));

		await requests.RegisterLevelAsync(new LevelRegistration("Temple", "temple", 7, false));

		StringAssert.Contains(script.Editor.Text, "// Level 2: Temple");
		StringAssert.Contains(script.Editor.Text, "\"path\": \"temple.tr2\"");
		Assert.IsTrue(script.Editor.Text.StartsWith(GameFlow[..GameFlow.IndexOf("    ],", StringComparison.Ordinal)].TrimEnd('\n'), StringComparison.Ordinal), "Everything before the insert is the same bytes.");
		Assert.IsTrue(script.Editor.Text.EndsWith("    ],\n}\n", StringComparison.Ordinal));
		Assert.AreEqual(new LevelScriptStatus(true, true), await requests.GetLevelStatusAsync("Temple"));

		_ = await documents.Undo.UndoAsync(documents.Undo.GetOrCreateHistory(script.DocumentUri!));

		Assert.AreEqual(GameFlow, script.Editor.Text);
	});

	[TestMethod]
	public void RegisteringALevel_InAFileThatHasNoLevelsArray_ChangesNothing_AndFailsWithTheReason() => WpfTestHost.RunAsync(async () =>
	{
		const string Broken = "{ \"engine\": 2, \"levels\": [ { \"path\": \"a.tr2\" ";

		await using StudioHarness studio = await StartAsync(Broken);

		IScriptingStudioRequests requests = studio.Services.GetRequiredService<ScriptRequestRouter>();
		ScriptEditorView script = ScriptOf(studio);

		InvalidOperationException failure = await Assert.ThrowsExceptionAsync<InvalidOperationException>(() => requests.RegisterLevelAsync(new LevelRegistration("Temple", "temple", 7, false)));

		StringAssert.Contains(failure.Message, "was not added to the script");
		Assert.AreEqual(Broken, script.Editor.Text);
		Assert.AreEqual(Broken, File.ReadAllText(Path.Combine(studio.ScriptFolder, "gameflow.json5")));
	});

	[TestMethod]
	public void RenamingALevel_KeepsTheTitleOnlyEdit() => WpfTestHost.RunAsync(async () =>
	{
		const string Titled = "{\n    \"engine\": 1,\n    \"levels\": [\n        {\n            \"title\": \"Caves\",\n            \"path\": \"caves.phd\",\n        },\n    ],\n}\n";

		await using StudioHarness studio = await StartAsync(Titled);

		IScriptingStudioRequests requests = studio.Services.GetRequiredService<ScriptRequestRouter>();

		await requests.RenameLevelAsync("Caves", "Deep Caves");

		StringAssert.Contains(ScriptOf(studio).Editor.Text, "\"title\": \"Deep Caves\"");
	});
}
