using CommunityToolkit.Mvvm.ComponentModel;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;

namespace TombIDE.ScriptingStudio.Features.Results;

/// <summary>
/// One line of a result list: the header of a file, or one match below it.
/// </summary>
/// <param name="node">The node of the result tree that the row shows.</param>
internal abstract class ResultRow(ResultNode node) : ObservableObject
{
	/// <summary>
	/// Gets the node that the row shows.
	/// </summary>
	public ResultNode Node { get; } = node;

	/// <summary>
	/// Gets the key of the node.
	/// </summary>
	public string Key => Node.Key;

	/// <summary>
	/// Gets a value indicating whether the row is the header of a file.
	/// </summary>
	public bool IsGroup => this is ResultGroupRow;

	/// <summary>
	/// Gets the name that a screen reader says for the row: what the node names, else its label (not the name of the type).
	/// </summary>
	public string AutomationName => Node.AccessibleName ?? Node.Label;

	/// <inheritdoc/>
	public override string ToString()
		=> AutomationName;
}

/// <summary>
/// The header row of a file: its name and folder, the number of its matches, and whether its matches are listed.
/// </summary>
/// <param name="node">The node of the file.</param>
/// <param name="isExpanded">Whether the matches below the header are listed.</param>
internal sealed partial class ResultGroupRow(ResultNode node, bool isExpanded) : ResultRow(node)
{
	[ObservableProperty]
	private bool _isExpanded = isExpanded;

	/// <summary>
	/// Gets the path that names the file: the relative path of the node.
	/// </summary>
	public string Path => Node.Label;

	/// <summary>
	/// Gets the number of the matches, as the badge shows it.
	/// </summary>
	public int Count => Node.Children.Count;
}

/// <summary>
/// The row of one match: the line number and the line with the match marked.
/// </summary>
/// <param name="node">The node of the match.</param>
internal sealed class ResultMatchRow(ResultNode node) : ResultRow(node)
{
	/// <summary>
	/// Gets the text of the line.
	/// </summary>
	public ResultMatchText Text { get; } = node.MatchText ?? new ResultMatchText(0, node.Label, 0, 0);

	/// <summary>
	/// Gets the text that the row shows in a tooltip: the full line.
	/// </summary>
	public string? Tooltip => Node.Tooltip;
}

/// <summary>
/// The rows of a result list. A bulk change raises one reset instead of one notification for each row.
/// </summary>
internal sealed class ResultRowCollection : ObservableCollection<ResultRow>
{
	/// <summary>
	/// Replaces every row.
	/// </summary>
	/// <param name="rows">The new rows.</param>
	public void ResetTo(IEnumerable<ResultRow> rows)
	{
		Items.Clear();

		foreach (ResultRow row in rows)
			Items.Add(row);

		OnPropertyChanged(new PropertyChangedEventArgs("Count"));
		OnPropertyChanged(new PropertyChangedEventArgs("Item[]"));
		OnCollectionChanged(new NotifyCollectionChangedEventArgs(NotifyCollectionChangedAction.Reset));
	}
}
