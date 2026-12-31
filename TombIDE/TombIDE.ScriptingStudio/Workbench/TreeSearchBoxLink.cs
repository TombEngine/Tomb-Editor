using DarkUI.WPF.CustomControls;
using Nickelony.Toolkit.DragAndDrop;
using Nickelony.Toolkit.TreeList;
using Nickelony.Toolkit.TreeList.Wpf;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Input;

namespace TombIDE.ScriptingStudio.Workbench;

/// <summary>
/// Makes the search box of a pane the one filter box of its tree list: the tree draws no box of its own, Control+F in the pane goes to the search box, the search text of the box filters
/// the tree, Down in the box goes to the list, and a filter that the tree cleared itself (Escape in the list) clears the box.
/// </summary>
/// <remarks>
/// The tree list takes Control+F for its own filter box and keeps the key from the host only while the box is on, so the link turns the box off and answers the key itself. A command of the
/// host that asks the controller to begin a filter (<c>BeginFilter</c>) lands in the search box the same way. The box and
/// the tree have two sources of the filter text, which meet at <see cref="Resync"/>: the controller raises <c>StateChanged</c> for every change of the rows, so the box follows the
/// controller only when the controller's filter is not the text that the box applied last, which keeps a slow filter from putting back a text that was typed after it started.
/// </remarks>
internal sealed class TreeSearchBoxLink
{
	private readonly ITreeListController _controller;
	private readonly SearchBox _box;
	private readonly Action<string>? _changed;

	private string _applied = string.Empty;
	private string _seen = string.Empty;

	private TreeSearchBoxLink(ITreeListController controller, SearchBox box, Action<string>? changed)
	{
		_controller = controller;
		_box = box;
		_changed = changed;
	}

	/// <summary>
	/// Links a search box to a tree list and its controller, for as long as the pane is in a window.
	/// </summary>
	/// <param name="pane">The pane that holds the tree and the box; Control+F anywhere in it goes to the box.</param>
	/// <param name="tree">The tree list, whose own filter box is turned off.</param>
	/// <param name="controller">The controller of the tree.</param>
	/// <param name="box">The search box of the pane.</param>
	/// <param name="changed">Receives the text that the tree is filtered by, or <see langword="null"/>.</param>
	/// <returns>The link.</returns>
	public static TreeSearchBoxLink Attach(FrameworkElement pane, TreeListView tree, ITreeListController controller, SearchBox box, Action<string>? changed = null)
	{
		tree.IsFilterBoxEnabled = false;

		var link = new TreeSearchBoxLink(controller, box, changed);

		box.FilteredList = tree;
		box.SearchTextChanged += link.HandleSearchTextChanged;
		box.ListEntered += link.HandleListEntered;
		pane.PreviewKeyDown += link.HandlePreviewKeyDown;

		// The controller outlives the pane (a view model owns it), so the pane listens only while it is in a window; what happened while it was not is read when it comes back.
		pane.Loaded += (_, _) =>
		{
			controller.StateChanged -= link.HandleStateChanged;
			controller.StateChanged += link.HandleStateChanged;
			controller.FilterInputRequested -= link.HandleFilterInputRequested;
			controller.FilterInputRequested += link.HandleFilterInputRequested;

			link.Resync();
		};

		pane.Unloaded += (_, _) =>
		{
			controller.StateChanged -= link.HandleStateChanged;
			controller.FilterInputRequested -= link.HandleFilterInputRequested;
		};

		return link;
	}

	/// <summary>
	/// Gets a value indicating whether a key press is Control+F alone, the chord that goes to the search box.
	/// </summary>
	/// <param name="key">The key.</param>
	/// <param name="modifiers">The modifier keys that are down.</param>
	/// <returns><see langword="true"/> for Control+F with no other modifier.</returns>
	public static bool IsFindChord(Key key, ModifierKeys modifiers)
		=> key == Key.F && modifiers == ModifierKeys.Control;

	/// <summary>
	/// Puts the box right after the controller's filter when the controller changed it on its own, such as Escape in the list that clears the filter of the tree only.
	/// </summary>
	public void Resync()
	{
		string current = _controller.FilterText ?? string.Empty;

		if (current == _seen)
			return;

		_seen = current;

		// The text that the box applied itself is already in the box, or is older than what is typed now.
		if (current == _applied || _box.SearchText == current)
			return;

		_box.SearchText = current;
	}

	/// <summary>
	/// Moves the keyboard focus into the search box and selects its text, as Control+F does.
	/// </summary>
	public void FocusBox()
	{
		_ = _box.Focus();

		_box.SelectAll();
	}

	// The tree filters thousands of rows in half a second, so it takes the search text of the box, which waits for the end of the typing.
	private void HandleSearchTextChanged(object? sender, EventArgs e)
	{
		_changed?.Invoke(_box.SearchText);

		Apply(_box.SearchText);
	}

	// The tree took the focus from the box: the arrow keys start at the selected row, or at the first row that matches when the filter hides the selected one.
	private void HandleListEntered(object? sender, EventArgs e)
	{
		IReadOnlyList<TreeListRow> rows = _controller.GetRows(0, _controller.RowCount);

		if (rows.Count == 0 || rows.Any(static row => row.IsSelected))
			return;

		TreeListRow first = rows.FirstOrDefault(static row => row.MatchRanges.Count > 0) ?? rows[0];

		_controller.SelectRow(first.Index, InputModifiers.None);
	}

	private void HandleStateChanged(object? sender, EventArgs e)
		=> Resync();

	// The tree does not focus a filter box that is off, so a request to begin a filter (the library's Control+F that leaves the list, or a command) is answered here.
	private void HandleFilterInputRequested(object? sender, EventArgs e)
		=> FocusBox();

	private void Apply(string text)
	{
		_applied = text;

		if (text.Length == 0)
			_controller.ClearFilter();
		else
			_controller.SetFilterText(text);
	}

	// The chord is fixed on purpose. The Find command of the catalog (Edit Find) is bound in the editor scope only, resolved from the user's key file when the window starts, and may be a chord of
	// several strokes, so a pane cannot read it as a single key; and the tree list itself hard-codes Control+F for its filter, so the chord is the one the tree would have answered.
	// The text in the rename box of a row keeps the key: Control+F there is not a search.
	private void HandlePreviewKeyDown(object sender, KeyEventArgs e)
	{
		if (!IsFindChord(e.Key, e.KeyboardDevice.Modifiers) || e.OriginalSource is TextBoxBase)
			return;

		FocusBox();

		e.Handled = true;
	}
}
