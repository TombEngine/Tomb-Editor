using TombIDE.Presentation.Shell.Navigation;

namespace TombIDE.Core.Tests.Shell;

/// <summary>
/// The history of a session (the list under Back and Forward, plan step 4.2b): going somewhere drops what lay forward, and the history keeps 50 entries.
/// </summary>
[TestClass]
public class SessionNavigationTests
{
	private static NavigationEntry Page(string id, string? argument = null)
		=> new(id, argument);

	[TestMethod]
	public void ANewHistoryIsAtNoPlace()
	{
		var navigation = new SessionNavigation();

		Assert.IsNull(navigation.Current);
		Assert.IsFalse(navigation.CanGoBack);
		Assert.IsFalse(navigation.CanGoForward);
		Assert.IsNull(navigation.GoBack());
		Assert.IsNull(navigation.GoForward());
	}

	[TestMethod]
	public void BackAndForwardWalkTheEntries()
	{
		var navigation = new SessionNavigation();

		navigation.NavigateTo(Page("a"));
		navigation.NavigateTo(Page("b"));
		navigation.NavigateTo(Page("c"));

		Assert.AreEqual(Page("c"), navigation.Current);
		Assert.AreEqual(Page("b"), navigation.GoBack());
		Assert.AreEqual(Page("a"), navigation.GoBack());
		Assert.IsFalse(navigation.CanGoBack);
		Assert.IsTrue(navigation.CanGoForward);
		Assert.AreEqual(Page("b"), navigation.GoForward());
		Assert.AreEqual(Page("c"), navigation.GoForward());
		Assert.IsNull(navigation.GoForward());
	}

	[TestMethod]
	public void GoingSomewhereNewTruncatesWhatLayForward()
	{
		var navigation = new SessionNavigation();

		navigation.NavigateTo(Page("a"));
		navigation.NavigateTo(Page("b"));
		navigation.NavigateTo(Page("c"));
		_ = navigation.GoBack();
		_ = navigation.GoBack();

		navigation.NavigateTo(Page("d"));

		CollectionAssert.AreEqual(new[] { Page("a"), Page("d") }, navigation.Entries.ToArray());
		Assert.IsFalse(navigation.CanGoForward);
	}

	[TestMethod]
	public void GoingToThePlaceThatTheSessionIsAtChangesNothing()
	{
		var navigation = new SessionNavigation();
		int raised = 0;

		navigation.NavigateTo(Page("a", "x"));
		navigation.Changed += (_, _) => raised++;

		navigation.NavigateTo(Page("a", "x"));

		Assert.AreEqual(1, navigation.Entries.Count);
		Assert.AreEqual(0, raised);

		navigation.NavigateTo(Page("a", "y"));

		Assert.AreEqual(2, navigation.Entries.Count, "The same page with another argument is another place.");
		Assert.AreEqual(1, raised);
	}

	[TestMethod]
	public void TheHistoryKeepsFiftyEntriesAndForgetsTheOldest()
	{
		var navigation = new SessionNavigation();

		for (int index = 0; index < SessionNavigation.Capacity + 10; index++)
			navigation.NavigateTo(Page("page", index.ToString()));

		Assert.AreEqual(SessionNavigation.Capacity, navigation.Entries.Count);
		Assert.AreEqual("10", navigation.Entries[0].Argument);
		Assert.AreEqual((SessionNavigation.Capacity + 9).ToString(), navigation.Current?.Argument);
		Assert.AreEqual(SessionNavigation.Capacity - 1, navigation.Position);
	}

	[TestMethod]
	public void EveryMoveRaisesChanged()
	{
		var navigation = new SessionNavigation();
		int raised = 0;

		navigation.Changed += (_, _) => raised++;

		navigation.NavigateTo(Page("a"));
		navigation.NavigateTo(Page("b"));
		_ = navigation.GoBack();
		_ = navigation.GoForward();
		_ = navigation.GoForward();

		Assert.AreEqual(4, raised, "A move that goes nowhere raises nothing.");
	}

	private static NavigationEntry At(string document, int line, string page = "script")
		=> new(page, null, new NavigationLocation(document, line));

	[TestMethod]
	public void PlacesInOneDocumentWithinTenLinesMergeIntoOneEntry()
	{
		var navigation = new SessionNavigation();

		navigation.NavigateTo(Page("levels"));
		navigation.NavigateTo(At("Gameflow.lua", 42));
		navigation.NavigateTo(At("Gameflow.lua", 50));
		navigation.NavigateTo(At("GAMEFLOW.lua", 52));

		Assert.AreEqual(2, navigation.Entries.Count, "The three places are one stay in Gameflow.lua.");
		Assert.AreEqual(At("GAMEFLOW.lua", 52), navigation.Current, "The entry holds the latest place.");

		navigation.NavigateTo(At("Gameflow.lua", 52 + SessionNavigation.MergeDistance + 1));

		Assert.AreEqual(3, navigation.Entries.Count, "More than ten lines away is a new entry.");
	}

	[TestMethod]
	public void ARecordedPlaceNearTheCurrentOneRefinesItAndKeepsWhatLiesForward()
	{
		var navigation = new SessionNavigation();

		navigation.NavigateTo(At("a.lua", 10));
		navigation.NavigateTo(At("a.lua", 200));
		_ = navigation.GoBack();

		navigation.RecordPlace(At("a.lua", 12));

		Assert.AreEqual(2, navigation.Entries.Count);
		Assert.AreEqual(At("a.lua", 12), navigation.Current);
		Assert.IsTrue(navigation.CanGoForward, "The user stayed where the history is; nothing was left behind.");
	}

	[TestMethod]
	public void ARecordedPlaceFarFromTheCurrentOneIsAMoveThatDropsWhatLiesForward()
	{
		var navigation = new SessionNavigation();

		navigation.NavigateTo(At("a.lua", 10));
		navigation.NavigateTo(At("a.lua", 200));
		_ = navigation.GoBack();

		navigation.RecordPlace(At("a.lua", 11 + SessionNavigation.MergeDistance));

		Assert.AreEqual(2, navigation.Entries.Count);
		Assert.AreEqual(At("a.lua", 21), navigation.Current);
		Assert.IsFalse(navigation.CanGoForward);
		Assert.AreEqual(At("a.lua", 10), navigation.GoBack());
	}

	[TestMethod]
	public void ThePlaceOfAScriptEntryThatHasNoneYetIsAttachedToIt()
	{
		var navigation = new SessionNavigation();

		navigation.NavigateTo(Page("levels"));
		navigation.NavigateTo(Page("script"));

		navigation.RecordPlace(At("a.lua", 30));

		CollectionAssert.AreEqual(new[] { Page("levels"), At("a.lua", 30) }, navigation.Entries.ToArray(), "The Script page and the first place in it are one entry.");
	}

	[TestMethod]
	public void APlaceInAnotherDocumentOrOnAnotherPageIsAMove()
	{
		var navigation = new SessionNavigation();

		navigation.NavigateTo(At("a.lua", 10));
		navigation.RecordPlace(At("b.lua", 10));
		navigation.RecordPlace(At("b.lua", 11, "other"));

		Assert.AreEqual(3, navigation.Entries.Count);
	}

	[TestMethod]
	public void RefiningTheCurrentEntryChangesItsPlaceAndNothingElse()
	{
		var navigation = new SessionNavigation();
		int raised = 0;

		navigation.NavigateTo(At("a.lua", 10));
		navigation.NavigateTo(At("a.lua", 200));
		_ = navigation.GoBack();

		navigation.Changed += (_, _) => raised++;

		var token = new object();

		navigation.Refine(new NavigationEntry("script", null, new NavigationLocation("a.lua", 45, token)));

		Assert.AreEqual(2, navigation.Entries.Count);
		Assert.AreEqual(0, navigation.Position);
		Assert.AreEqual(45, navigation.Current?.Location?.Line);
		Assert.AreSame(token, navigation.Current?.Location?.Token);
		Assert.IsTrue(navigation.CanGoForward);
		Assert.AreEqual(1, raised);

		navigation.Refine(Page("elsewhere"));

		Assert.AreEqual(1, raised, "An entry for another page is not a refinement of this one.");
	}

	[TestMethod]
	public void TenLinesAreStillTheSamePlaceAndElevenAreNot()
	{
		var navigation = new SessionNavigation();

		navigation.NavigateTo(At("a.lua", 100));
		navigation.NavigateTo(At("a.lua", 110));

		Assert.AreEqual(1, navigation.Entries.Count, "Ten lines apart is one place.");

		navigation.NavigateTo(At("a.lua", 121));

		Assert.AreEqual(2, navigation.Entries.Count, "Eleven lines from the latest place is another entry.");
	}

	[TestMethod]
	public void AnotherDocumentOrAnotherPageIsAnotherEntry()
	{
		var navigation = new SessionNavigation();

		navigation.NavigateTo(At("a.lua", 10));
		navigation.NavigateTo(At("b.lua", 10));
		navigation.NavigateTo(At("b.lua", 12, "other"));

		Assert.AreEqual(3, navigation.Entries.Count);
	}

	[TestMethod]
	public void AMergedPlaceStillDropsWhatLayForward()
	{
		var navigation = new SessionNavigation();

		navigation.NavigateTo(At("a.lua", 10));
		navigation.NavigateTo(At("a.lua", 200));
		_ = navigation.GoBack();

		navigation.NavigateTo(At("a.lua", 12));

		Assert.AreEqual(1, navigation.Entries.Count);
		Assert.IsFalse(navigation.CanGoForward, "A new jump after going Back clears Forward.");
	}

	[TestMethod]
	public void AnEntryThatCannotBeShownIsSkippedAndForgotten()
	{
		var navigation = new SessionNavigation();

		navigation.NavigateTo(Page("a"));
		navigation.NavigateTo(Page("gone"));
		navigation.NavigateTo(Page("also-gone"));
		navigation.NavigateTo(Page("d"));

		Assert.AreEqual(Page("a"), navigation.GoBack(static entry => !entry.PageId.EndsWith("gone", StringComparison.Ordinal)));
		CollectionAssert.AreEqual(new[] { Page("a"), Page("d") }, navigation.Entries.ToArray(), "What Back skipped left the history.");
		Assert.AreEqual(0, navigation.Position);
		Assert.AreEqual(Page("d"), navigation.GoForward());
	}

	[TestMethod]
	public void WhenNothingBeforeCanBeShownBackStaysWhereItIs()
	{
		var navigation = new SessionNavigation();

		navigation.NavigateTo(Page("gone"));
		navigation.NavigateTo(Page("b"));

		Assert.IsNull(navigation.GoBack(static _ => false));
		Assert.AreEqual(Page("b"), navigation.Current);
		Assert.AreEqual(2, navigation.Entries.Count);
	}

	[TestMethod]
	public void ForwardSkipsWhatCannotBeShownToo()
	{
		var navigation = new SessionNavigation();

		navigation.NavigateTo(Page("a"));
		navigation.NavigateTo(Page("gone"));
		navigation.NavigateTo(Page("c"));
		_ = navigation.GoBack();
		_ = navigation.GoBack();

		Assert.AreEqual(Page("c"), navigation.GoForward(static entry => entry.PageId != "gone"));
		CollectionAssert.AreEqual(new[] { Page("a"), Page("c") }, navigation.Entries.ToArray());
	}

	[TestMethod]
	public void ThePlacesThatBackAndForwardGoToCanBeReadWithoutGoing()
	{
		var navigation = new SessionNavigation();

		Assert.IsNull(navigation.PeekBack());
		Assert.IsNull(navigation.PeekForward());

		navigation.NavigateTo(Page("a"));
		navigation.NavigateTo(Page("b"));
		navigation.NavigateTo(Page("c"));
		_ = navigation.GoBack();

		Assert.AreEqual(Page("a"), navigation.PeekBack());
		Assert.AreEqual(Page("c"), navigation.PeekForward());
		Assert.AreEqual(Page("b"), navigation.Current);
	}
}
