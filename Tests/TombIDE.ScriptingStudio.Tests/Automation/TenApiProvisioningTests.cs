using System.IO;
using TombIDE.ProjectMaster.Services.TenApi;
using TombIDE.Shared.NewStructure;
using TombIDE.Shared.SharedClasses;

namespace TombIDE.ScriptingStudio.Tests.Automation;

/// <summary>
/// A Tomb Engine project that was created before the API stubs were generated at install gets <c>.API</c> and <c>.luarc.json</c> when it opens, and nothing that exists is replaced
/// (plan T45, T32, phase 9). The studio itself never generates them. The tests use the real project type, the real converter and the API data that ships with TombIDE.
/// </summary>
[TestClass]
public class TenApiProvisioningTests
{
	private static readonly Version s_engine = new(1, 8, 0);

	private string _root = string.Empty;

	[TestInitialize]
	public void CreateFolders()
	{
		_root = Path.Combine(Path.GetTempPath(), "ten-api-tests", Guid.NewGuid().ToString("N"));
		Directory.CreateDirectory(ScriptRoot);
	}

	[TestCleanup]
	public void DeleteProject()
		=> Directory.Delete(_root, recursive: true);

	private string ScriptRoot => Path.Combine(_root, "Engine", "Scripts");

	private string ApiFolder => Path.Combine(ScriptRoot, ".API");

	private string Luarc => Path.Combine(ScriptRoot, ".luarc.json");

	private TENGameProject NewProject(bool withEngineFolder = true)
	{
		if (!withEngineFolder)
			Directory.Delete(Path.Combine(_root, "Engine"), recursive: true);

		return new TENGameProject("Game", _root, Path.Combine(_root, "Levels"));
	}

	[TestMethod]
	public void AProjectWithoutTheApi_GetsTheStubsAndTheLuarcWhenItOpens()
	{
		TENGameProject project = NewProject();

		TenApiProvisioningResult result = TenApiProvisioningService.EnsureApi(project, s_engine);

		Assert.AreEqual(TenApiProvisioningResult.ApiGenerated | TenApiProvisioningResult.LuarcCopied, result);
		Assert.IsTrue(Directory.Exists(ApiFolder));
		Assert.IsTrue(Directory.EnumerateFiles(ApiFolder, "*.lua").Any(), "The stubs of the engine API are there.");
		StringAssert.Contains(File.ReadAllText(Luarc), "\".API\"", "The configuration names the stubs as the library of the workspace.");
		StringAssert.Contains(File.ReadAllText(Directory.EnumerateFiles(ApiFolder, "*.lua").First()), "TEN 1.8.0 API", "The stubs describe the engine version of the project.");
	}

	[TestMethod]
	public void AnExistingLuarc_IsLeftUnchanged_WhileTheMissingApiIsGenerated()
	{
		TENGameProject project = NewProject();

		const string authored = "{ \"workspace.library\": [ \".API\", \"../Shared\" ] }";

		File.WriteAllText(Luarc, authored);

		TenApiProvisioningResult result = TenApiProvisioningService.EnsureApi(project, s_engine);

		Assert.AreEqual(TenApiProvisioningResult.ApiGenerated, result);
		Assert.AreEqual(authored, File.ReadAllText(Luarc), "The author's configuration is never replaced.");
		Assert.IsTrue(Directory.EnumerateFiles(ApiFolder).Any());
	}

	[TestMethod]
	public void AProjectThatHasBoth_IsLeftAsItIs_AndNoFileIsWritten()
	{
		TENGameProject project = NewProject();

		Directory.CreateDirectory(ApiFolder);
		File.WriteAllText(Path.Combine(ApiFolder, "Custom.lua"), "-- kept");
		File.WriteAllText(Luarc, "{}");

		TenApiProvisioningResult result = TenApiProvisioningService.EnsureApi(project, s_engine);

		Assert.AreEqual(TenApiProvisioningResult.None, result);
		Assert.AreEqual("-- kept", File.ReadAllText(Path.Combine(ApiFolder, "Custom.lua")));
		Assert.AreEqual(1, Directory.GetFileSystemEntries(ApiFolder).Length, "The stubs of an existing .API folder are not regenerated; the engine update does that.");
		Assert.AreEqual("{}", File.ReadAllText(Luarc));
	}

	[TestMethod]
	public void AnEmptyApiFolder_IsFilled()
	{
		TENGameProject project = NewProject();

		Directory.CreateDirectory(ApiFolder);

		TenApiProvisioningResult result = TenApiProvisioningService.EnsureApi(project, s_engine);

		Assert.IsTrue(result.HasFlag(TenApiProvisioningResult.ApiGenerated));
		Assert.IsTrue(Directory.EnumerateFiles(ApiFolder).Any());
	}

	[TestMethod]
	public void TheSecondOpen_FindsNothingMissing()
	{
		TENGameProject project = NewProject();

		_ = TenApiProvisioningService.EnsureApi(project, s_engine);

		Assert.AreEqual(TenApiProvisioningResult.None, TenApiProvisioningService.EnsureApi(project, s_engine));
	}

	[TestMethod]
	public void TheStubs_AreGeneratedIntoATemporaryFolderAndSwappedIn_WithTheStampAndTheMainFile_AndNothingIsLeftBehind()
	{
		TENGameProject project = NewProject();

		_ = TenApiProvisioningService.EnsureApi(project, s_engine);

		Assert.IsTrue(File.Exists(Path.Combine(ApiFolder, TENApiService.MainFileName)), "The main file is there.");
		Assert.IsTrue(TENApiService.TryReadStamp(ApiFolder, out Version? stamped));
		Assert.AreEqual(s_engine, stamped);
		Assert.AreEqual(0, Directory.GetDirectories(ScriptRoot).Count(static folder => Path.GetFileName(folder).StartsWith(".API.", StringComparison.Ordinal)), "No temporary or old folder is left.");
	}

	[TestMethod]
	public void AGenerationThatFails_LeavesNoPartialFolder_AndNoTemporaryOne()
	{
		TENGameProject project = NewProject();
		string source = Path.Combine(_root, "Broken");

		Directory.CreateDirectory(source);
		File.WriteAllText(Path.Combine(source, "API.xml"), "<not valid xml");

		Assert.ThrowsException<System.Xml.XmlException>(() => TenApiProvisioningService.EnsureApi(project, s_engine, source));

		Assert.IsFalse(Directory.Exists(ApiFolder), "A failed generation does not leave a partial .API folder.");
		Assert.AreEqual(0, Directory.GetDirectories(ScriptRoot).Count(static folder => Path.GetFileName(folder).StartsWith(".API", StringComparison.Ordinal)), "The temporary folder is removed.");
	}

	[TestMethod]
	public void APartialFolderOfOurs_StampButNoMainFile_IsGeneratedAgainOnTheNextOpen()
	{
		TENGameProject project = NewProject();

		Directory.CreateDirectory(ApiFolder);
		File.WriteAllText(Path.Combine(ApiFolder, TENApiService.StampFileName), "{ \"engineVersion\": \"1.8.0\", \"files\": [\"Half.lua\"] }");
		File.WriteAllText(Path.Combine(ApiFolder, "Half.lua"), "-- half");

		TenApiProvisioningResult result = TenApiProvisioningService.EnsureApi(project, s_engine);

		Assert.IsTrue(result.HasFlag(TenApiProvisioningResult.ApiGenerated));
		Assert.IsTrue(File.Exists(Path.Combine(ApiFolder, TENApiService.MainFileName)));
		Assert.IsFalse(File.Exists(Path.Combine(ApiFolder, "Half.lua")), "The partial folder was replaced by a complete one.");
	}

	[TestMethod]
	public void AFolderWithoutOurStamp_EvenWithoutTheMainFile_IsTheAuthorsAndStays()
	{
		TENGameProject project = NewProject();

		Directory.CreateDirectory(ApiFolder);
		File.WriteAllText(Path.Combine(ApiFolder, "Mine.lua"), "-- mine");

		Assert.AreEqual(TenApiProvisioningResult.LuarcCopied, TenApiProvisioningService.EnsureApi(project, s_engine));
		Assert.AreEqual("-- mine", File.ReadAllText(Path.Combine(ApiFolder, "Mine.lua")));
	}

	[TestMethod]
	public void AMissingEngine_WritesNoVersionInTheStamp_SoTheStubsAreMadeAgainOnceTheEngineIsThere()
	{
		TENGameProject project = NewProject();

		// The engine files are missing: the version is 0.0.
		_ = TenApiProvisioningService.EnsureApi(project, new Version(0, 0));

		Assert.IsTrue(TENApiService.TryReadStamp(ApiFolder, out Version? stamped));
		Assert.IsNull(stamped, "No version is recorded for an engine that is not there.");
		Assert.AreEqual(TenApiProvisioningResult.None, TenApiProvisioningService.EnsureApi(project, new Version(0, 0)), "While the engine is missing nothing is tried again.");

		TenApiProvisioningResult later = TenApiProvisioningService.EnsureApi(project, s_engine);

		Assert.IsTrue(later.HasFlag(TenApiProvisioningResult.ApiGenerated));
		Assert.IsTrue(TENApiService.TryReadStamp(ApiFolder, out stamped));
		Assert.AreEqual(s_engine, stamped);
		StringAssert.Contains(File.ReadAllText(Directory.EnumerateFiles(ApiFolder, "*.lua").First()), "TEN 1.8.0 API");
	}

	[TestMethod]
	public async Task TheAsyncEntry_RunsOffTheCallingThread_AndWritesTheSameFiles()
	{
		TENGameProject project = NewProject();

		Assert.IsTrue(TenApiProvisioningService.IsApiMissing(project), "A cheap check says that stubs are needed.");

		// The version comes from the engine files, which this project does not have: the stubs record none.
		_ = await TenApiProvisioningService.EnsureApiAsync(project);

		Assert.IsTrue(File.Exists(Path.Combine(ApiFolder, TENApiService.MainFileName)));
		Assert.IsFalse(TenApiProvisioningService.IsApiMissing(project));
	}

	[TestMethod]
	public void AStaleTemporaryFolder_IsRemovedOnTheNextOpen_AndAYoungOneIsKept()
	{
		TENGameProject project = NewProject();
		string stale = Path.Combine(ScriptRoot, ".API.tmp-old");
		string young = Path.Combine(ScriptRoot, ".API.tmp-young");

		Directory.CreateDirectory(stale);
		Directory.CreateDirectory(young);
		Directory.SetLastWriteTimeUtc(stale, DateTime.UtcNow.AddHours(-3));

		_ = TenApiProvisioningService.EnsureApi(project, s_engine);

		Assert.IsFalse(Directory.Exists(stale));
		Assert.IsTrue(Directory.Exists(young), "A generation that may still be running keeps its folder.");
	}

	// Writes the stamp of the folder with the manifest that lists what it holds now (the stubs of an older generation, which a test pretends to be ours).
	private void AddGeneratedFile(string relative, string text)
	{
		string path = Path.Combine(ApiFolder, relative.Replace('/', Path.DirectorySeparatorChar));

		Directory.CreateDirectory(Path.GetDirectoryName(path)!);
		File.WriteAllText(path, text);

		Assert.IsTrue(TENApiService.TryReadManifest(ApiFolder, out HashSet<string>? files));

		files!.Add(relative);

		File.WriteAllText(Path.Combine(ApiFolder, TENApiService.StampFileName), System.Text.Json.JsonSerializer.Serialize(new { engineVersion = "1.7.0", files = files.Order().ToArray() }));
	}

	[TestMethod]
	public void TheStamp_ListsTheFilesThatTheGenerationWrote()
	{
		TENGameProject project = NewProject();

		_ = TenApiProvisioningService.EnsureApi(project, s_engine);

		Assert.IsTrue(TENApiService.TryReadManifest(ApiFolder, out HashSet<string>? files));
		Assert.IsTrue(files!.Contains(TENApiService.MainFileName));
		Assert.IsFalse(files.Contains(TENApiService.StampFileName), "The stamp is not a stub.");

		string[] written = [.. Directory.EnumerateFiles(ApiFolder, "*", SearchOption.AllDirectories).Select(file => Path.GetRelativePath(ApiFolder, file).Replace('\\', '/')).Where(static file => file != TENApiService.StampFileName)];

		CollectionAssert.AreEquivalent(written, files.ToArray(), "The manifest is exactly the generated files.");
	}

	[TestMethod]
	public void AnEngineUpdate_ReplacesTheGeneratedFiles_ButKeepsTheFilesTheAuthorAddedToTheApiFolder()
	{
		TENGameProject project = NewProject();

		_ = TenApiProvisioningService.EnsureApi(project, new Version(1, 7, 0));

		AddGeneratedFile("Removed.lua", "-- a stub that the new engine no longer has");
		File.WriteAllText(Path.Combine(ApiFolder, "Mine.lua"), "-- my own stubs");
		Directory.CreateDirectory(Path.Combine(ApiFolder, "Sub"));
		File.WriteAllText(Path.Combine(ApiFolder, "Sub", "Deep.lua"), "-- mine, deeper");

		TENApiService.InjectTENApi(project, s_engine);

		Assert.AreEqual("-- my own stubs", File.ReadAllText(Path.Combine(ApiFolder, "Mine.lua")));
		Assert.AreEqual("-- mine, deeper", File.ReadAllText(Path.Combine(ApiFolder, "Sub", "Deep.lua")));
		Assert.IsFalse(File.Exists(Path.Combine(ApiFolder, "Removed.lua")), "A generated file that the new generation does not write goes.");
		StringAssert.Contains(File.ReadAllText(Path.Combine(ApiFolder, TENApiService.MainFileName)), "TEN 1.8.0 API", "The stubs are the new ones.");
		Assert.AreEqual(0, Directory.GetDirectories(ScriptRoot).Count(static folder => Path.GetFileName(folder).StartsWith(".API.", StringComparison.Ordinal)), "The old folder is gone.");

		// The new manifest does not list the files of the author, so the next update leaves them again.
		Assert.IsTrue(TENApiService.TryReadManifest(ApiFolder, out HashSet<string>? files));
		Assert.IsFalse(files!.Contains("Mine.lua"));
		Assert.IsFalse(files.Contains("Sub/Deep.lua"));

		TENApiService.InjectTENApi(project, new Version(1, 9, 0));

		Assert.AreEqual("-- my own stubs", File.ReadAllText(Path.Combine(ApiFolder, "Mine.lua")));
	}

	[TestMethod]
	public void AFileOfTheAuthorThatTakesTheNameOfANewStub_IsKeptBesideIt()
	{
		TENGameProject project = NewProject();

		_ = TenApiProvisioningService.EnsureApi(project, new Version(1, 7, 0));

		// A name that the next generation writes too, and that the old manifest does not list: the author made it.
		Assert.IsTrue(TENApiService.TryReadManifest(ApiFolder, out HashSet<string>? files));

		string newName = files!.Where(static file => file != TENApiService.MainFileName).First();
		string withoutIt = System.Text.Json.JsonSerializer.Serialize(new { engineVersion = "1.7.0", files = files!.Where(file => file != newName).ToArray() });

		File.WriteAllText(Path.Combine(ApiFolder, TENApiService.StampFileName), withoutIt);
		File.WriteAllText(Path.Combine(ApiFolder, newName.Replace('/', Path.DirectorySeparatorChar)), "-- written by the author");

		TENApiService.InjectTENApi(project, s_engine);

		StringAssert.Contains(File.ReadAllText(Path.Combine(ApiFolder, newName.Replace('/', Path.DirectorySeparatorChar))), "TEN 1.8.0 API");
		Assert.AreEqual("-- written by the author", File.ReadAllText(Path.Combine(ApiFolder, newName.Replace('/', Path.DirectorySeparatorChar)) + ".user"), "The file of the author is beside the stub, not replaced.");
	}

	[TestMethod]
	public void AFileOfTheAuthorThatCannotBeMoved_KeepsTheOldFolderRenamed_AndNothingIsDeleted()
	{
		TENGameProject project = NewProject();

		_ = TenApiProvisioningService.EnsureApi(project, new Version(1, 7, 0));

		// The author made a folder named like a stub that the new generation writes as a file, so a file below it has no place in the new folder.
		Assert.IsTrue(TENApiService.TryReadManifest(ApiFolder, out HashSet<string>? files));

		string stub = files!.Where(static file => file != TENApiService.MainFileName && !file.Contains('/', StringComparison.Ordinal)).First();

		File.Delete(Path.Combine(ApiFolder, stub));
		Directory.CreateDirectory(Path.Combine(ApiFolder, stub));
		File.WriteAllText(Path.Combine(ApiFolder, stub, "Precious.lua"), "-- precious");
		File.WriteAllText(Path.Combine(ApiFolder, "Mine.lua"), "-- other");

		TENApiService.InjectTENApi(project, s_engine);

		string[] kept = [.. Directory.GetDirectories(ScriptRoot).Where(static folder => Path.GetFileName(folder).StartsWith(".API.old-", StringComparison.Ordinal))];

		Assert.AreEqual(1, kept.Length, "The old folder is renamed and kept, not deleted.");
		Assert.AreEqual("-- precious", File.ReadAllText(Path.Combine(kept[0], stub, "Precious.lua")));
		Assert.IsTrue(File.Exists(Path.Combine(ApiFolder, TENApiService.MainFileName)), "The new stubs are in place.");
		Assert.AreEqual("-- other", File.ReadAllText(Path.Combine(ApiFolder, "Mine.lua")), "The files that could be moved were moved.");

		// A later open does not delete a folder that holds a file of the author.
		_ = TenApiProvisioningService.EnsureApi(project, s_engine);

		Assert.IsTrue(Directory.Exists(kept[0]));
	}

	[TestMethod]
	public void ARenamedOldFolder_ThatHoldsOnlyGeneratedFiles_IsRemovedOnTheNextOpen()
	{
		TENGameProject project = NewProject();

		_ = TenApiProvisioningService.EnsureApi(project, new Version(1, 7, 0));

		// The leftover of a swap that could not delete the old folder because an editor held a file: a copy of a generated folder.
		string leftover = Path.Combine(ScriptRoot, ".API.old-held");

		CopyFolder(ApiFolder, leftover);

		// A second leftover with a file that the manifest does not list.
		string authors = Path.Combine(ScriptRoot, ".API.old-authors");

		CopyFolder(ApiFolder, authors);
		File.WriteAllText(Path.Combine(authors, "Mine.lua"), "-- mine");

		// And one with no manifest (an earlier TombIDE): never touched.
		string unknown = Path.Combine(ScriptRoot, ".API.old-unknown");

		Directory.CreateDirectory(unknown);
		File.WriteAllText(Path.Combine(unknown, "Some.lua"), "-- unknown");

		_ = TenApiProvisioningService.EnsureApi(project, s_engine);

		Assert.IsFalse(Directory.Exists(leftover), "A folder of generated files only is removed.");
		Assert.IsTrue(Directory.Exists(authors), "A folder with a file of the author stays.");
		Assert.IsTrue(Directory.Exists(unknown), "A folder that has no manifest is not ours to delete.");
	}

	private static void CopyFolder(string source, string target)
	{
		foreach (string file in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories))
		{
			string destination = Path.Combine(target, Path.GetRelativePath(source, file));

			Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
			File.Copy(file, destination);
		}
	}

	[TestMethod]
	public void AProjectOfAnotherGame_IsLeftAlone()
	{
		string levels = Path.Combine(_root, "Levels");
		IGameProject project = new TR4GameProject("Game", _root, levels, ScriptRoot);

		Assert.AreEqual(TenApiProvisioningResult.None, TenApiProvisioningService.EnsureApi(project, s_engine));
		Assert.IsFalse(Directory.Exists(ApiFolder));
		Assert.IsFalse(File.Exists(Luarc));
	}

	[TestMethod]
	public void AProjectWhoseScriptFolderIsGone_IsLeftAlone_AndNoFolderIsCreated()
	{
		TENGameProject project = NewProject(withEngineFolder: false);

		Assert.AreEqual(TenApiProvisioningResult.None, TenApiProvisioningService.EnsureApi(project, s_engine));
		Assert.IsFalse(Directory.Exists(Path.Combine(_root, "Scripts")), "The legacy script folder of a project without an Engine folder is not created.");
	}

	[TestMethod]
	public void TheEngineInstallAndUpdate_StillReplaceTheLuarc()
	{
		TENGameProject project = NewProject();

		File.WriteAllText(Luarc, "{}");

		TENApiService.InjectTENApi(project, s_engine);

		StringAssert.Contains(File.ReadAllText(Luarc), "workspace.library", "InjectTENApi keeps its behaviour for the install and the update.");
	}
}
