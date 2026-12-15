using Microsoft.Extensions.DependencyInjection;
using System.IO;
using TombIDE.ScriptingStudio.Automation;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Hosting;
using TombIDE.ScriptingStudio.Tests.Infrastructure;
using TombLib.LevelData;
using TombLib.Scripting.Integration;

namespace TombIDE.ScriptingStudio.Tests.Automation;

/// <summary>
/// The script requests of the shell for the engines of the language modules (TR3 GameFlow, Tomb Engine, TRX), through the real router, the real integration of the profile and
/// the real documents: the edits land in the open tab, the closed files are written, the file of a level is created, and an open script is one undo step.
/// </summary>
[TestClass]
public class EngineRequestTests
{
	private const string TenScript = "-- Flow\r\n\r\nTEN.Flow.AddLevel(Jungle)\r\n";
	private const string TenLanguage = "local strings =\r\n{\r\n\tJungle = { \"Jungle\" },\r\n}\r\n\r\nTEN.Flow.SetStrings(strings)\r\n";
	private const string GameFlow = "OPTIONS:\r\n\tGAME: TR3\r\nEND:\r\n";

	private static readonly LevelRegistration s_level = new("My Level", "MyLevel", 5, true);

	[TestMethod]
	public void Ten_RegisteringALevel_EditsTheOpenFlowScript_WritesTheClosedStringsFile_AndCreatesTheLevelFile() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync(
			seed: static studio =>
			{
				File.WriteAllText(Path.Combine(studio.ScriptFolder, "Gameflow.lua"), TenScript);
				File.WriteAllText(Path.Combine(studio.ScriptFolder, "Strings.lua"), TenLanguage);
			},
			gameVersion: TRVersion.Game.TombEngine,
			mainScriptName: "Gameflow.lua",
			hasLanguageFile: false);

		// The harness has no default language file for this project: the integration looks at Strings.lua below the script folder through its own default.
		var documents = studio.Services.GetRequiredService<DocumentSession>();
		IScriptingStudioRequests requests = studio.Services.GetRequiredService<ScriptRequestRouter>();
		var script = DocumentSession.GetView(documents.Layout.ActiveTab)!;
		var reload = studio.Services.GetRequiredService<DocumentReloadService>();
		Task passesBefore = reload.LastPass;

		await requests.RegisterLevelAsync(s_level);

		// The files that the request wrote reach the watcher of the script folder, which starts a reload pass after its debounce of 50 ms. Nothing awaited that pass, so under load it ran in the
		// middle of the undo below (once in a full run). The test goes on when the watcher has reported the files and its last pass is over.
		await SettleReloadPassesAsync(reload, passesBefore);

		StringAssert.Contains(script.Editor.Text, "TEN.Flow.AddLevel(MyLevel)");
		StringAssert.Contains(File.ReadAllText(Path.Combine(studio.ScriptFolder, "Strings.lua")), "MyLevel = { \"My Level\" }");
		Assert.IsTrue(File.Exists(Path.Combine(studio.ScriptFolder, "Levels", "MyLevel.lua")), "The generated Lua file of the level exists.");
		StringAssert.Contains(File.ReadAllText(Path.Combine(studio.ScriptFolder, "Levels", "MyLevel.lua")), "LevelFuncs.OnLoad = function() end");

		_ = await documents.Undo.UndoAsync(documents.Undo.GetOrCreateHistory(script.DocumentUri!));

		Assert.AreEqual(TenScript, script.Editor.Text, "One undo step brings the open script back.");
	});

	[TestMethod]
	public void Ten_RenamingALevel_ChangesTheQuotedNameOfTheStringsFile() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync(
			seed: static studio =>
			{
				File.WriteAllText(Path.Combine(studio.ScriptFolder, "Gameflow.lua"), TenScript);
				File.WriteAllText(Path.Combine(studio.ScriptFolder, "Strings.lua"), TenLanguage);
			},
			gameVersion: TRVersion.Game.TombEngine,
			mainScriptName: "Gameflow.lua",
			hasLanguageFile: false);

		IScriptingStudioRequests requests = studio.Services.GetRequiredService<ScriptRequestRouter>();

		Assert.AreEqual(new LevelScriptStatus(true, true), await requests.GetLevelStatusAsync("Jungle"));

		await requests.RenameLevelAsync("Jungle", "Deep Jungle");

		StringAssert.Contains(File.ReadAllText(Path.Combine(studio.ScriptFolder, "Strings.lua")), "Jungle = { \"Deep Jungle\" }");
	});

	[TestMethod]
	public void HasUnsavedChanges_FollowsTheOpenDocument_FromAnyThread_AndAFileThatIsNotOpenHasNone() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync(
			seed: static studio =>
			{
				File.WriteAllText(Path.Combine(studio.ScriptFolder, "Script.txt"), GameFlow);
				File.WriteAllText(Path.Combine(studio.ScriptFolder, "Other.txt"), "other\r\n");
			},
			gameVersion: TRVersion.Game.TR3);

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		IScriptingStudioRequests requests = studio.Services.GetRequiredService<ScriptRequestRouter>();
		var script = DocumentSession.GetView(documents.Layout.ActiveTab)!;
		string path = Path.Combine(studio.ScriptFolder, "Script.txt");

		Assert.IsFalse(await requests.HasUnsavedChangesAsync(path), "The script is open and equals its file.");

		script.Editor.Document.Insert(0, "; a note\r\n");

		Assert.IsTrue(await requests.HasUnsavedChangesAsync(path), "The user typed in it.");
		Assert.IsTrue(await Task.Run(() => requests.HasUnsavedChangesAsync(path)), "The editors belong to the UI thread; a request from a pool thread is answered there.");
		Assert.IsFalse(await requests.HasUnsavedChangesAsync(Path.Combine(studio.ScriptFolder, "Other.txt")), "A file that is not open has no unsaved changes.");
		Assert.IsFalse(await requests.HasUnsavedChangesAsync(Path.Combine(studio.ScriptFolder, "Missing.txt")));

		_ = await documents.SaveAsync(script.DocumentUri!);

		Assert.IsFalse(await requests.HasUnsavedChangesAsync(path), "Saved, it equals its file again.");
	});

	[TestMethod]
	public void Tr3_RegisteringALevel_AppendsTheGameFlowBlockToTheOpenScript() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync(
			seed: static studio => File.WriteAllText(Path.Combine(studio.ScriptFolder, "Script.txt"), GameFlow),
			gameVersion: TRVersion.Game.TR3);

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		IScriptingStudioRequests requests = studio.Services.GetRequiredService<ScriptRequestRouter>();
		var script = DocumentSession.GetView(documents.Layout.ActiveTab)!;

		await requests.RegisterLevelAsync(s_level);

		StringAssert.Contains(script.Editor.Text, "LEVEL: My Level");
		StringAssert.Contains(script.Editor.Text, "GAME: data\\mylevel.tr2");
		Assert.AreEqual(new LevelScriptStatus(true, true), await requests.GetLevelStatusAsync("My Level"));

		_ = await documents.Undo.UndoAsync(documents.Undo.GetOrCreateHistory(script.DocumentUri!));

		Assert.AreEqual(GameFlow, script.Editor.Text);
	});

	// Waits until the watcher of the script folder has started a reload pass for what the test wrote (it follows the write by its debounce), and until the passes have ended: a file that was
	// written in two steps is reported in two batches, so the wait goes on until no new pass starts for a moment.
	private static async Task SettleReloadPassesAsync(DocumentReloadService reload, Task passesBefore)
	{
		for (int attempt = 0; attempt < 100 && ReferenceEquals(reload.LastPass, passesBefore); attempt++)
			await Task.Delay(50);

		Task last;

		do
		{
			last = reload.LastPass;

			await last.WaitAsync(TimeSpan.FromSeconds(30));
			await Task.Delay(250);
		}
		while (!ReferenceEquals(last, reload.LastPass));
	}
}
