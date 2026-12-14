using TombIDE.Core.Engines;
using TombIDE.Core.Projects;
using TombIDE.Core.Tests.Support;
using TombIDE.Fixtures;
using EngineIds = TombIDE.Fixtures.EngineIds;

namespace TombIDE.Core.Tests.Engines;

/// <summary>
/// The API stubs of the Tomb Engine, which a project that is opened is completed with and which are never replaced when they are there (plan step 3.2a; research items 30
/// and 64).
/// </summary>
[TestClass]
public class TenApiStubTests
{
	private readonly IEngineQuirkProvider _quirks = new EngineQuirkProvider();

	private FixtureWorkspace _workspace = null!;

	[TestInitialize]
	public void CreateWorkspace()
		=> _workspace = new FixtureWorkspace();

	[TestCleanup]
	public void DeleteWorkspace()
		=> _workspace.Dispose();

	private async Task<IReadOnlyList<string>> CompleteAsync(Project project)
		=> await _quirks.For(project.Engine).CompleteOpenedProjectAsync(project, RepositoryResources.Resources);

	private Project OpenTenProject(out FixtureProject fixture)
	{
		fixture = _workspace.CreateProject(EngineIds.Ten);

		return Documents.ProjectOf(fixture);
	}

	[TestMethod]
	public async Task AProjectWithoutStubsGetsThemAndTheConfiguration()
	{
		Project project = OpenTenProject(out _);

		IReadOnlyList<string> written = await CompleteAsync(project);

		CollectionAssert.AreEquivalent(new[] { ".API", ".luarc.json" }, written.ToArray());
		Assert.IsTrue(File.Exists(Path.Combine(project.ScriptDirectory, ".API", "TEN.lua")));
		StringAssert.Contains(File.ReadAllText(Path.Combine(project.ScriptDirectory, ".API", ".tide-api.json")), "1.7.2");
	}

	[TestMethod]
	public async Task AProjectThatHasThemIsNotTouchedAgain()
	{
		Project project = OpenTenProject(out _);

		_ = await CompleteAsync(project);

		string[] before = Scenarios.Snapshot(project.ScriptDirectory);

		IReadOnlyList<string> written = await CompleteAsync(project);

		Assert.AreEqual(0, written.Count);
		CollectionAssert.AreEqual(before, Scenarios.Snapshot(project.ScriptDirectory));
	}

	[TestMethod]
	public async Task AConfigurationThatTheAuthorEditedIsNeverReplaced()
	{
		Project project = OpenTenProject(out _);
		string luarc = FixtureProjects.WriteText(project.ScriptDirectory, ".luarc.json", "{ \"mine\": true }");

		IReadOnlyList<string> written = await CompleteAsync(project);

		CollectionAssert.AreEqual(new[] { ".API" }, written.ToArray());
		Assert.AreEqual("{ \"mine\": true }", File.ReadAllText(luarc));
	}

	[TestMethod]
	public async Task AnApiFolderWithFilesAndNoStampIsTheEnginesOwnAndStays()
	{
		Project project = OpenTenProject(out _);
		string own = FixtureProjects.WriteText(project.ScriptDirectory, ".API/Engine.lua", "own");

		IReadOnlyList<string> written = await CompleteAsync(project);

		CollectionAssert.AreEqual(new[] { ".luarc.json" }, written.ToArray());
		Assert.AreEqual("own", File.ReadAllText(own));
		Assert.IsFalse(File.Exists(Path.Combine(project.ScriptDirectory, ".API", "TEN.lua")));
	}

	[TestMethod]
	public async Task APartialFolderOfTheIdeIsGeneratedAgainAndTheFilesOfTheAuthorAreKept()
	{
		Project project = OpenTenProject(out _);
		string api = Path.Combine(project.ScriptDirectory, ".API");

		// The stamp is there and the main file is not: a generation that stopped in the middle.
		_ = FixtureProjects.WriteText(api, TenApiStubs.StampFileName, "{ \"engineVersion\": \"1.7.2\", \"files\": [ \"Partial.lua\" ] }");
		_ = FixtureProjects.WriteText(api, "Partial.lua", "generated");
		_ = FixtureProjects.WriteText(api, "Mine.lua", "mine");

		IReadOnlyList<string> written = await CompleteAsync(project);

		CollectionAssert.Contains(written.ToArray(), ".API");
		Assert.IsTrue(File.Exists(Path.Combine(api, "TEN.lua")));
		Assert.AreEqual("mine", File.ReadAllText(Path.Combine(api, "Mine.lua")), "A file that the stamp does not list is the author's and moves into the new folder");
		Assert.IsFalse(File.Exists(Path.Combine(api, "Partial.lua")), "A file that the stamp lists is ours and is not kept");
		Assert.AreEqual(0, Directory.GetDirectories(project.ScriptDirectory, ".API.old-*").Length, "The old folder is deleted when nothing of the author is left in it");
	}

	[TestMethod]
	public async Task AFileOfTheAuthorThatTakesTheNameOfANewStub_IsKeptBesideItWithUserAdded()
	{
		Project project = OpenTenProject(out _);
		string api = Path.Combine(project.ScriptDirectory, TenApiStubs.ApiFolderName);

		_ = await CompleteAsync(project);

		// A name that the next generation writes too and that the stamp does not list: the author made it. The main file is missing, so the folder is a partial one of ours.
		Assert.IsTrue(TenApiStubs.TryReadManifest(api, out HashSet<string>? manifest));

		HashSet<string> files = manifest ?? [];
		string newName = files.Where(static file => file != TenApiStubs.MainFileName).First();
		string newPath = Path.Combine(api, newName.Replace('/', Path.DirectorySeparatorChar));
		string[] listed = [.. files.Where(file => file != newName)];

		File.WriteAllText(Path.Combine(api, TenApiStubs.StampFileName), System.Text.Json.JsonSerializer.Serialize(new { engineVersion = "1.7.2", files = listed }));
		File.Delete(Path.Combine(api, TenApiStubs.MainFileName));
		File.WriteAllText(newPath, "-- written by the author");

		_ = await CompleteAsync(project);

		Assert.AreNotEqual("-- written by the author", File.ReadAllText(newPath), "The new stub is in place.");
		Assert.AreEqual("-- written by the author", File.ReadAllText(newPath + ".user"), "The file of the author is beside the stub, not replaced.");
	}

	[TestMethod]
	public async Task ARenamedOldFolderThatHoldsOnlyGeneratedFiles_IsRemovedOnTheNextOpen()
	{
		Project project = OpenTenProject(out _);
		string api = Path.Combine(project.ScriptDirectory, TenApiStubs.ApiFolderName);

		_ = await CompleteAsync(project);

		// The leftover of a swap that could not delete the old folder because an editor held a file: a copy of a generated folder.
		string leftover = Path.Combine(project.ScriptDirectory, TenApiStubs.ReplacedFolderPrefix + "held");
		string authors = Path.Combine(project.ScriptDirectory, TenApiStubs.ReplacedFolderPrefix + "authors");
		string unknown = Path.Combine(project.ScriptDirectory, TenApiStubs.ReplacedFolderPrefix + "unknown");

		CopyFolder(api, leftover);
		CopyFolder(api, authors);
		File.WriteAllText(Path.Combine(authors, "Mine.lua"), "-- mine");

		// One with no stamp (an earlier TombIDE) is never touched.
		_ = FixtureProjects.WriteText(unknown, "Some.lua", "-- unknown");

		_ = await CompleteAsync(project);

		Assert.IsFalse(Directory.Exists(leftover), "A folder of generated files only is removed.");
		Assert.IsTrue(Directory.Exists(authors), "A folder with a file of the author stays.");
		Assert.IsTrue(Directory.Exists(unknown), "A folder that has no manifest is not ours to delete.");
	}

	private static void CopyFolder(string source, string target)
	{
		foreach (string file in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories))
		{
			string destination = Path.Combine(target, Path.GetRelativePath(source, file));

			_ = Directory.CreateDirectory(Path.GetDirectoryName(destination) ?? target);
			File.Copy(file, destination);
		}
	}

	[TestMethod]
	public async Task AFolderThatCannotBeSetAside_KeepsTheOldFolderAsItWasAndLeavesNoTemporaryFolder()
	{
		Project project = OpenTenProject(out _);
		string api = Path.Combine(project.ScriptDirectory, ".API");

		_ = FixtureProjects.WriteText(api, TenApiStubs.StampFileName, "{ \"engineVersion\": \"1.7.2\", \"files\": [ \"Partial.lua\" ] }");
		string held = FixtureProjects.WriteText(api, "Mine.lua", "mine");

		// An open file keeps Windows from renaming the folder that holds it, as an editor or a language server does.
		using (var open = new FileStream(held, FileMode.Open, FileAccess.Read, FileShare.Read))
		{
			await Assert.ThrowsExceptionAsync<IOException>(() => CompleteAsync(project));

			Assert.AreEqual("mine", File.ReadAllText(Path.Combine(api, "Mine.lua")), "The old folder is where it was.");
			Assert.AreEqual(0, Directory.GetDirectories(project.ScriptDirectory, ".API.tmp-*").Length, "The generated folder is deleted.");
			Assert.AreEqual(0, Directory.GetDirectories(project.ScriptDirectory, ".API.old-*").Length);
		}

		_ = await CompleteAsync(project);

		Assert.IsTrue(File.Exists(Path.Combine(api, "TEN.lua")), "The next open generates them.");
	}

	[TestMethod]
	public async Task StubsThatWereMadeWithoutAKnownEngineVersionAreMadeAgainOnceItIsKnown()
	{
		Project project = OpenTenProject(out _);
		string api = Path.Combine(project.ScriptDirectory, ".API");

		_ = FixtureProjects.WriteText(api, TenApiStubs.StampFileName, "{ \"engineVersion\": null, \"files\": [ \"TEN.lua\" ] }");
		_ = FixtureProjects.WriteText(api, TenApiStubs.MainFileName, "old");

		IReadOnlyList<string> written = await CompleteAsync(project);

		CollectionAssert.Contains(written.ToArray(), ".API");
		StringAssert.Contains(File.ReadAllText(Path.Combine(api, ".tide-api.json")), "1.7.2");
		Assert.AreNotEqual("old", File.ReadAllText(Path.Combine(api, TenApiStubs.MainFileName)));
	}

	[TestMethod]
	public async Task AProjectWhoseScriptFolderIsGoneHasNothingToComplete()
	{
		Project project = OpenTenProject(out _);

		Directory.Delete(project.ScriptDirectory, recursive: true);

		Assert.AreEqual(0, (await CompleteAsync(project)).Count);
		Assert.IsFalse(Directory.Exists(project.ScriptDirectory));
	}

	[TestMethod]
	public async Task AnEngineWithoutQuirksHasNothingToComplete()
	{
		FixtureProject fixture = _workspace.CreateProject(EngineIds.Trle);
		Project project = Documents.ProjectOf(fixture);
		string[] before = Scenarios.Snapshot(fixture.Root);

		Assert.AreEqual(0, (await CompleteAsync(project)).Count);
		CollectionAssert.AreEqual(before, Scenarios.Snapshot(fixture.Root));
	}

	[TestMethod]
	public async Task AStaleTemporaryFolderIsDeletedAndAYoungOneIsKept()
	{
		Project project = OpenTenProject(out _);
		string stale = Path.Combine(project.ScriptDirectory, TenApiStubs.TemporaryFolderPrefix + "stale");
		string young = Path.Combine(project.ScriptDirectory, TenApiStubs.TemporaryFolderPrefix + "young");

		_ = Directory.CreateDirectory(stale);
		_ = Directory.CreateDirectory(young);
		Directory.SetLastWriteTimeUtc(stale, DateTime.UtcNow.AddHours(-2));

		_ = await CompleteAsync(project);

		Assert.IsFalse(Directory.Exists(stale));
		Assert.IsTrue(Directory.Exists(young), "It may belong to a generation that is still running");
	}

	[TestMethod]
	public void TheManifestAndTheStampAreReadBack()
	{
		string api = _workspace.PathOf("api");

		_ = FixtureProjects.WriteText(api, TenApiStubs.StampFileName, "{ \"engineVersion\": \"1.7.2\", \"files\": [ \"a.lua\", \"b/c.lua\" ] }");

		Assert.IsTrue(TenApiStubs.TryReadStamp(api, out Version? version));
		Assert.AreEqual(new Version(1, 7, 2), version);
		Assert.IsTrue(TenApiStubs.TryReadManifest(api, out HashSet<string>? files));
		CollectionAssert.AreEquivalent(new[] { "a.lua", "b/c.lua" }, files?.ToArray());
		Assert.IsFalse(TenApiStubs.TryReadStamp(_workspace.PathOf("none"), out _));
	}

	[TestMethod]
	public void AStampThatCannotBeReadStillSaysThatTheFolderIsOurs()
	{
		string api = _workspace.PathOf("api");

		_ = FixtureProjects.WriteText(api, TenApiStubs.StampFileName, "not json");

		Assert.IsTrue(TenApiStubs.TryReadStamp(api, out Version? version));
		Assert.IsNull(version);
		Assert.IsFalse(TenApiStubs.TryReadManifest(api, out _));
	}

	[TestMethod]
	public void AnUpdateWritesAConfigurationThatIsNotThere()
	{
		string script = _workspace.PathOf("script");
		string shipped = File.ReadAllText(Path.Combine(RepositoryResources.TenApiDirectory, TenApiStubs.LuarcFileName));

		_ = Directory.CreateDirectory(script);

		Assert.AreEqual(LuarcRefresh.Written, TenApiStubs.RefreshLuarc(script, RepositoryResources.TenApiDirectory));
		Assert.AreEqual(shipped, File.ReadAllText(Path.Combine(script, TenApiStubs.LuarcFileName)));
	}

	[TestMethod]
	public void AnUpdateReplacesAConfigurationThatAnEarlierIdeWrote()
	{
		string script = _workspace.PathOf("script");
		string shipped = File.ReadAllText(Path.Combine(RepositoryResources.TenApiDirectory, TenApiStubs.LuarcFileName));
		string luarc = FixtureProjects.WriteText(script, TenApiStubs.LuarcFileName, "{\n\t\"diagnostics\": {\n\t\t\"disable\": [\n\t\t\t\"duplicate-set-field\"\n\t\t]\n\t}\n}\n");

		Assert.AreEqual(LuarcRefresh.Written, TenApiStubs.RefreshLuarc(script, RepositoryResources.TenApiDirectory));
		Assert.AreEqual(shipped, File.ReadAllText(luarc));
	}

	[TestMethod]
	public void AnUpdateLeavesTheCurrentConfigurationAsItIs_WhateverItsLineEndingsAndIndentation()
	{
		string script = _workspace.PathOf("script");
		string current = "{ \"workspace.library\": [ \".API\" ], \"diagnostics\": { \"disable\": [ \"duplicate-set-field\" ] } }";
		string luarc = FixtureProjects.WriteText(script, TenApiStubs.LuarcFileName, current);

		Assert.AreEqual(LuarcRefresh.Unchanged, TenApiStubs.RefreshLuarc(script, RepositoryResources.TenApiDirectory));
		Assert.AreEqual(current, File.ReadAllText(luarc));
	}

	[TestMethod]
	[DataRow("{ \"diagnostics\": { \"disable\": [ \"duplicate-set-field\", \"lowercase-global\" ] } }")]
	[DataRow("{ \"workspace.library\": [ \".API\", \"Libraries\" ] }")]
	[DataRow("not json // the author's notes")]
	public void AnUpdateKeepsAConfigurationThatTheAuthorEdited(string edited)
	{
		string script = _workspace.PathOf("script");
		string luarc = FixtureProjects.WriteText(script, TenApiStubs.LuarcFileName, edited);

		Assert.AreEqual(LuarcRefresh.KeptEdited, TenApiStubs.RefreshLuarc(script, RepositoryResources.TenApiDirectory));
		Assert.AreEqual(edited, File.ReadAllText(luarc));
	}
}
