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
		File.WriteAllText(Path.Combine(ApiFolder, TENApiService.StampFileName), "{ \"engineVersion\": \"1.8.0\" }");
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
