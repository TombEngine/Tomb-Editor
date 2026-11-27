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
}
