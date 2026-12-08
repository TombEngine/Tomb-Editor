using CommunityToolkit.Mvvm.Input;
using TombIDE.Core.Recents;
using TombIDE.Core.Sessions;
using TombIDE.Presentation.Shell;
using TombIDE.Presentation.StartPage;
using EngineIds = TombIDE.Fixtures.EngineIds;

namespace TombIDE.Core.Tests.Shell;

/// <summary>
/// A project of TombIDE 1.x is converted when it opens, and the new file is named after the project (<c>TombEngine.trproj</c> becomes <c>Quick Fix Check.trproj</c>). What still holds the old path (a row
/// of the start page that was made before, a shortcut, a command line, a list that another TombIDE changed) finds the converted file where it went (round 4).
/// </summary>
[TestClass]
public class ConvertedProjectFileTests
{
	private static ShellParts CreateParts()
		=> new(static self => self.StandardPages());

	private static StartPageProjectRow[] RowsOf(ShellParts parts)
		=> [.. parts.StartPage.Items.OfType<StartPageProjectRow>()];

	// The session that opened, or a failure that says so.
	private static ProjectSessionViewModel Opened(ShellOpenOutcome outcome)
		=> outcome.Session ?? throw new AssertFailedException("The project did not open: " + outcome.Status);

	[TestMethod]
	public async Task ARowThatWasMadeBeforeTheConversionOpensTheConvertedFile()
	{
		using ShellParts parts = CreateParts();

		string oldFile = parts.Workspace.CreateProject(EngineIds.Ten, name: "Quick Fix Check").TrprojPath;

		// The project is on the list under its file of TombIDE 1.x, and the start page shows that row.
		_ = await parts.Recents.AddAsync(oldFile);
		await parts.StartPage.RefreshAsync();

		StartPageProjectRow stale = RowsOf(parts).Single();

		Assert.IsTrue(string.Equals(oldFile, stale.ProjectFile, StringComparison.OrdinalIgnoreCase));

		// Something opens the project and converts it, then it is closed again.
		ShellOpenOutcome first = await parts.Shell.OpenProjectAsync(oldFile);
		string converted = Opened(first).ProjectFile;

		Assert.AreNotEqual(oldFile, converted, "The conversion named the file after the project.");
		Assert.IsFalse(File.Exists(oldFile));

		_ = await parts.Shell.CloseSessionAsync(Opened(first));
		await parts.StartPage.RefreshAsync();

		Assert.AreEqual(converted, RowsOf(parts).Single().ProjectFile, "The list and the row follow the new name.");

		// The row that was made before still has the old path: it opens the converted file, and no box says that the file is not there.
		await ((IAsyncRelayCommand)stale.OpenCommand).ExecuteAsync(null);

		Assert.AreEqual(converted, parts.Shell.ActiveSession?.ProjectFile);
		Assert.AreEqual(0, parts.Prompts.Errors.Count, "Nothing was reported as missing.");
	}

	[TestMethod]
	public async Task AnOldPathOpensTheConvertedFileWhateverTheListHolds()
	{
		using ShellParts parts = CreateParts();

		string oldFile = parts.Workspace.CreateProject(EngineIds.Ten, name: "Quick Fix Check").TrprojPath;

		ShellOpenOutcome first = await parts.Shell.OpenProjectAsync(oldFile);
		string converted = Opened(first).ProjectFile;

		_ = await parts.Shell.CloseSessionAsync(Opened(first));

		// The project is not on the list any more: the backup that the conversion kept beside the new file tells that it is the converted one.
		_ = await parts.Recents.RemoveAsync(converted);

		Assert.AreEqual(converted, await parts.Shell.FindConvertedProjectFileAsync(oldFile), "The converted file is found.");

		ShellOpenOutcome second = await parts.Shell.OpenProjectAsync(oldFile);

		Assert.AreEqual(ShellOpenStatus.Opened, second.Status);
		Assert.AreEqual(converted, second.Session?.ProjectFile);
	}

	[TestMethod]
	public async Task AFileThatIsMissingForGoodIsStillMissing()
	{
		using ShellParts parts = CreateParts();

		string gone = Path.Combine(parts.Workspace.Root, "nowhere", "Lost.trproj");

		Assert.IsNull(await parts.Shell.FindConvertedProjectFileAsync(gone));

		string file = parts.Workspace.CreateProject(EngineIds.Ten, name: "Quick Fix Check").TrprojPath;

		// A project file that is there is not looked for elsewhere.
		Assert.IsNull(await parts.Shell.FindConvertedProjectFileAsync(file));
	}

	[TestMethod]
	public async Task TheStartPageReadsTheListAgainWhenTheWindowComesToTheFront()
	{
		using ShellParts parts = CreateParts();

		await parts.StartPage.RefreshAsync();

		Assert.AreEqual(0, RowsOf(parts).Length);

		// Another TombIDE adds a project to the list of the same folder: this process is not told, and the window reads the list when it comes to the front.
		var other = new RecentProjectsStore(Path.Combine(parts.Workspace.Root, "config"));

		_ = await other.RecordOpenedAsync(parts.Workspace.CreateProject(EngineIds.Ten, name: "Quick Fix Check").TrprojPath);

		await parts.Shell.NotifyWindowActivatedAsync();

		Assert.AreEqual(1, RowsOf(parts).Length);
	}

	[TestMethod]
	public async Task ARowThatIsMarkedMissingAfterTheConversionOpensTheConvertedFileToo()
	{
		using ShellParts parts = CreateParts();

		string oldFile = parts.Workspace.CreateProject(EngineIds.Ten, name: "Quick Fix Check").TrprojPath;

		// The list holds the old file (the project was converted by something that did not tell this window), and the row is made after the old file is gone.
		_ = await parts.Recents.AddAsync(oldFile);

		SessionOpenResult result = await parts.Manager.OpenAsync(oldFile);
		ProjectSession session = result.Session ?? throw new AssertFailedException("The project did not open: " + result.Status);
		string converted = session.Project.FilePath;

		await parts.Manager.CloseAsync(session);
		await parts.StartPage.RefreshAsync();

		StartPageProjectRow row = RowsOf(parts).Single();

		Assert.IsTrue(row.IsMissing, "The row has the old path and the file is gone.");

		await ((IAsyncRelayCommand)row.OpenCommand).ExecuteAsync(null);

		Assert.AreEqual(converted, parts.Shell.ActiveSession?.ProjectFile, "The converted file opens, and the user is not asked for a folder.");
		Assert.AreEqual(0, parts.Dialogs.FolderPicks, "No folder picker was shown.");
	}

	[TestMethod]
	public async Task ADeletedProjectFileWithNoBackupDoesNotOpenAnotherProjectOfTheFolder()
	{
		using ShellParts parts = CreateParts();

		string file = parts.Workspace.CreateProject(EngineIds.Ten, name: "Quick Fix Check").TrprojPath;
		string other = Path.Combine(Path.GetDirectoryName(file) ?? string.Empty, "Another.trproj");

		File.Copy(file, other);
		_ = await parts.Recents.AddAsync(other);
		File.Delete(file);

		Assert.IsNull(await parts.Shell.FindConvertedProjectFileAsync(file), "No backup beside it: the file was deleted, it was not converted.");
	}

	[TestMethod]
	public async Task AFolderThatCannotBeReadIsMissingAsBefore()
	{
		using ShellParts parts = CreateParts();

		string file = parts.Workspace.CreateProject(EngineIds.Ten, name: "Quick Fix Check").TrprojPath;
		string folder = Path.GetDirectoryName(file) ?? string.Empty;

		File.Delete(file);

		// The system denies the listing of the folder, as an antivirus or a permission can.
		var directory = new DirectoryInfo(folder);
		var rule = new System.Security.AccessControl.FileSystemAccessRule(System.Security.Principal.WindowsIdentity.GetCurrent().User ?? throw new AssertFailedException("No user."), System.Security.AccessControl.FileSystemRights.ListDirectory, System.Security.AccessControl.AccessControlType.Deny);
		System.Security.AccessControl.DirectorySecurity security = directory.GetAccessControl();

		security.AddAccessRule(rule);
		directory.SetAccessControl(security);

		try
		{
			Assert.IsNull(await parts.Shell.FindConvertedProjectFileAsync(file), "A folder that cannot be listed gives nothing, and the file is missing as before.");
		}
		finally
		{
			security = directory.GetAccessControl();
			_ = security.RemoveAccessRule(rule);
			directory.SetAccessControl(security);
		}
	}

	[TestMethod]
	public async Task TwoActivationsWithNoChangeKeepTheRowsAndAChangeBuildsThemAgain()
	{
		using ShellParts parts = CreateParts();

		_ = await parts.Recents.AddAsync(parts.Workspace.CreateProject(EngineIds.Ten, name: "Verdant Temple").TrprojPath);
		await parts.StartPage.RefreshAsync();

		StartPageProjectRow[] before = RowsOf(parts);

		await parts.Shell.NotifyWindowActivatedAsync();
		await parts.Shell.NotifyWindowActivatedAsync();

		Assert.IsTrue(before.SequenceEqual(RowsOf(parts), ReferenceEqualityComparer.Instance as IEqualityComparer<StartPageProjectRow>), "The rows are the same objects: the list was not built again.");

		var other = new RecentProjectsStore(Path.Combine(parts.Workspace.Root, "config"));

		_ = await other.RecordOpenedAsync(parts.Workspace.CreateProject(EngineIds.Ten, name: "Sunken Archive").TrprojPath);
		await parts.Shell.NotifyWindowActivatedAsync();

		Assert.AreEqual(2, RowsOf(parts).Length, "A change of the list builds the rows again.");
	}
}
