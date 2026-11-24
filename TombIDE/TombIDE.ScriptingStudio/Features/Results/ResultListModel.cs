using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace TombIDE.ScriptingStudio.Features.Results;

/// <summary>
/// The model of a grouped result list (Find in Files and References): the files with their matches as one flat list of rows, which an ordinary virtualized list shows,
/// the expansion of the groups, the selection, the keys of the list (next and previous result, expand and collapse, dismiss) and the activation of a match.
/// </summary>
/// <remarks>
/// <para>
/// The rows come from a tree of <see cref="ResultNode"/>: a root for each file and a child for each match. A new tree (<see cref="SetRoots"/>) keeps what the user did
/// to the list: a group that was collapsed stays collapsed, and the selected row stays selected when its key is still there. A group opens and closes by inserting and
/// removing its rows, so the scroll position of the list does not move; a group with very many rows, and the commands that change every group, replace the rows at once.
/// The model belongs to the UI thread.
/// </para>
/// </remarks>
internal sealed partial class ResultListModel : ObservableObject
{
	// A group with more rows than this is opened or closed by one reset: a notification for each row would take longer than the reset.
	private const int IncrementalLimit = 500;

	private readonly HashSet<string> _collapsed = new(StringComparer.Ordinal);
	private readonly Dictionary<string, ResultNode> _index = new(StringComparer.Ordinal);

	private IReadOnlyList<ResultNode> _roots = [];
	private bool _hadResults;

	[ObservableProperty]
	private ResultRow? _selectedRow;

	/// <summary>
	/// Occurs when a match was activated (Enter, a double-click, a jump to the next result).
	/// </summary>
	public event EventHandler<ResultActivatedEventArgs>? Activated;

	/// <summary>
	/// Occurs when the view should bring a row into sight.
	/// </summary>
	public event EventHandler<ResultRow>? ScrollRequested;

	/// <summary>
	/// Occurs when the user removed a result or a file from the list, so the summary changes.
	/// </summary>
	public event EventHandler? Dismissed;

	/// <summary>
	/// Gets the rows that the list shows.
	/// </summary>
	public ResultRowCollection Rows { get; } = [];

	/// <summary>
	/// Gets the files of the results, each with its matches.
	/// </summary>
	public IReadOnlyList<ResultNode> Roots => _roots;

	/// <summary>
	/// Gets the number of files that have a result.
	/// </summary>
	public int GroupCount => _roots.Count;

	/// <summary>
	/// Gets the number of results in every file, whether its group is open or not.
	/// </summary>
	public int MatchCount { get; private set; }

	/// <summary>
	/// Gets a value indicating whether the list has any result.
	/// </summary>
	public bool HasResults => _roots.Count > 0;

	/// <summary>
	/// Gets the node with a key, or <see langword="null"/>.
	/// </summary>
	/// <param name="key">The key.</param>
	/// <returns>The node.</returns>
	public ResultNode? Find(string key)
		=> _index.GetValueOrDefault(key);

	/// <summary>
	/// Gets the labels of the rows that are in the list, in order (for the tests).
	/// </summary>
	/// <returns>The labels.</returns>
	public IReadOnlyList<string> GetVisibleLabels()
		=> [.. Rows.Select(static row => row.Node.Label)];

	/// <summary>
	/// Replaces the results.
	/// </summary>
	/// <param name="roots">The files, each with its matches.</param>
	public void SetRoots(IReadOnlyList<ResultNode> roots)
	{
		ArgumentNullException.ThrowIfNull(roots);

		string? selected = SelectedRow?.Key;

		_roots = roots;

		Index();
		_ = _collapsed.RemoveWhere(key => !_index.ContainsKey(key));

		Rebuild(selected);
		NotifyCounts();
	}

	/// <summary>
	/// Adds files behind the ones that the list has, without touching the rows that are there (a search that shows its files as they arrive).
	/// </summary>
	/// <param name="added">
	/// The new files, each with its matches. A file whose key (or the key of one of its matches) the list already has replaces the file of the list that had it, so a key is in the
	/// list once; the list is rebuilt then.
	/// </param>
	/// <remarks>
	/// The rows of the new files are inserted at the end one by one, so the rows in view, the selection and the scroll position stay where they are and the cost follows the number of
	/// new rows, not the size of the list. A group is open unless the user closed a group with its key before.
	/// </remarks>
	public void AppendRoots(IReadOnlyList<ResultNode> added)
	{
		ArgumentNullException.ThrowIfNull(added);

		if (added.Count == 0)
			return;

		if (added.Any(root => _index.ContainsKey(root.Key) || root.Children.Any(child => _index.ContainsKey(child.Key))))
		{
			// A key is in the list once: the new file takes the place of the file that had the key (its group, its closed state and its dismissals would be shared otherwise).
			HashSet<string> keys = [.. added.SelectMany(static root => root.Children.Select(static child => child.Key).Prepend(root.Key))];

			SetRoots([.. _roots.Where(root => !keys.Contains(root.Key) && !root.Children.Any(child => keys.Contains(child.Key))), .. added]);

			return;
		}

		_roots = [.. _roots, .. added];

		foreach (ResultNode root in added)
		{
			_index[root.Key] = root;

			foreach (ResultNode child in root.Children)
				_index[child.Key] = child;

			MatchCount += root.Children.Count;
		}

		foreach (ResultRow row in Flatten(added))
			Rows.Add(row);

		NotifyCounts();
	}

	/// <summary>
	/// Opens or closes a group.
	/// </summary>
	/// <param name="group">The header row of the group.</param>
	/// <param name="expanded">Whether the group shows its matches.</param>
	public void SetExpanded(ResultGroupRow group, bool expanded)
	{
		ArgumentNullException.ThrowIfNull(group);

		if (group.IsExpanded == expanded)
			return;

		string? selected = SelectedRow?.Key;
		int count = group.Node.Children.Count;

		// A row below a group that closes is gone, so the group takes the selection.
		if (!expanded && SelectedRow is ResultMatchRow selectedMatch && group.Node.Children.Contains(selectedMatch.Node))
			selected = group.Key;

		group.IsExpanded = expanded;

		if (expanded)
			_ = _collapsed.Remove(group.Key);
		else
			_ = _collapsed.Add(group.Key);

		int index = Rows.IndexOf(group);

		if (index < 0)
			return;

		if (count > IncrementalLimit)
		{
			Rebuild(selected);

			return;
		}

		if (expanded)
		{
			for (int i = 0; i < count; i++)
				Rows.Insert(index + 1 + i, new ResultMatchRow(group.Node.Children[i]));

			return;
		}

		for (int i = 0; i < count; i++)
			Rows.RemoveAt(index + 1);

		if (selected == group.Key)
			SelectedRow = group;
	}

	/// <summary>
	/// Opens every group.
	/// </summary>
	[RelayCommand(CanExecute = nameof(HasResults))]
	public void ExpandAll()
	{
		_collapsed.Clear();

		Rebuild(SelectedRow?.Key);
	}

	/// <summary>
	/// Closes every group.
	/// </summary>
	[RelayCommand(CanExecute = nameof(HasResults))]
	public void CollapseAll()
	{
		string? selected = SelectedRow is ResultMatchRow match ? GroupOf(match.Key)?.Key : SelectedRow?.Key;

		foreach (ResultNode root in _roots)
			_ = _collapsed.Add(root.Key);

		Rebuild(selected);
	}

	/// <summary>
	/// Opens a group that is closed and closes one that is open.
	/// </summary>
	/// <param name="row">The row; a match row does nothing.</param>
	[RelayCommand]
	public void Toggle(ResultRow? row)
	{
		if (row is ResultGroupRow group)
			SetExpanded(group, !group.IsExpanded);
	}

	/// <summary>
	/// Right arrow: opens the selected group, and moves to its first match when it is open.
	/// </summary>
	[RelayCommand]
	public void ExpandOrDescend()
	{
		if (SelectedRow is not ResultGroupRow group)
			return;

		if (!group.IsExpanded)
		{
			SetExpanded(group, expanded: true);

			return;
		}

		int index = Rows.IndexOf(group);

		if (index >= 0 && index + 1 < Rows.Count && Rows[index + 1] is ResultMatchRow)
			Select(Rows[index + 1]);
	}

	/// <summary>
	/// Left arrow: closes the selected group, and moves from a match to its file.
	/// </summary>
	[RelayCommand]
	public void CollapseOrAscend()
	{
		switch (SelectedRow)
		{
			case ResultGroupRow { IsExpanded: true } group:
				SetExpanded(group, expanded: false);
				break;

			case ResultMatchRow match when GroupOf(match.Key) is { } parent && Rows.FirstOrDefault(row => row.Key == parent.Key) is { } parentRow:
				Select(parentRow);
				break;
		}
	}

	/// <summary>
	/// Enter: goes to the selected match, or opens and closes the selected file.
	/// </summary>
	[RelayCommand]
	public void Activate()
	{
		switch (SelectedRow)
		{
			case ResultMatchRow match:
				Activated?.Invoke(this, new ResultActivatedEventArgs([match.Node]));
				break;

			case ResultGroupRow group:
				SetExpanded(group, !group.IsExpanded);
				break;
		}
	}

	/// <summary>
	/// Selects the next result, opening the group of its file when it is closed, and goes there.
	/// </summary>
	[RelayCommand]
	public void NextResult()
		=> GoToResult(1);

	/// <summary>
	/// Selects the previous result, opening the group of its file when it is closed, and goes there.
	/// </summary>
	[RelayCommand]
	public void PreviousResult()
		=> GoToResult(-1);

	/// <summary>
	/// Removes the selected result, or the selected file with its results, from the list (Delete).
	/// </summary>
	[RelayCommand]
	public void Dismiss()
	{
		if (SelectedRow is not { } selected)
			return;

		int index = Rows.IndexOf(selected);
		var roots = new List<ResultNode>(_roots);

		if (selected is ResultGroupRow)
		{
			_ = roots.RemoveAll(root => root.Key == selected.Key);
		}
		else
		{
			if (GroupOf(selected.Key) is not { } parent)
				return;

			int at = roots.IndexOf(parent);
			ResultNode[] children = [.. parent.Children.Where(child => child.Key != selected.Key)];

			if (children.Length == 0)
				roots.RemoveAt(at);
			else
				roots[at] = parent with { Children = children, Badge = children.Length.ToString(CultureInfo.CurrentCulture) };
		}

		_roots = roots;

		Index();
		_ = _collapsed.RemoveWhere(key => !_index.ContainsKey(key));

		Rebuild(null);
		NotifyCounts();

		// The row that took the place of the removed one is selected, so Delete can be pressed again.
		if (Rows.Count > 0)
			Select(Rows[Math.Min(index, Rows.Count - 1)]);

		Dismissed?.Invoke(this, EventArgs.Empty);
	}

	/// <summary>
	/// Selects a row and asks the view to bring it into sight.
	/// </summary>
	/// <param name="row">The row.</param>
	public void Select(ResultRow row)
	{
		SelectedRow = row;

		ScrollRequested?.Invoke(this, row);
	}

	private void GoToResult(int direction)
	{
		if (MoveToMatch(direction) is { } row)
			Activated?.Invoke(this, new ResultActivatedEventArgs([row.Node]));
	}

	// The matches in order, those of a closed group too; the walk wraps around at both ends.
	private ResultMatchRow? MoveToMatch(int direction)
	{
		var matches = new List<(ResultNode Group, ResultNode Match)>();

		foreach (ResultNode root in _roots)
		{
			foreach (ResultNode child in root.Children)
				matches.Add((root, child));
		}

		if (matches.Count == 0)
			return null;

		int target = SelectedRow switch
		{
			ResultMatchRow current => StepFrom(matches.FindIndex(pair => pair.Match.Key == current.Key), direction, matches.Count),

			// Next goes into the file that is selected; previous goes to the match before it.
			ResultGroupRow group => direction > 0 ? matches.FindIndex(pair => pair.Group.Key == group.Key) : matches.FindIndex(pair => pair.Group.Key == group.Key) - 1,
			_ => direction > 0 ? 0 : matches.Count - 1
		};

		target = ((target % matches.Count) + matches.Count) % matches.Count;

		(ResultNode groupNode, ResultNode matchNode) = matches[target];

		if (Rows.OfType<ResultGroupRow>().FirstOrDefault(row => row.Key == groupNode.Key) is { IsExpanded: false } closed)
			SetExpanded(closed, expanded: true);

		if (Rows.OfType<ResultMatchRow>().FirstOrDefault(row => row.Key == matchNode.Key) is not { } matchRow)
			return null;

		Select(matchRow);

		return matchRow;
	}

	private static int StepFrom(int at, int direction, int count)
		=> at < 0 ? (direction > 0 ? 0 : count - 1) : at + direction;

	private ResultNode? GroupOf(string matchKey)
		=> _roots.FirstOrDefault(root => root.Children.Any(child => child.Key == matchKey));

	private void Index()
	{
		_index.Clear();

		int matches = 0;

		foreach (ResultNode root in _roots)
		{
			_index[root.Key] = root;

			foreach (ResultNode child in root.Children)
			{
				_index[child.Key] = child;
				matches++;
			}
		}

		MatchCount = matches;
	}

	private void NotifyCounts()
	{
		OnPropertyChanged(nameof(Roots));
		OnPropertyChanged(nameof(GroupCount));
		OnPropertyChanged(nameof(MatchCount));

		// A list that is refreshed while a search runs changes its counts many times and its HasResults once: the commands and everyone who follows the property hear of that once.
		if (_hadResults == HasResults)
			return;

		_hadResults = HasResults;

		OnPropertyChanged(nameof(HasResults));
		ExpandAllCommand.NotifyCanExecuteChanged();
		CollapseAllCommand.NotifyCanExecuteChanged();
	}

	// One reset of the rows; the selection comes back to the row with the same key.
	private void Rebuild(string? selectedKey)
	{
		Rows.ResetTo(Flatten());

		ResultRow? selected = selectedKey is null ? null : Rows.FirstOrDefault(row => row.Key == selectedKey);

		SelectedRow = selected;

		if (selected is not null)
			ScrollRequested?.Invoke(this, selected);
	}

	private IEnumerable<ResultRow> Flatten()
		=> Flatten(_roots);

	private IEnumerable<ResultRow> Flatten(IEnumerable<ResultNode> roots)
	{
		foreach (ResultNode root in roots)
		{
			bool expanded = !_collapsed.Contains(root.Key);

			yield return new ResultGroupRow(root, expanded);

			if (!expanded)
				continue;

			foreach (ResultNode child in root.Children)
				yield return new ResultMatchRow(child);
		}
	}
}
