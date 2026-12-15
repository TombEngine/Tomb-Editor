using TombIDE.ScriptingStudio.Features.Results;

namespace TombIDE.ScriptingStudio.Tests.Features;

/// <summary>
/// The grouped result list of Find in Files and References (owner feedback 18): the rows of the groups, opening and closing, the next and previous result with its wrap-around,
/// the keys of the list as commands, removing a result, and the text of a row with the match marked.
/// </summary>
[TestClass]
public class ResultListModelTests
{
	private static ResultNode Match(string file, int line, string text, int start = 0, int length = 3)
		=> new($"{file}:{line}", $"{line}: {text}", [])
		{
			MatchText = ResultMatchText.Create(line, text, start, length),
			Payload = (file, line)
		};

	private static ResultNode File(string name, params ResultNode[] matches)
		=> new("file:" + name, name, matches) { Badge = matches.Length.ToString() };

	private static ResultListModel CreateModel(out List<ResultNode> activated)
	{
		var model = new ResultListModel();
		var seen = new List<ResultNode>();

		model.Activated += (_, e) => seen.AddRange(e.Nodes);
		model.SetRoots(
		[
			File("A.txt", Match("A.txt", 1, "one needle"), Match("A.txt", 5, "two needle")),
			File("B.txt", Match("B.txt", 2, "needle here")),
			File("C.txt", Match("C.txt", 3, "needle there"), Match("C.txt", 4, "needle again"))
		]);

		activated = seen;

		return model;
	}

	[TestMethod]
	public void TheRows_AreAHeaderForEachFile_AndAMatchRowBelowIt_AndTheCountsArePlain()
	{
		ResultListModel model = CreateModel(out _);

		CollectionAssert.AreEqual(
			new[] { "A.txt", "1: one needle", "5: two needle", "B.txt", "2: needle here", "C.txt", "3: needle there", "4: needle again" },
			model.GetVisibleLabels().ToArray());
		Assert.AreEqual(3, model.GroupCount);
		Assert.AreEqual(5, model.MatchCount);
		Assert.IsTrue(model.HasResults);
		Assert.IsTrue(model.Rows[0].IsGroup);
		Assert.IsFalse(model.Rows[1].IsGroup);
		Assert.AreEqual(2, ((ResultGroupRow)model.Rows[0]).Count);
	}

	[TestMethod]
	public void AppendedFiles_JoinTheRowsInPlace_AndKeepTheSelectionTheClosedGroupsAndTheCounts()
	{
		ResultListModel model = CreateModel(out _);
		ResultRow headerOfA = model.Rows[0];
		ResultRow matchOfB = model.Rows.Single(static row => row.Key == "B.txt:2");

		model.Select(matchOfB);
		model.SetExpanded((ResultGroupRow)model.Rows[3], expanded: false);

		int resets = 0;
		var added = new List<System.Collections.Specialized.NotifyCollectionChangedAction>();

		model.Rows.CollectionChanged += (_, e) =>
		{
			if (e.Action == System.Collections.Specialized.NotifyCollectionChangedAction.Reset)
				resets++;
			else
				added.Add(e.Action);
		};

		model.AppendRoots([File("D.txt", Match("D.txt", 8, "needle d")), File("E.txt", Match("E.txt", 9, "needle e"), Match("E.txt", 10, "needle f"))]);

		CollectionAssert.AreEqual(
			new[] { "A.txt", "1: one needle", "5: two needle", "B.txt", "C.txt", "3: needle there", "4: needle again", "D.txt", "8: needle d", "E.txt", "9: needle e", "10: needle f" },
			model.GetVisibleLabels().ToArray());
		Assert.AreEqual(0, resets, "No row was reset.");
		Assert.IsTrue(added.All(static action => action == System.Collections.Specialized.NotifyCollectionChangedAction.Add), "The rows were added one by one.");
		Assert.AreSame(headerOfA, model.Rows[0], "The rows that were there are the same rows.");
		Assert.AreEqual(5, model.GroupCount);
		Assert.AreEqual(8, model.MatchCount);
		Assert.IsNotNull(model.Find("E.txt:10"), "The index knows the new matches.");
		Assert.AreEqual("file:B.txt", model.SelectedRow?.Key, "The group that took the selection when it closed keeps it.");

		model.ExpandAll();

		Assert.AreEqual(13, model.Rows.Count, "Five headers and eight matches once every group is open.");
	}

	[TestMethod]
	public void AppendingAFileWithAKeyThatIsThere_RebuildsTheList_InsteadOfAppendingInPlace()
	{
		ResultListModel model = CreateModel(out _);

		int resets = 0;

		model.Rows.CollectionChanged += (_, e) =>
		{
			if (e.Action == System.Collections.Specialized.NotifyCollectionChangedAction.Reset)
				resets++;
		};

		ResultNode newerB = File("B.txt", Match("B.txt", 2, "needle here"));

		model.AppendRoots([File("D.txt", Match("D.txt", 8, "needle d")), newerB]);

		Assert.AreEqual(1, resets, "The list was rebuilt once instead of appended.");
		Assert.AreEqual(4, model.GroupCount, "A file with a key that the list had replaces it: the key is in the list once.");
		Assert.AreEqual(1, model.Roots.Count(static root => root.Key == "file:B.txt"));
		Assert.AreSame(newerB, model.Find("file:B.txt"), "The index holds the new file.");
		Assert.AreEqual(6, model.MatchCount, "A (2), C (2), D (1) and B (1).");
	}

	[TestMethod]
	public void AMatchRow_TrimsTheLeadingWhiteSpace_AndMarksTheMatch()
	{
		var text = ResultMatchText.Create(7, "\t   local x = needle + 1", start: 14, length: 6);

		Assert.AreEqual("local x = needle + 1", text.Text);
		Assert.AreEqual("local x = ", text.Before);
		Assert.AreEqual("needle", text.Match);
		Assert.AreEqual(" + 1", text.After);
		Assert.AreEqual(7, text.Line);
	}

	[TestMethod]
	public void ALongLine_IsCutAroundTheMatch_WithAMarkWhereItWasCut()
	{
		string line = new string('a', 300) + "needle" + new string('b', 300);
		var text = ResultMatchText.Create(1, line, start: 300, length: 6);

		Assert.IsTrue(text.Text.Length <= ResultMatchText.MaxTextLength + 6);
		Assert.AreEqual("needle", text.Match);
		StringAssert.StartsWith(text.Text, "...");
		StringAssert.EndsWith(text.Text, "...");
	}

	[TestMethod]
	public void CollapseAll_ShowsOnlyTheFiles_ExpandAll_ShowsEverything_AndTheSelectionStaysOnTheFile()
	{
		ResultListModel model = CreateModel(out _);

		model.Select(model.Rows[2]);
		model.CollapseAllCommand.Execute(null);

		CollectionAssert.AreEqual(new[] { "A.txt", "B.txt", "C.txt" }, model.GetVisibleLabels().ToArray());
		Assert.AreEqual("file:A.txt", model.SelectedRow?.Key, "The match that was selected is gone, so its file is selected.");

		model.ExpandAllCommand.Execute(null);

		Assert.AreEqual(8, model.Rows.Count);
	}

	[TestMethod]
	public void AGroup_OpensAndClosesInPlace_AndStaysClosedWhenTheResultsAreReplaced()
	{
		ResultListModel model = CreateModel(out _);
		var first = (ResultGroupRow)model.Rows[0];

		model.ToggleCommand.Execute(first);

		Assert.AreEqual(6, model.Rows.Count);
		Assert.IsFalse(first.IsExpanded);

		// A refreshed search keeps what the user closed.
		model.SetRoots([.. model.Roots]);

		Assert.AreEqual(6, model.Rows.Count);
		Assert.IsFalse(((ResultGroupRow)model.Rows[0]).IsExpanded);

		model.ToggleCommand.Execute(model.Rows[0]);

		Assert.AreEqual(8, model.Rows.Count);
	}

	[TestMethod]
	public void TheNavigator_FollowsTheLatestListThatHasResults_AndFallsBackWhenItIsCleared()
	{
		using var navigator = new ResultNavigator();
		ResultListModel first = CreateModel(out List<ResultNode> firstActivated);
		ResultListModel second = CreateModel(out List<ResultNode> secondActivated);
		int changes = 0;

		navigator.Changed += (_, _) => changes++;

		Assert.IsFalse(navigator.TakesTheResultKeys, "No list was used: the keys are the host's.");

		navigator.Use(first);
		navigator.Use(second);
		navigator.Next();

		Assert.AreEqual(0, firstActivated.Count);
		Assert.AreEqual(1, secondActivated.Count, "The latest list is walked.");

		// The latest list is cleared while the other still has results: the keys walk the other.
		second.SetRoots([]);

		Assert.IsTrue(navigator.TakesTheResultKeys);

		navigator.Next();

		Assert.AreEqual(1, firstActivated.Count);

		first.SetRoots([]);

		Assert.IsFalse(navigator.TakesTheResultKeys, "Nothing to walk: the keys go to the host again.");
		Assert.IsTrue(changes >= 4, "Using a list and clearing a list are each heard once.");
	}

	[TestMethod]
	public void ARefreshThatKeepsTheResults_DoesNotAnnounceHasResultsAgain()
	{
		ResultListModel model = CreateModel(out _);
		var heard = new List<string>();

		model.PropertyChanged += (_, e) => heard.Add(e.PropertyName ?? string.Empty);

		// A search that runs refreshes its list every few files; the commands and the keys depend on HasResults only, which did not change.
		model.SetRoots(
		[
			File("A.txt", Match("A.txt", 1, "one needle"), Match("A.txt", 5, "two needle"), Match("A.txt", 9, "three needle"))
		]);

		CollectionAssert.DoesNotContain(heard, nameof(ResultListModel.HasResults));
		CollectionAssert.Contains(heard, nameof(ResultListModel.MatchCount));

		model.SetRoots([]);

		CollectionAssert.Contains(heard, nameof(ResultListModel.HasResults), "A change of it is announced.");
	}

	[TestMethod]
	public void NextResult_WalksTheMatchesInOrder_OpensAClosedFile_GoesThere_AndWrapsAround()
	{
		ResultListModel model = CreateModel(out List<ResultNode> activated);

		model.CollapseAllCommand.Execute(null);
		model.NextResultCommand.Execute(null);

		Assert.AreEqual("A.txt:1", activated[^1].Key, "From a file row the next result is the first of that file, and the closed file opens.");
		Assert.AreEqual("A.txt:1", model.SelectedRow?.Key);

		model.NextResultCommand.Execute(null);
		model.NextResultCommand.Execute(null);

		Assert.AreEqual("B.txt:2", activated[^1].Key, "The walk goes on into the next file.");

		model.NextResultCommand.Execute(null);
		model.NextResultCommand.Execute(null);
		model.NextResultCommand.Execute(null);

		Assert.AreEqual("A.txt:1", activated[^1].Key, "After the last result the walk wraps to the first.");

		model.PreviousResultCommand.Execute(null);

		Assert.AreEqual("C.txt:4", activated[^1].Key, "Before the first result the walk wraps to the last.");
	}

	[TestMethod]
	public void TheKeys_EnterOpensAMatch_ArrowsOpenAndCloseGroups_AndMoveBetweenFileAndMatch()
	{
		ResultListModel model = CreateModel(out List<ResultNode> activated);

		model.Select(model.Rows[1]);
		model.ActivateCommand.Execute(null);

		Assert.AreEqual("A.txt:1", activated[^1].Key);

		model.CollapseOrAscendCommand.Execute(null);

		Assert.AreEqual("file:A.txt", model.SelectedRow?.Key, "Left on a match goes to its file.");

		model.CollapseOrAscendCommand.Execute(null);

		Assert.IsFalse(((ResultGroupRow)model.SelectedRow!).IsExpanded, "Left on an open file closes it.");

		model.ExpandOrDescendCommand.Execute(null);

		Assert.IsTrue(((ResultGroupRow)model.SelectedRow!).IsExpanded, "Right on a closed file opens it.");

		model.ExpandOrDescendCommand.Execute(null);

		Assert.AreEqual("A.txt:1", model.SelectedRow?.Key, "Right on an open file goes to its first match.");

		int before = activated.Count;

		model.Select(model.Rows[0]);
		model.ActivateCommand.Execute(null);

		Assert.AreEqual(before, activated.Count, "Enter on a file opens and closes it, and goes nowhere.");
		Assert.IsFalse(((ResultGroupRow)model.Rows[0]).IsExpanded);
	}

	[TestMethod]
	public void Dismiss_RemovesAResult_ThenTheFileWhenItsLastResultGoes_AndCountsWhatIsLeft()
	{
		ResultListModel model = CreateModel(out _);
		int dismissed = 0;

		model.Dismissed += (_, _) => dismissed++;
		model.Select(model.Rows[4]);
		model.DismissCommand.Execute(null);

		Assert.AreEqual(2, model.GroupCount, "B.txt had one result, so the file goes with it.");
		Assert.AreEqual(4, model.MatchCount);
		Assert.AreEqual(1, dismissed);
		Assert.AreEqual("C.txt:3", model.SelectedRow?.Key, "The row that took its place is selected.");

		model.Select(model.Rows[1]);
		model.DismissCommand.Execute(null);

		Assert.AreEqual("1", model.Roots[0].Badge, "The file keeps its other result, and its badge is not stale.");
		Assert.AreEqual(3, model.MatchCount);
	}

	[TestMethod]
	public void TheCommandsOfAnEmptyList_AreNotAvailable_AndTheNavigatorFollowsTheLatestList()
	{
		var model = new ResultListModel();
		var navigator = new ResultNavigator();

		navigator.Use(model);

		Assert.IsFalse(navigator.HasResults);
		Assert.IsFalse(model.CollapseAllCommand.CanExecute(null));
		Assert.IsFalse(model.ExpandAllCommand.CanExecute(null));

		int changed = 0;

		navigator.Changed += (_, _) => changed++;
		model.SetRoots([File("A.txt", Match("A.txt", 1, "needle"))]);

		Assert.IsTrue(navigator.HasResults);
		Assert.IsTrue(changed > 0, "A command that depends on the results asks again.");
		Assert.IsTrue(model.CollapseAllCommand.CanExecute(null));
	}
}
