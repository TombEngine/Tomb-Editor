using TombIDE.Presentation.Shell;
using TombIDE.Presentation.Shell.Navigation;
using TombIDE.Presentation.Shell.Pages;
using EngineIds = TombIDE.Fixtures.EngineIds;

namespace TombIDE.Core.Tests.Shell;

/// <summary>
/// The one navigation history of a session (the Back and Forward of the title bar): the Scripting Studio reports the places where the user is, the shell records them next to the page
/// changes, and Back and Forward ask the studio to show a place again. The studio is a recording fake; its anchors are tested with the studio.
/// </summary>
[TestClass]
public class StudioHistoryTests
{
	private ShellParts _parts = null!;
	private string _folder = null!;

	[TestInitialize]
	public void Create()
	{
		_parts = new ShellParts([new EmptySessionPageFactory(), new TestPageFactory(ShellPageIds.Script), new TestPageFactory(ShellPageIds.Plugins)]);
		_folder = Path.Combine(_parts.Workspace.Root, "scripts");

		_ = Directory.CreateDirectory(_folder);
	}

	[TestCleanup]
	public void Delete()
		=> _parts.Dispose();

	private string FileNamed(string name)
	{
		string path = Path.Combine(_folder, name);

		File.WriteAllText(path, "text");

		return path;
	}

	private async Task<(ProjectSessionViewModel Session, FakeStudio Studio)> OpenAsync()
	{
		ProjectSessionViewModel session = await _parts.OpenAsync("Verdant Temple", EngineIds.Ten);

		return (session, _parts.Studios.Studios["Verdant Temple"]);
	}

	private static NavigationLocation At(string document, int line, object? token = null)
		=> new(document, line, token);

	[TestMethod]
	public async Task APlaceThatTheStudioReportsWhileTheScriptPageIsInFrontJoinsTheHistory()
	{
		(ProjectSessionViewModel session, FakeStudio studio) = await OpenAsync();
		string file = FileNamed("Gameflow.lua");

		_ = session.NavigateTo(ShellPageIds.Script);

		studio.ReportPlace(At(file, 42));

		Assert.AreEqual(2, session.Navigation.Entries.Count, "The Script page and the first place in it are one entry.");
		Assert.AreEqual(new NavigationEntry(ShellPageIds.Script, null, At(file, 42)), session.Navigation.Current);
	}

	[TestMethod]
	public async Task APlaceThatTheStudioReportsWhileAnotherPageIsInFrontIsNotAMoveOfTheUser()
	{
		(ProjectSessionViewModel session, FakeStudio studio) = await OpenAsync();
		string file = FileNamed("Gameflow.lua");

		_ = session.NavigateTo(ShellPageIds.Plugins);

		studio.ReportPlace(At(file, 42));

		Assert.AreEqual(2, session.Navigation.Entries.Count);
		Assert.AreEqual(ShellPageIds.Plugins, session.Navigation.Current?.PageId);
		Assert.IsNull(session.Navigation.Current?.Location);
	}

	[TestMethod]
	public async Task PlacesWithinTenLinesAreOneEntryAndAJumpOfMoreIsAnother()
	{
		(ProjectSessionViewModel session, FakeStudio studio) = await OpenAsync();
		string file = FileNamed("Gameflow.lua");

		_ = session.NavigateTo(ShellPageIds.Script);

		studio.ReportPlace(At(file, 42));
		studio.ReportPlace(At(file, 50));
		studio.ReportPlace(At(file, 52));

		Assert.AreEqual(2, session.Navigation.Entries.Count);
		Assert.AreEqual(52, session.Navigation.Current?.Location?.Line);

		studio.ReportPlace(At(file, 300));

		Assert.AreEqual(3, session.Navigation.Entries.Count, "A jump of more than ten lines is a move.");
	}

	[TestMethod]
	public async Task BackAndForwardWalkPagesAndPlacesAndTheStudioShowsEachPlaceItReturnsTo()
	{
		(ProjectSessionViewModel session, FakeStudio studio) = await OpenAsync();
		string first = FileNamed("Gameflow.lua");
		string second = FileNamed("Script.txt");

		_ = session.NavigateTo(ShellPageIds.Script);

		studio.ReportPlace(At(first, 10));
		studio.ReportPlace(At(second, 5));

		_ = session.NavigateTo(ShellPageIds.Plugins);

		Assert.IsTrue(session.GoBack());
		Assert.AreEqual(ShellPageIds.Script, session.Navigation.Current?.PageId);
		Assert.AreEqual(At(second, 5), studio.ShownPlaces[^1]);

		Assert.IsTrue(session.GoBack());
		Assert.AreEqual(At(first, 10), studio.ShownPlaces[^1], "A tab switch back is a place in another document.");

		Assert.IsTrue(session.GoBack());
		Assert.AreEqual(2, studio.ShownPlaces.Count, "The entry of the first page has no place, so the studio was not asked.");
		Assert.IsFalse(session.GoBack());

		Assert.IsTrue(session.GoForward());
		Assert.IsTrue(session.GoForward());
		Assert.AreEqual(At(second, 5), studio.ShownPlaces[^1]);
		Assert.IsTrue(session.GoForward());
		Assert.AreEqual(ShellPageIds.Plugins, session.Navigation.Current?.PageId);
		Assert.IsFalse(session.GoForward());
	}

	[TestMethod]
	public async Task TheLineThatTheStudioShowsReplacesTheLineOfTheEntryWithoutAMove()
	{
		(ProjectSessionViewModel session, FakeStudio studio) = await OpenAsync();
		string file = FileNamed("Gameflow.lua");
		var anchor = new object();

		_ = session.NavigateTo(ShellPageIds.Script);

		studio.ReportPlace(At(file, 20, anchor));

		_ = session.NavigateTo(ShellPageIds.Plugins);

		// 30 lines were added above the place while the user was away: the anchor follows the text.
		studio.ResolvePlace = place => place with { Line = place.Line + 30 };

		Assert.IsTrue(session.GoBack());
		Assert.AreEqual(At(file, 20, anchor), studio.ShownPlaces[^1], "The studio is given the token, which finds the place again.");
		Assert.AreEqual(50, session.Navigation.Current?.Location?.Line, "The entry holds the line where the place is now.");
		Assert.AreSame(anchor, session.Navigation.Current?.Location?.Token);
		Assert.IsTrue(session.Navigation.CanGoForward, "Showing a place is not a move.");
	}

	[TestMethod]
	public async Task ThePlaceThatTheCaretReportsAfterBackIsTheEntryItselfAndKeepsForward()
	{
		(ProjectSessionViewModel session, FakeStudio studio) = await OpenAsync();
		string file = FileNamed("Gameflow.lua");

		_ = session.NavigateTo(ShellPageIds.Script);

		studio.ReportPlace(At(file, 20));
		studio.ReportPlace(At(file, 400));

		Assert.IsTrue(session.GoBack());

		// The studio shows the place; the caret that lands there is a report of the place that the user is at.
		studio.ReportPlace(At(file, 22));

		Assert.AreEqual(22, session.Navigation.Current?.Location?.Line);
		Assert.IsTrue(session.Navigation.CanGoForward, "The caret that arrived is not a new move, so Forward still leads to the later place.");
	}

	[TestMethod]
	public async Task AnEntryWhoseFileIsGoneIsSkippedAndForgotten()
	{
		(ProjectSessionViewModel session, FakeStudio studio) = await OpenAsync();
		string kept = FileNamed("Gameflow.lua");
		string deleted = FileNamed("Old.lua");

		_ = session.NavigateTo(ShellPageIds.Script);

		studio.ReportPlace(At(kept, 10));
		studio.ReportPlace(At(deleted, 10));

		_ = session.NavigateTo(ShellPageIds.Plugins);

		File.Delete(deleted);

		Assert.IsTrue(session.GoBack());
		Assert.AreEqual(At(kept, 10), session.Navigation.Current?.Location, "The place in the deleted file is passed over.");
		Assert.AreEqual(At(kept, 10), studio.ShownPlaces[^1]);
		Assert.IsFalse(session.Navigation.Entries.Any(entry => entry.Location?.Document == deleted));
	}

	[TestMethod]
	public async Task APlaceThatCannotBeShownLeavesTheHistoryAsItIs()
	{
		(ProjectSessionViewModel session, FakeStudio studio) = await OpenAsync();
		string file = FileNamed("Gameflow.lua");

		_ = session.NavigateTo(ShellPageIds.Script);

		studio.ReportPlace(At(file, 10));

		_ = session.NavigateTo(ShellPageIds.Plugins);

		studio.ResolvePlace = static _ => null;

		Assert.IsTrue(session.GoBack());
		Assert.AreEqual(At(file, 10), session.Navigation.Current?.Location);
	}

	[TestMethod]
	public async Task GoingToThePageThatIsInFrontAddsNoEntryEvenWhenItsEntryHoldsAPlace()
	{
		(ProjectSessionViewModel session, FakeStudio studio) = await OpenAsync();

		_ = session.NavigateTo(ShellPageIds.Script);

		studio.ReportPlace(At(FileNamed("Gameflow.lua"), 10));

		int entries = session.Navigation.Entries.Count;

		Assert.IsTrue(session.NavigateTo(ShellPageIds.Script));
		Assert.AreEqual(entries, session.Navigation.Entries.Count);
	}

	[TestMethod]
	public async Task AStudioThatIsMadeAgainReportsToTheSameHistory()
	{
		(ProjectSessionViewModel session, FakeStudio first) = await OpenAsync();
		string file = FileNamed("Gameflow.lua");

		_ = session.NavigateTo(ShellPageIds.Script);

		first.ReportPlace(At(file, 10));

		_ = await session.RunWithStudioRestartAsync(() => Task.CompletedTask);

		FakeStudio second = _parts.Studios.Created[^1];

		Assert.AreNotSame(first, second);

		first.ReportPlace(At(file, 500));

		Assert.AreEqual(10, session.Navigation.Current?.Location?.Line, "The studio that stopped is not listened to any more.");

		second.ReportPlace(At(file, 500));

		Assert.AreEqual(500, session.Navigation.Current?.Location?.Line);
	}
}
