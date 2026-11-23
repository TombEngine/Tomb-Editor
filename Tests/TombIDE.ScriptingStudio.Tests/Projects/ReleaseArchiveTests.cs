using System.IO;
using System.IO.Compression;
using TombIDE.ProjectMaster.Services.ArchiveCreation;
using TombIDE.Shared.NewStructure;

namespace TombIDE.ScriptingStudio.Tests.Projects;

/// <summary>
/// The release archive never contains the per-project state folder <c>.tide</c> of the Scripting Studio (plan T46, phase 9), wherever it lies: at the project root, which is the script
/// folder of a project with a custom script path, in the engine folder, or inside a folder that the archive takes as a whole. The files of the Lua language server that a Tomb Engine
/// project keeps in its script folder (<c>.API</c> and <c>.luarc.json</c>) keep shipping, as they always did (owner, 2026-11-22).
/// </summary>
[TestClass]
public class ReleaseArchiveTests
{
	private string _root = string.Empty;

	[TestInitialize]
	public void CreateFolders()
		=> _root = Path.Combine(Path.GetTempPath(), "release-archive-tests", Guid.NewGuid().ToString("N"));

	[TestCleanup]
	public void DeleteFolders()
		=> Directory.Delete(_root, recursive: true);

	private string Write(string relativePath, string text = "x")
	{
		string path = Path.Combine(_root, relativePath);

		Directory.CreateDirectory(Path.GetDirectoryName(path)!);
		File.WriteAllText(path, text);

		return path;
	}

	private async Task<List<string>> ArchiveAsync(IGameArchiveService service, IGameProject project)
	{
		string zipPath = Path.Combine(_root, "release.zip");

		await service.CreateGameArchiveAsync(project, zipPath);

		using ZipArchive archive = ZipFile.OpenRead(zipPath);

		return [.. archive.Entries.Select(static entry => entry.FullName)];
	}

	[TestMethod]
	public async Task ATr4Project_WithAScriptFolderThatIsTheProjectRoot_ShipsNoTideFolder()
	{
		// The script folder is the project root (custom script path), so .tide lies next to Script.txt, and the engine folders have their own copies of the state.
		_ = Write("Script.txt");
		_ = Write(@".tide\settings.json");
		_ = Write(@".tide\state\layout.json");
		_ = Write(@"Engine\tomb4.exe");
		_ = Write(@"Engine\script.dat");
		_ = Write(@"Engine\.tide\settings.json");
		_ = Write(@"Engine\data\level.tr4");
		_ = Write(@"Engine\data\.tide\settings.json");
		_ = Write(@"Engine\audio\music\.TIDE\state.json");
		_ = Write(@"Engine\audio\music\track.wav");

		var project = new TR4GameProject("Game", _root, Path.Combine(_root, "Levels"), _root);

		List<string> entries = await ArchiveAsync(new TR4ArchiveService(), project);

		CollectionAssert.IsSubsetOf(new[] { "Engine/tomb4.exe", "Engine/script.dat", "Engine/data/level.tr4", "Engine/audio/music/track.wav" }, entries);
		Assert.IsFalse(entries.Any(static entry => entry.Contains(".tide", StringComparison.OrdinalIgnoreCase)), "No .tide entry: " + string.Join(", ", entries));
	}

	[TestMethod]
	public async Task ATombEngineProject_KeepsShippingTheApiAndTheLuarc_ButNotTheTideFolder()
	{
		_ = Write(@"Engine\TombEngine.exe");
		_ = Write(@"Engine\Scripts\Gameflow.lua");
		_ = Write(@"Engine\Scripts\.API\TEN.lua");
		_ = Write(@"Engine\Scripts\.luarc.json", "{}");
		_ = Write(@"Engine\Scripts\.tide\settings.json");
		_ = Write(@"Engine\Scripts\.tide\state\layout.json");
		_ = Write(@"Engine\Data\level.ten");

		var project = new TENGameProject("Game", _root, Path.Combine(_root, "Levels"));

		List<string> entries = await ArchiveAsync(new TombEngineArchiveService(), project);

		CollectionAssert.IsSubsetOf(new[] { "Engine/Scripts/Gameflow.lua", "Engine/Scripts/.API/TEN.lua", "Engine/Scripts/.luarc.json", "Engine/Data/level.ten" }, entries);
		Assert.IsFalse(entries.Any(static entry => entry.Contains(".tide", StringComparison.OrdinalIgnoreCase)), "No .tide entry: " + string.Join(", ", entries));
	}

	[TestMethod]
	public async Task ATrxProject_ShipsNoTideFolder_AndNoLuaApi()
	{
		_ = Write(@"Engine\TR1X.exe");
		_ = Write(@"Engine\data\gameflow.json5");
		_ = Write(@"Engine\data\.tide\settings.json");
		_ = Write(@"Engine\cfg\TR1X.json5");

		var project = new TR1XGameProject("Game", _root, Path.Combine(_root, "Levels"));

		List<string> entries = await ArchiveAsync(new TRXArchiveService(), project);

		CollectionAssert.IsSubsetOf(new[] { "Engine/TR1X.exe", "Engine/data/gameflow.json5", "Engine/cfg/TR1X.json5" }, entries);
		Assert.IsFalse(entries.Any(static entry => entry.Contains(".tide", StringComparison.OrdinalIgnoreCase)), "No .tide entry: " + string.Join(", ", entries));
		Assert.IsFalse(entries.Any(static entry => entry.Contains(".API", StringComparison.Ordinal) || entry.Contains(".luarc", StringComparison.Ordinal)), "TRX ships no Lua API files.");
	}

	[TestMethod]
	public async Task ALegacyProject_WhoseEngineFolderIsTheProjectFolder_ShipsNoTideFolder()
	{
		// No Engine folder: the engine files and the project state share the project folder.
		_ = Write("tomb4.exe");
		_ = Write(@".tide\settings.json");
		_ = Write(@"data\level.tr4");
		_ = Write(@"data\.tide\settings.json");

		var project = new TR4GameProject("Game", _root, Path.Combine(_root, "Levels"), Path.Combine(_root, "Script"));

		List<string> entries = await ArchiveAsync(new TR4ArchiveService(), project);

		CollectionAssert.IsSubsetOf(new[] { "Engine/tomb4.exe", "Engine/data/level.tr4" }, entries);
		Assert.IsFalse(entries.Any(static entry => entry.Contains(".tide", StringComparison.OrdinalIgnoreCase)), "No .tide entry: " + string.Join(", ", entries));
	}

	[TestMethod]
	public async Task AFolderThatOnlyLooksLikeTheStateFolder_IsStillShipped()
	{
		_ = Write(@"Engine\tomb4.exe");
		_ = Write(@"Engine\data\my.tide.notes.txt");
		_ = Write(@"Engine\data\tide\level.tr4");

		var project = new TR4GameProject("Game", _root, Path.Combine(_root, "Levels"), Path.Combine(_root, "Script"));

		List<string> entries = await ArchiveAsync(new TR4ArchiveService(), project);

		CollectionAssert.IsSubsetOf(new[] { "Engine/data/my.tide.notes.txt", "Engine/data/tide/level.tr4" }, entries, "Only a folder named .tide is the state folder.");
	}
}
