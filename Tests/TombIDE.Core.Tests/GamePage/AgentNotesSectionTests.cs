using TombIDE.Core.Launching;
using TombIDE.Presentation.Game;
using TombIDE.Presentation.Shell.Pages;
using EngineIds = TombIDE.Fixtures.EngineIds;

namespace TombIDE.Core.Tests.GamePage;

/// <summary>
/// The notes for AI agents on the Game page: when the file beside the project file is written, and the question when something else changed it.
/// </summary>
[TestClass]
public class AgentNotesSectionTests
{
	private readonly GamePageHarness _harness = new();
	private readonly ManualDispatcher _dispatcher = new();

	private string _file = string.Empty;

	[TestCleanup]
	public void DisposeHarness()
		=> _harness.Dispose();

	private async Task<AgentNotesSectionViewModel> OpenAsync(string engine = EngineIds.Trng)
	{
		_harness.Parts.GameDispatcher.Inner = _dispatcher;

		GamePageViewModel page = await _harness.OpenAsync(engine);

		Assert.IsTrue(_harness.Session.NavigateTo(ShellPageIds.Game));

		_file = Path.Combine(_harness.Project.Root, "AGENTS.md");

		return page.Notes;
	}

	[TestMethod]
	public async Task TheNotesAreWrittenAMomentAfterTheLastChange()
	{
		AgentNotesSectionViewModel notes = await OpenAsync();

		Assert.AreEqual(_file, notes.Document.FilePath);

		notes.Document.Text = "D";
		notes.Document.Text = "Dark.";

		Assert.IsFalse(File.Exists(_file));
		Assert.AreEqual(1, _dispatcher.Pending);

		_dispatcher.RunPending();

		Assert.AreEqual("Dark.", File.ReadAllText(_file));
		Assert.IsFalse(notes.HasPendingSave);
		Assert.AreEqual("TombIDE.Shell.Game.Notes.Saved", _harness.Parts.StatusBar.Message);
	}

	[TestMethod]
	public async Task LeavingThePageWritesWhatWaits()
	{
		AgentNotesSectionViewModel notes = await OpenAsync();

		notes.Document.Text = "Dark.";

		Assert.IsTrue(_harness.Session.NavigateTo(ShellPageIds.Levels));
		Assert.AreEqual("Dark.", File.ReadAllText(_file));
	}

	[TestMethod]
	public async Task LaunchGameWritesWhatWaits()
	{
		AgentNotesSectionViewModel notes = await OpenAsync(EngineIds.Ten);

		notes.Document.Text = "Dark.";

		Assert.AreEqual(GameLaunchStatus.Ready, (await _harness.Session.Actions.LaunchGameAsync()).Status);
		Assert.AreEqual("Dark.", File.ReadAllText(_file));
	}

	[TestMethod]
	public async Task ClosingTheProjectWritesWhatWaits()
	{
		AgentNotesSectionViewModel notes = await OpenAsync();

		notes.Document.Text = "Dark.";

		Assert.IsTrue(await _harness.Parts.Shell.CloseSessionAsync(_harness.Session));
		Assert.AreEqual("Dark.", File.ReadAllText(_file));
	}

	[TestMethod]
	[DataRow(true)]
	[DataRow(false)]
	public async Task AnOutsideChangeIsNotReplacedByItselfAndTheEndOfTheProjectAsks(bool replace)
	{
		AgentNotesSectionViewModel notes = await OpenAsync();

		notes.Document.Text = "Mine.";
		File.WriteAllText(_file, "From the agent.");
		_dispatcher.RunPending();

		Assert.IsTrue(notes.Document.HasOutsideChange);
		Assert.AreEqual("From the agent.", File.ReadAllText(_file));
		Assert.AreEqual(0, _harness.Parts.Prompts.Confirmations.Count, "The box asks while the page is open.");
		Assert.AreEqual(0, _dispatcher.Pending);

		_harness.Parts.Prompts.ConfirmAnswer = replace;

		Assert.IsTrue(await _harness.Parts.Shell.CloseSessionAsync(_harness.Session));
		Assert.AreEqual(1, _harness.Parts.Prompts.Confirmations.Count);
		StringAssert.StartsWith(_harness.Parts.Prompts.Confirmations[0], "TombIDE.Shell.Game.Notes.OutsideChange(");
		Assert.AreEqual(replace ? "Mine." : "From the agent.", File.ReadAllText(_file));
	}

	[TestMethod]
	public async Task TheChoiceInTheBoxIsWrittenAsAChangeIs()
	{
		AgentNotesSectionViewModel notes = await OpenAsync();

		notes.Document.Text = "Mine.";
		File.WriteAllText(_file, "From the agent.");
		notes.Document.Refresh();
		notes.Document.KeepText();
		_dispatcher.RunPending();

		Assert.AreEqual("Mine.", File.ReadAllText(_file));
	}

	[TestMethod]
	public async Task NotesThatCannotBeWrittenAreToldAndStayInTheBox()
	{
		AgentNotesSectionViewModel notes = await OpenAsync();

		File.WriteAllText(_file, "Old.");
		notes.Refresh();
		File.SetAttributes(_file, FileAttributes.ReadOnly);

		notes.Document.Text = "New.";
		_dispatcher.RunPending();

		Assert.AreEqual("TombIDE.Shell.Game.Notes.SaveFailed", notes.Notice?.Message);
		Assert.AreEqual("New.", notes.Document.Text);

		File.SetAttributes(_file, FileAttributes.Normal);
		await notes.FlushAsync();

		Assert.IsNull(notes.Notice);
		Assert.AreEqual("New.", File.ReadAllText(_file));
	}

	[TestMethod]
	public async Task ThePageThatIsShownAgainReadsTheNotes()
	{
		AgentNotesSectionViewModel notes = await OpenAsync();

		File.WriteAllText(_file, "From the agent.");
		await _harness.Page.RefreshAsync();

		Assert.AreEqual("From the agent.", notes.Document.Text);
	}
}
