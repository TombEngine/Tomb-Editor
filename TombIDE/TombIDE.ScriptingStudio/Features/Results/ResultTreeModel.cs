using Nickelony.Toolkit.AsyncCoordination.Threading;
using Nickelony.Toolkit.TreeList;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace TombIDE.ScriptingStudio.Features.Results;

/// <summary>
/// The tree of a results pane (plan T47g): the Outline, Find in Files and References share it. It is a <see cref="TreeListController{TItem, TKey}"/> over the
/// rows that a view model sets, with the filter, the selection, the expansion by key and the activation of the library.
/// </summary>
/// <remarks>
/// <para>
/// A refresh (<see cref="SetRoots"/>) reloads the roots and keeps what the controller keeps by key: the expanded rows, the selection, the scroll. A row that
/// is no longer there loses its state. <see cref="Activated"/> is raised for Enter and a double-click with the rows; a view that wants a click to navigate calls
/// <see cref="ActivateSelected"/> itself.
/// </para>
/// </remarks>
internal sealed class ResultTreeModel : IDisposable
{
	private const int ExpandBatch = 20;

	private readonly DelegateTreeListSource<ResultNode, string> _source;
	private readonly Dictionary<string, ResultNode> _index = new(StringComparer.Ordinal);

	private IReadOnlyList<ResultNode> _roots = [];
	private bool _isDisposed;

	/// <summary>
	/// Initializes a new instance of the <see cref="ResultTreeModel"/> class.
	/// </summary>
	/// <param name="dispatcher">The UI dispatcher.</param>
	/// <param name="reportFault">Receives a fault that the tree contains.</param>
	/// <param name="options">The options of the tree, with its texts.</param>
	public ResultTreeModel(IUiDispatcher dispatcher, Action<Exception> reportFault, TreeListControllerOptions? options = null)
	{
		_source = new DelegateTreeListSource<ResultNode, string>(static node => node.Key, () => _roots, static node => node.Children, StringComparer.Ordinal);

		Controller = new TreeListController<ResultNode, string>(
			_source,
			new TreeListControllerHooks<ResultNode> { DescribeItem = Describe },
			options: options,
			dispatcher: dispatcher,
			reportFault: reportFault);

		Controller.ItemsActivated += HandleItemsActivated;
	}

	/// <summary>
	/// Occurs when rows were activated (Enter, a double-click).
	/// </summary>
	public event EventHandler<ResultActivatedEventArgs>? Activated;

	/// <summary>
	/// Gets the controller of the tree, which the view draws.
	/// </summary>
	public TreeListController<ResultNode, string> Controller { get; }

	/// <summary>
	/// Gets the roots of the tree.
	/// </summary>
	public IReadOnlyList<ResultNode> Roots => _roots;

	/// <summary>
	/// Gets the row with a key, or <see langword="null"/>.
	/// </summary>
	/// <param name="key">The key.</param>
	/// <returns>The row.</returns>
	public ResultNode? Find(string key)
		=> _index.GetValueOrDefault(key);

	/// <summary>
	/// Gets the labels of the visible rows, in order (for the tests and the accessibility text).
	/// </summary>
	/// <returns>The labels.</returns>
	public IReadOnlyList<string> GetVisibleLabels()
		=> [.. Controller.GetRows(0, Controller.RowCount).Select(static row => row.Descriptor.Label)];

	/// <summary>
	/// Gets how many times the roots were set, each of which reloads every row; the tests count them.
	/// </summary>
	internal int RootsSetCount { get; private set; }

	/// <summary>
	/// Replaces the rows of the tree.
	/// </summary>
	/// <param name="roots">The new roots.</param>
	public void SetRoots(IReadOnlyList<ResultNode> roots)
	{
		_roots = roots;
		RootsSetCount++;

		_index.Clear();
		Index(roots);

		_source.RaiseItemsChanged(new ItemsChangedEventArgs<string>());
	}

	/// <summary>
	/// Opens the rows of the first level, as a freshly filled tree shows them.
	/// </summary>
	/// <returns>A task that completes when the rows are open.</returns>
	public async Task ExpandRootsAsync()
	{
		int opened = 0;

		foreach (ResultNode root in _roots)
		{
			if (root.Children.Count == 0)
				continue;

			await Controller.ExpandAsync(root.Key).ConfigureAwait(true);

			// A search that finds hundreds of files opens hundreds of rows, and an open that completes at once never lets the window run: the thread is given back every few rows.
			if (++opened % ExpandBatch == 0)
				await Task.Yield();
		}
	}

	/// <summary>
	/// Opens every row that has children.
	/// </summary>
	/// <returns>A task that completes when the rows are open.</returns>
	public async Task ExpandAllAsync()
	{
		int opened = 0;

		foreach (ResultNode root in _roots)
		{
			if (root.Children.Count == 0)
				continue;

			await Controller.ExpandSubtreeAsync(root.Key).ConfigureAwait(true);

			if (++opened % ExpandBatch == 0)
				await Task.Yield();
		}
	}

	/// <summary>
	/// Closes every open row.
	/// </summary>
	public void CollapseAll()
	{
		foreach (TreeListRow row in Controller.GetRows(0, Controller.RowCount).ToList())
		{
			if (row.IsExpanded && row.Key is string key)
				Controller.Collapse(key);
		}
	}

	/// <summary>
	/// Raises <see cref="Activated"/> for the selected rows (a click that navigates).
	/// </summary>
	public void ActivateSelected()
	{
		if (Controller.SelectedKeys.Count > 0)
			HandleItemsActivated(this, new ItemsActivatedEventArgs<string>(Controller.SelectedKeys));
	}

	/// <inheritdoc/>
	public void Dispose()
	{
		if (_isDisposed)
			return;

		_isDisposed = true;

		Controller.ItemsActivated -= HandleItemsActivated;
		Controller.Dispose();
	}

	private static TreeListItemDescriptor Describe(ResultNode node)
		=> new(node.Label)
		{
			IconKey = node.IconKey,
			Tooltip = node.Tooltip,
			IsContainer = node.Children.Count > 0,
			Decoration = node.Badge is null ? null : new TreeListDecoration { Badge = node.Badge }
		};

	private void Index(IReadOnlyList<ResultNode> nodes)
	{
		foreach (ResultNode node in nodes)
		{
			_index[node.Key] = node;

			Index(node.Children);
		}
	}

	private void HandleItemsActivated(object? sender, ItemsActivatedEventArgs<string> e)
	{
		ResultNode[] nodes = [.. e.Keys.Select(Find).OfType<ResultNode>()];

		if (nodes.Length > 0)
			Activated?.Invoke(this, new ResultActivatedEventArgs(nodes));
	}
}

/// <summary>
/// The rows that were activated in a result tree.
/// </summary>
/// <param name="nodes">The rows.</param>
internal sealed class ResultActivatedEventArgs(IReadOnlyList<ResultNode> nodes) : EventArgs
{
	/// <summary>
	/// Gets the rows.
	/// </summary>
	public IReadOnlyList<ResultNode> Nodes { get; } = nodes;
}
