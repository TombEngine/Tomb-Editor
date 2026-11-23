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
