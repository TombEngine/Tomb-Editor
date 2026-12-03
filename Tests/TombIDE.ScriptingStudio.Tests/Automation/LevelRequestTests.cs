using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.LocalPaths;
using System.IO;
using TombIDE.ScriptingStudio.Automation;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Hosting;
using TombIDE.ScriptingStudio.Tests.Infrastructure;
using TombLib.Scripting.Integration;

namespace TombIDE.ScriptingStudio.Tests.Automation;

/// <summary>
/// A level request of ProjectMaster reaches the IrisScript integration of the profile, over the open and the closed files of the project (plan T33,
/// T34, phase 6): the open script is edited in its tab, the closed language file is written, and the request is one undo step.
/// </summary>
[TestClass]
public class LevelRequestTests
{
	private const string Script = "[Options]\r\nPlugin= 0, Video, IGNORE\r\n";
	private const string Language = "[Strings]\r\nCaves\r\nEMPTY STRING SLOT 5\r\n";

	private static Task<StudioHarness> StartAsync()
		=> StudioHarness.StartAsync(seed: static studio =>
		{
			File.WriteAllText(Path.Combine(studio.ScriptFolder, "Script.txt"), Script);
			File.WriteAllText(Path.Combine(studio.ScriptFolder, "English.txt"), Language);
		});

	[TestMethod]
	public void RegisteringALevel_EditsTheOpenScriptInItsTab_AndWritesTheClosedLanguageFile_InOneUndoStep() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		IScriptingStudioRequests requests = studio.Services.GetRequiredService<ScriptRequestRouter>();
		var scriptView = DocumentSession.GetView(documents.Layout.ActiveTab)!;

		Assert.AreEqual(new LevelScriptStatus(false, false), await requests.GetLevelStatusAsync("Temple"));

		await requests.RegisterLevelAsync(new LevelRegistration("Temple", "temple", 123, Horizon: true));

		StringAssert.Contains(scriptView.Editor.Text, "Name= Temple");
		StringAssert.Contains(scriptView.Editor.Text, "Level= DATA\\TEMPLE, 123");
		Assert.IsFalse(documents.IsModified(scriptView.DocumentUri!), "A silent request saves an open script that had no unsaved text, as WinForms did (phase 5 review #9).");
		StringAssert.Contains(File.ReadAllText(Path.Combine(studio.ScriptFolder, "Script.txt")), "Name= Temple");
		StringAssert.Contains(File.ReadAllText(Path.Combine(studio.ScriptFolder, "English.txt")), "Temple");

		// The status reads the unsaved buffer of the open script and the new text of the closed file.
		Assert.AreEqual(new LevelScriptStatus(true, true), await requests.GetLevelStatusAsync("Temple"));

		// One undo step brings the open script back (the file keeps the registered text until the user saves).
		await documents.Undo.UndoAsync(documents.Undo.GetOrCreateHistory(scriptView.DocumentUri!));

		Assert.AreEqual(Script, scriptView.Editor.Text);
	});

	[TestMethod]
	public void RenamingALevel_ChangesTheNameInBothFiles() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync(seed: static studio =>
		{
			File.WriteAllText(Path.Combine(studio.ScriptFolder, "Script.txt"), Script + "\r\n[Level]\r\nName= Caves\r\n");
			File.WriteAllText(Path.Combine(studio.ScriptFolder, "English.txt"), "[Strings]\r\nCaves\r\nOther\r\n");
		});

		IScriptingStudioRequests requests = studio.Services.GetRequiredService<ScriptRequestRouter>();
		var scriptView = DocumentSession.GetView(studio.Services.GetRequiredService<DocumentSession>().Layout.ActiveTab)!;

		await requests.RenameLevelAsync("Caves", "Dungeon");

		StringAssert.Contains(scriptView.Editor.Text, "Name= Dungeon");
		StringAssert.Contains(File.ReadAllText(Path.Combine(studio.ScriptFolder, "English.txt")), "Dungeon");
	});
}
