using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.TreeList;
using System.IO;
using TombIDE.ScriptingStudio.Features.Explorer;
using TombIDE.ScriptingStudio.Tests.Infrastructure;
using TombLib.LevelData;

namespace TombIDE.ScriptingStudio.Tests.Features;

/// <summary>
/// The File Explorer tree (plan T29, T46, phase 7): what it lists in each mode, and that .tide is never listed.
/// </summary>
[TestClass]
public class ExplorerTests
{
	private static Task<StudioHarness> StartAsync(bool scriptFolderIsRoot = false)
		=> StudioHarness.StartAsync(
			seed: static studio =>
			{
				File.WriteAllText(Path.Combine(studio.ScriptFolder, "Script.txt"), "[Language]\r\n");
				File.WriteAllText(Path.Combine(studio.ScriptFolder, "readme.md"), "x\r\n");
				_ = Directory.CreateDirectory(Path.Combine(studio.ScriptFolder, "Inc"));
				File.WriteAllText(Path.Combine(studio.ScriptFolder, "Inc", "More.txt"), "x\r\n");
				_ = Directory.CreateDirectory(Path.Combine(studio.ScriptFolder, ".tide", "state"));
				File.WriteAllText(Path.Combine(studio.ScriptFolder, ".tide", "settings.json"), "{}");
			},
			scriptFolderIsRoot: scriptFolderIsRoot);

	private static string[] Labels(ExplorerViewModel explorer)
		=> [.. explorer.Controller.GetRows(0, explorer.Controller.RowCount).Select(static row => row.Descriptor.Label)];

	[TestMethod]
	public void TheTree_ListsTheFilesABindingOwns_AndHidesTheRest_UntilShowAllFilesIsOn() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		var explorer = studio.Services.GetRequiredService<ExplorerViewModel>();
		string script = Path.Combine(studio.ScriptFolder, "Script.txt");
		string readme = Path.Combine(studio.ScriptFolder, "readme.md");

		Assert.IsTrue(explorer.IsListed(script));
		Assert.IsFalse(explorer.IsListed(readme), "A file no binding owns is hidden while Show All Files is off.");

		await WpfTestHost.WaitUntilAsync(() => Labels(explorer).Contains("Script.txt"), "the tree is read");
		CollectionAssert.DoesNotContain(Labels(explorer), "readme.md");

		explorer.ShowAllFiles = true;

		Assert.IsTrue(explorer.IsListed(readme));
		await WpfTestHost.WaitUntilAsync(() => Labels(explorer).Contains("readme.md"), "the unowned file shows");
		Assert.AreEqual(studio.ScriptFolder, explorer.RootPath);
	});

	[TestMethod]
	public void TheEngineFolderOfATombEngineProject_IsNeverListed_InEitherMode_AsWinFormsRemovedItFromTheTree() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync(
			seed: static studio =>
			{
				File.WriteAllText(Path.Combine(studio.ScriptFolder, "Gameflow.lua"), "x\r\n");
				_ = Directory.CreateDirectory(Path.Combine(studio.ScriptFolder, "Engine", "Deep"));
				File.WriteAllText(Path.Combine(studio.ScriptFolder, "Engine", "Core.lua"), "x\r\n");
				_ = Directory.CreateDirectory(Path.Combine(studio.ScriptFolder, "Levels"));
				File.WriteAllText(Path.Combine(studio.ScriptFolder, "Levels", "Caves.lua"), "x\r\n");
			},
			gameVersion: TRVersion.Game.TombEngine,
			mainScriptName: "Gameflow.lua",
			hasLanguageFile: false);

		var explorer = studio.Services.GetRequiredService<ExplorerViewModel>();

		await WpfTestHost.WaitUntilAsync(() => Labels(explorer).Contains("Levels"), "the tree is read");
		CollectionAssert.DoesNotContain(Labels(explorer), "Engine");

		explorer.ShowAllFiles = true;

		await WpfTestHost.WaitUntilAsync(() => Labels(explorer).Contains("Levels") && Labels(explorer).Contains("Gameflow.lua"), "the tree is read again");
		WpfTestHost.Flush();

		CollectionAssert.DoesNotContain(Labels(explorer), "Engine", "Show All Files does not bring the folder back either.");
		Assert.IsFalse(explorer.IsListed(Path.Combine(studio.ScriptFolder, "Engine", "Core.lua")));
	});

	[TestMethod]
	public void RevealingAFileOfTheEngineFolder_RevealsNothing_AndDoesNotTurnShowAllFilesOn() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync(
			seed: static studio =>
			{
				File.WriteAllText(Path.Combine(studio.ScriptFolder, "Gameflow.lua"), "x\r\n");
				_ = Directory.CreateDirectory(Path.Combine(studio.ScriptFolder, "Engine", "Deep"));
				File.WriteAllText(Path.Combine(studio.ScriptFolder, "Engine", "Core.lua"), "x\r\n");
				File.WriteAllText(Path.Combine(studio.ScriptFolder, "Engine", "Deep", "Inner.lua"), "x\r\n");
				_ = Directory.CreateDirectory(Path.Combine(studio.ScriptFolder, "Levels"));
				File.WriteAllText(Path.Combine(studio.ScriptFolder, "Levels", "Caves.lua"), "x\r\n");
			},
			gameVersion: TRVersion.Game.TombEngine,
			mainScriptName: "Gameflow.lua",
			hasLanguageFile: false);

		var explorer = studio.Services.GetRequiredService<ExplorerViewModel>();
		bool shown = false;

		explorer.ShowRequested += (_, _) => shown = true;

		await WpfTestHost.WaitUntilAsync(() => Labels(explorer).Contains("Levels"), "the tree is read");

		Assert.IsFalse(explorer.ShowAllFiles);

		// The folder is spelled in any case on Windows: the matcher compares as the file system does.
		foreach (string path in new[] { Path.Combine(studio.ScriptFolder, "Engine", "Core.lua"), Path.Combine(studio.ScriptFolder, "engine", "Deep", "Inner.lua"), Path.Combine(studio.ScriptFolder, "ENGINE", "Deep") })
		{
			Assert.IsFalse(await explorer.RevealAsync(path), path + " is in no mode of the tree.");
			Assert.IsFalse(explorer.ShowAllFiles, "The mode that the user chose stays: " + path);
		}

		Assert.IsFalse(shown, "Nothing is shown: the pane does not come to the front for a file that the tree cannot reveal.");

		// A file of the project is still revealed.
		Assert.IsTrue(await explorer.RevealAsync(Path.Combine(studio.ScriptFolder, "Levels", "Caves.lua")));
		Assert.IsTrue(shown);
	});

	[TestMethod]
	public void TheStateFolder_IsNeverListed_InEitherMode_EvenWhenTheScriptFolderIsTheProjectFolder() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync(scriptFolderIsRoot: true);

		var explorer = studio.Services.GetRequiredService<ExplorerViewModel>();
		string settings = Path.Combine(studio.ScriptFolder, ".tide", "settings.json");
		string tide = Path.Combine(studio.ScriptFolder, ".tide");

		Assert.IsFalse(explorer.IsListed(settings));
		explorer.ShowAllFiles = true;
		Assert.IsFalse(explorer.IsListed(settings));

		await WpfTestHost.WaitUntilAsync(() => Labels(explorer).Length > 0, "the tree is read");
		CollectionAssert.DoesNotContain(Labels(explorer), ".tide");
		Assert.IsFalse(Directory.Exists(tide) && Labels(explorer).Contains("state"));
	});

	[TestMethod]
	public void ActivatingAFile_OpensItInATab() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		var explorer = studio.Services.GetRequiredService<ExplorerViewModel>();
		var documents = studio.Services.GetRequiredService<TombIDE.ScriptingStudio.Documents.DocumentSession>();
		string more = Path.Combine(studio.ScriptFolder, "Inc", "More.txt");

		await WpfTestHost.WaitUntilAsync(() => Labels(explorer).Contains("Inc"), "the tree is read");
		await explorer.Controller.ExpandAsync(Path.Combine(studio.ScriptFolder, "Inc"));
		await WpfTestHost.WaitUntilAsync(() => Labels(explorer).Contains("More.txt"), "the folder is read");

		int index = Labels(explorer).ToList().IndexOf("More.txt");

		explorer.Controller.ActivateRow(index);

		await WpfTestHost.WaitUntilAsync(() => documents.Layout.Groups.SelectMany(static group => group.Tabs).Any(tab => string.Equals(tab.DocumentUri.LocalPath, more, StringComparison.OrdinalIgnoreCase)), "the file opens");
	});
}
