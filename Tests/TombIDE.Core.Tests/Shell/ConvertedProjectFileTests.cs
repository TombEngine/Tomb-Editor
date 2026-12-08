using CommunityToolkit.Mvvm.Input;
using TombIDE.Core.Recents;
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
	private ShellParts _parts = null!;

	[TestInitialize]
	public void Create()
		=> _parts = new ShellParts(static self => self.StandardPages());

	[TestCleanup]
	public void Delete()
		=> _parts.Dispose();

	private StartPageProjectRow[] Rows
		=> [.. _parts.StartPage.Items.OfType<StartPageProjectRow>()];

	[TestMethod]
	public async Task ARowThatWasMadeBeforeTheConversionOpensTheConvertedFile()
	{
		string oldFile = _parts.Workspace.CreateProject(EngineIds.Ten, name: "Quick Fix Check").TrprojPath;

		// The project is on the list under its file of TombIDE 1.x, and the start page shows that row.
		_ = await _parts.Recents.AddAsync(oldFile);
		await _parts.StartPage.RefreshAsync();

		StartPageProjectRow stale = Rows.Single();

		Assert.IsTrue(string.Equals(oldFile, stale.ProjectFile, StringComparison.OrdinalIgnoreCase));

		// Something opens the project and converts it, then it is closed again.
		ShellOpenOutcome first = await _parts.Shell.OpenProjectAsync(oldFile);
		string converted = first.Session!.ProjectFile;

		Assert.AreNotEqual(oldFile, converted, "The conversion named the file after the project.");
		Assert.IsFalse(File.Exists(oldFile));

		_ = await _parts.Shell.CloseSessionAsync(first.Session);
		await _parts.StartPage.RefreshAsync();

		Assert.AreEqual(converted, Rows.Single().ProjectFile, "The list and the row follow the new name.");

		// The row that was made before still has the old path: it opens the converted file, and no box says that the file is not there.
		await ((IAsyncRelayCommand)stale.OpenCommand).ExecuteAsync(null);

		Assert.AreEqual(converted, _parts.Shell.ActiveSession?.ProjectFile);
		Assert.AreEqual(0, _parts.Prompts.Errors.Count, "Nothing was reported as missing.");
	}

	[TestMethod]
	public async Task AnOldPathOpensTheConvertedFileWhateverTheListHolds()
	{
		string oldFile = _parts.Workspace.CreateProject(EngineIds.Ten, name: "Quick Fix Check").TrprojPath;

		ShellOpenOutcome first = await _parts.Shell.OpenProjectAsync(oldFile);
		string converted = first.Session!.ProjectFile;

		_ = await _parts.Shell.CloseSessionAsync(first.Session);

		// The project is not on the list any more: the backup that the conversion kept beside the new file tells that it is the converted one.
		_ = await _parts.Recents.RemoveAsync(converted);

		Assert.AreEqual(converted, await _parts.Shell.FindConvertedProjectFileAsync(oldFile), "The converted file is found.");

		ShellOpenOutcome second = await _parts.Shell.OpenProjectAsync(oldFile);

		Assert.AreEqual(ShellOpenStatus.Opened, second.Status);
		Assert.AreEqual(converted, second.Session?.ProjectFile);
	}

	[TestMethod]
	public async Task AFileThatIsMissingForGoodIsStillMissing()
	{
		string gone = Path.Combine(_parts.Workspace.Root, "nowhere", "Lost.trproj");

		Assert.IsNull(await _parts.Shell.FindConvertedProjectFileAsync(gone));

		string file = _parts.Workspace.CreateProject(EngineIds.Ten, name: "Quick Fix Check").TrprojPath;

		// A project file that is there is not looked for elsewhere.
		Assert.IsNull(await _parts.Shell.FindConvertedProjectFileAsync(file));
	}

	[TestMethod]
	public async Task TheStartPageReadsTheListAgainWhenTheWindowComesToTheFront()
	{
		await _parts.StartPage.RefreshAsync();

		Assert.AreEqual(0, Rows.Length);

		// Another TombIDE adds a project to the list of the same folder: this process is not told, and the window reads the list when it comes to the front.
		var other = new RecentProjectsStore(Path.Combine(_parts.Workspace.Root, "config"));

		_ = await other.RecordOpenedAsync(_parts.Workspace.CreateProject(EngineIds.Ten, name: "Quick Fix Check").TrprojPath);

		await _parts.Shell.NotifyWindowActivatedAsync();

		Assert.AreEqual(1, Rows.Length);
	}
}
