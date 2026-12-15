using TombIDE.Core.Engines;
using TombIDE.Core.Projects;
using TombIDE.Core.Sessions;
using TombIDE.Fixtures;
using EngineIds = TombIDE.Fixtures.EngineIds;

namespace TombIDE.Core.Tests.Sessions;

/// <summary>
/// The comparison of the project file with the open project (plan step 4.7, [SHELL-RELOAD]): the file that something else edited is found, Reload takes it, Keep Mine writes the open project over it,
/// and a write of the session itself is never an external change.
/// </summary>
[TestClass]
public class ProjectDiskCheckTests
{
	private readonly ProjectLockService _locks = new();

	private FixtureWorkspace _workspace = null!;
	private ProjectSessionManager _manager = null!;

	[TestInitialize]
	public void Create()
	{
		_workspace = new FixtureWorkspace();
		_manager = new ProjectSessionManager(new ProjectOpener(EngineCatalog.BuiltIn), _locks, new ProjectDocumentWriter(EngineCatalog.BuiltIn));
	}

	[TestCleanup]
	public void Delete()
	{
		_manager.DisposeAsync().AsTask().GetAwaiter().GetResult();
		_workspace.Dispose();
	}

	private async Task<ProjectSession> OpenAsync()
	{
		FixtureProject fixture = _workspace.CreateProject(EngineIds.Trle);
		SessionOpenResult result = await _manager.OpenAsync(fixture.TrprojPath);

		return result.Session ?? throw new AssertFailedException("No session: " + result.Status);
	}

	// Edits the file as a text editor would: the name inside it changes.
	private static void EditOnDisk(ProjectSession session, string newName)
	{
		string text = File.ReadAllText(session.Project.FilePath);

		File.WriteAllText(session.Project.FilePath, text.Replace("\"" + session.Project.Name + "\"", "\"" + newName + "\"", StringComparison.Ordinal));
	}

	[TestMethod]
	public async Task AFreshlyOpenedProjectMatchesItsFile()
	{
		ProjectSession session = await OpenAsync();

		Assert.AreEqual(ProjectDiskStatus.Unchanged, (await session.CheckDiskAsync()).Status);
	}

	[TestMethod]
	public async Task AWriteOfTheSessionItselfIsNotAnExternalChange()
	{
		ProjectSession session = await OpenAsync();

		_ = await session.UpdateDocumentAsync(static document => document with { Name = "Renamed by the session" });

		Assert.AreEqual(ProjectDiskStatus.Unchanged, (await session.CheckDiskAsync()).Status);
	}

	[TestMethod]
	public async Task AnEditOfTheFileIsFoundAndReloadTakesIt()
	{
		ProjectSession session = await OpenAsync();
		string before = session.Project.Name;

		EditOnDisk(session, "Edited elsewhere");

		ProjectDiskCheck check = await session.CheckDiskAsync();

		Assert.AreEqual(ProjectDiskStatus.Changed, check.Status);
		Assert.AreEqual("Edited elsewhere", check.Document?.Name);
		Assert.AreEqual(before, session.Project.Name, "Nothing changes until the user decides.");

		Assert.IsTrue(await session.ReloadFromDiskAsync());
		Assert.AreEqual("Edited elsewhere", session.Project.Name);
		Assert.AreEqual(ProjectDiskStatus.Unchanged, (await session.CheckDiskAsync()).Status);
	}

	[TestMethod]
	public async Task KeepMineWritesTheOpenProjectOverTheEdit()
	{
		ProjectSession session = await OpenAsync();
		string before = session.Project.Name;

		EditOnDisk(session, "Edited elsewhere");

		await session.KeepOpenProjectAsync();

		Assert.AreEqual(before, session.Project.Name);
		Assert.AreEqual(ProjectDiskStatus.Unchanged, (await session.CheckDiskAsync()).Status);
		StringAssert.Contains(File.ReadAllText(session.Project.FilePath), before);
	}

	[TestMethod]
	public async Task ADeletedFileIsReported()
	{
		ProjectSession session = await OpenAsync();

		File.Delete(session.Project.FilePath);

		Assert.AreEqual(ProjectDiskStatus.Missing, (await session.CheckDiskAsync()).Status);
		Assert.IsFalse(await session.ReloadFromDiskAsync());
	}

	[TestMethod]
	public async Task AFileThatCannotBeReadIsReportedAndNothingIsReloaded()
	{
		ProjectSession session = await OpenAsync();
		string before = session.Project.Name;

		File.WriteAllText(session.Project.FilePath, "{ this is not json");

		Assert.AreEqual(ProjectDiskStatus.Unreadable, (await session.CheckDiskAsync()).Status);
		Assert.IsFalse(await session.ReloadFromDiskAsync());
		Assert.AreEqual(before, session.Project.Name);
	}
}
