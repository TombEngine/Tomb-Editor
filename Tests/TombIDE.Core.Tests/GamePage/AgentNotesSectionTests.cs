using TombIDE.Core.Launching;
using TombIDE.Core.Tests.Shell;
using TombIDE.Presentation.Game;
using TombIDE.Presentation.Shell.Pages;
using EngineIds = TombIDE.Fixtures.EngineIds;

namespace TombIDE.Core.Tests.GamePage;

/// <summary>
/// The notes for agents on the Game page: when the file beside the project file is written, and the question when something else changed it.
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

	// The user wrote one text and something else another one, and the box asks which of them stays.
	private async Task<AgentNotesSectionViewModel> OpenWithTwoTextsAsync(string engine = EngineIds.Trng)
	{
		AgentNotesSectionViewModel notes = await OpenAsync(engine);

		notes.Document.Text = "Mine.";
		File.WriteAllText(_file, "From the agent.");
		_dispatcher.RunPending();

		Assert.IsTrue(notes.Document.HasOutsideChange);

		return notes;
	}

	private void AssertBothTexts(AgentNotesSectionViewModel notes)
	{
		Assert.AreEqual("Mine.", notes.Document.Text);
		Assert.IsTrue(notes.Document.HasOutsideChange, "The box still asks.");
		Assert.AreEqual("From the agent.", File.ReadAllText(_file));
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
		AgentNotesSectionViewModel notes = await OpenWithTwoTextsAsync();

		Assert.AreEqual("From the agent.", File.ReadAllText(_file));
		Assert.AreEqual(0, _harness.Parts.Prompts.Choices.Count, "The box asks while the page is open.");
		Assert.AreEqual(0, _dispatcher.Pending);

		_harness.Parts.Prompts.ChoiceAnswer = replace;

		Assert.IsTrue(await _harness.Parts.Shell.CloseSessionAsync(_harness.Session));
		Assert.AreEqual(1, _harness.Parts.Prompts.Choices.Count);
		StringAssert.StartsWith(_harness.Parts.Prompts.Choices[0], "TombIDE.Shell.Game.Notes.OutsideChange(");
		Assert.AreEqual(replace ? "Mine." : "From the agent.", File.ReadAllText(_file));
		Assert.IsFalse(notes.HasPendingSave);
	}

	[TestMethod]
	public async Task EscapeWhenThePageIsLeftGoesBackToTheNotesWithBothTexts()
	{
		AgentNotesSectionViewModel notes = await OpenWithTwoTextsAsync();

		Assert.IsTrue(_harness.Session.NavigateTo(ShellPageIds.Levels));

		Assert.AreEqual(1, _harness.Parts.Prompts.Choices.Count);
		Assert.AreSame(_harness.Page, _harness.Session.CurrentPage);
		Assert.AreEqual(GameSectionIds.Notes, _harness.Page.ScrollRequest?.SectionId);
		AssertBothTexts(notes);

		_harness.Parts.Prompts.ChoiceAnswer = true;

		Assert.IsTrue(_harness.Session.NavigateTo(ShellPageIds.Levels));
		Assert.AreNotSame(_harness.Page, _harness.Session.CurrentPage);
		Assert.AreEqual("Mine.", File.ReadAllText(_file));
	}

	[TestMethod]
	[DataRow(false)]
	[DataRow(true)]
	public async Task EscapeWhenTheProjectOrTheProgramClosesKeepsTheProjectOpenWithBothTexts(bool wholeProgram)
	{
		AgentNotesSectionViewModel notes = await OpenWithTwoTextsAsync();

		Assert.IsTrue(_harness.Parts.Shell.HasUnsavedWork(), "The end of the Windows session asks too.");

		Assert.IsFalse(wholeProgram ? await _harness.Parts.Shell.CloseAllAsync() : await _harness.Parts.Shell.CloseSessionAsync(_harness.Session));

		Assert.AreEqual(1, _harness.Parts.Prompts.Choices.Count);
		CollectionAssert.AreEqual(new[] { _harness.Session }, _harness.Parts.Shell.Sessions.ToArray());
		Assert.AreSame(_harness.Page, _harness.Session.CurrentPage);
		AssertBothTexts(notes);
	}

	[TestMethod]
	public async Task TheNotesAndTheStudioDoNotAskAtTheSameTime()
	{
		AgentNotesSectionViewModel notes = await OpenWithTwoTextsAsync();
		FakeStudio studio = _harness.Parts.Studios.Studios.Values.Single();
		int studioAsked = 0;

		studio.HasUnsavedWork = true;
		studio.WhenAsked = () => studioAsked++;

		Assert.IsFalse(await _harness.Parts.Shell.CloseSessionAsync(_harness.Session));
		Assert.AreEqual(0, studioAsked, "The user went back to the notes.");
		AssertBothTexts(notes);

		_harness.Parts.Prompts.ChoiceAnswer = true;
		studio.WhenAsked = () =>
		{
			studioAsked++;

			Assert.AreEqual(2, _harness.Parts.Prompts.Choices.Count, "The notes asked first, and once for each close.");
			Assert.IsFalse(notes.HasPendingSave);
		};

		Assert.IsTrue(await _harness.Parts.Shell.CloseSessionAsync(_harness.Session));
		Assert.AreEqual(1, studioAsked);
		Assert.AreEqual(2, _harness.Parts.Prompts.Choices.Count);
	}

	[TestMethod]
	[DataRow(false)]
	[DataRow(true)]
	public async Task RenamingTheProjectTakesBothTextsAlong(bool studioHasUnsavedWork)
	{
		AgentNotesSectionViewModel notes = await OpenWithTwoTextsAsync();
		string oldRoot = _harness.Session.Root;

		_harness.Parts.Studios.Studios.Values.Single().HasUnsavedWork = studioHasUnsavedWork;
		_harness.Parts.Dialogs.RenameAnswer = static dialog =>
		{
			dialog.Name = "Sunken Vault";

			return true;
		};

		bool renamed = await _harness.Parts.Shell.RenameProjectAsync(_harness.Session.ProjectFile);

		// The question of the studio takes the user away from the page, so the notes ask before it, and Escape there cancels the rename.
		Assert.AreEqual(!studioHasUnsavedWork, renamed);
		Assert.AreEqual(studioHasUnsavedWork ? 1 : 0, _harness.Parts.Prompts.Choices.Count);
		Assert.AreEqual(studioHasUnsavedWork, string.Equals(oldRoot, _harness.Session.Root, StringComparison.Ordinal));
		Assert.AreSame(_harness.Page, _harness.Session.CurrentPage);

		_file = Path.Combine(_harness.Session.Root, "AGENTS.md");

		AssertBothTexts(notes);
	}

	[TestMethod]
	public async Task LaunchGameLeavesTheChoiceToTheBox()
	{
		AgentNotesSectionViewModel notes = await OpenWithTwoTextsAsync(EngineIds.Ten);

		Assert.AreEqual(GameLaunchStatus.Ready, (await _harness.Session.Actions.LaunchGameAsync()).Status);
		Assert.AreEqual(0, _harness.Parts.Prompts.Choices.Count, "The game does not read the notes.");
		AssertBothTexts(notes);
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

		// The text is only in the box: the project stays open, unless the user says that the text may go.
		_harness.Parts.Prompts.ConfirmAnswer = false;

		Assert.IsFalse(await _harness.Parts.Shell.CloseSessionAsync(_harness.Session));
		Assert.AreEqual(1, _harness.Parts.Prompts.Confirmations.Count);
		StringAssert.StartsWith(_harness.Parts.Prompts.Confirmations[0], "TombIDE.Shell.Game.Notes.NotSavedClose(");
		Assert.AreEqual("New.", notes.Document.Text);

		Assert.IsTrue(_harness.Session.NavigateTo(ShellPageIds.Levels), "The box keeps the text while the project is open, so another page asks nothing.");
		Assert.AreEqual(1, _harness.Parts.Prompts.Confirmations.Count);
		Assert.AreEqual("New.", notes.Document.Text);

		File.SetAttributes(_file, FileAttributes.Normal);
		notes.SaveNow();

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
