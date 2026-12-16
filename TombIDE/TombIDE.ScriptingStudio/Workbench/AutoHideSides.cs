using AvalonDock;
using AvalonDock.Layout;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Controls;
using System.Windows.Threading;

namespace TombIDE.ScriptingStudio.Workbench;

/// <summary>
/// Keeps the auto-hide tab of a pane on the edge that the pane stands at, as Visual Studio does.
/// </summary>
/// <remarks>
/// <para>
/// AvalonDock picks the edge from the orientation of the nearest panel around the pane, so a pane in a column that is split vertically (the file explorer above the
/// Script Catalog) is taken for a pane above the documents, and its tab went to the top edge. <see cref="SideOf"/> looks for the panel that holds the documents among
/// its branches, however deep the pane is nested, and answers from the place of the branch. The keeper remembers that edge for every docked pane, and when a group of
/// hidden panes lands on another edge it moves the group to the edge of its panes. Pinning a pane again is the work of AvalonDock and is not touched.
/// </para>
/// </remarks>
internal sealed class AutoHideSides : IDisposable
{
	private readonly DockingManager _manager;
	private readonly Dictionary<string, AnchorSide> _homes = new(StringComparer.Ordinal);

	private LayoutRoot? _root;
	private int _pendingMoves;
	private bool _isDisposed;

	/// <summary>
	/// Initializes a new instance of the <see cref="AutoHideSides"/> class and starts following the layout of a docking manager.
	/// </summary>
	/// <param name="manager">The docking manager.</param>
	public AutoHideSides(DockingManager manager)
	{
		_manager = manager;
		_manager.LayoutChanged += HandleLayoutChanged;
		Follow();
	}

	/// <summary>
	/// Gets the edge that an element of a layout stands at, seen from the documents.
	/// </summary>
	/// <param name="element">The element, usually a pane.</param>
	/// <returns>The edge, or <see langword="null"/> when no panel around the element holds documents.</returns>
	public static AnchorSide? SideOf(ILayoutElement element)
	{
		ILayoutElement branch = element;

		for (ILayoutContainer? parent = element.Parent; parent is not null; branch = parent, parent = parent.Parent)
		{
			if (parent is not LayoutPanel panel)
				continue;

			int own = panel.IndexOfChild(branch);
			int documents = IndexOfDocuments(panel);

			if (own < 0 || documents < 0 || documents == own)
				continue;

			return panel.Orientation == Orientation.Horizontal
				? own < documents ? AnchorSide.Left : AnchorSide.Right
				: own < documents ? AnchorSide.Top : AnchorSide.Bottom;
		}

		return null;
	}

	/// <inheritdoc/>
	public void Dispose()
	{
		if (_isDisposed)
			return;

		_isDisposed = true;
		_manager.LayoutChanged -= HandleLayoutChanged;

		if (_root is not null)
			_root.Updated -= HandleLayoutChanged;
	}

	private static int IndexOfDocuments(LayoutPanel panel)
	{
		for (int i = 0; i < panel.Children.Count; i++)
		{
			ILayoutPanelElement child = panel.Children[i];

			if (child is LayoutDocumentPane || child.Descendents().OfType<LayoutDocumentPane>().Any())
				return i;
		}

		return -1;
	}

	/// <summary>
	/// Remembers the edge of every docked pane now, which the owner of the dock calls after it applied a layout.
	/// </summary>
	public void Remember()
	{
		Follow();

		if (_manager.Layout is not { } root)
			return;

		// What stands docked now remembers its edge; what is hidden keeps the edge it had.
		foreach (LayoutAnchorable anchorable in root.Descendents().OfType<LayoutAnchorable>().Where(static item => item.Parent is LayoutAnchorablePane))
		{
			if (anchorable.ContentId is { Length: > 0 } id && SideOf(anchorable.Parent) is { } side)
				_homes[id] = side;
		}
	}

	// The layout object is replaced when a layout is applied, so the follower moves to the one that stands now.
	private void Follow()
	{
		if (ReferenceEquals(_root, _manager.Layout))
			return;

		if (_root is not null)
			_root.Updated -= HandleLayoutChanged;

		_root = _manager.Layout;

		if (_root is not null)
			_root.Updated += HandleLayoutChanged;
	}

	private void HandleLayoutChanged(object? sender, EventArgs e)
	{
		Follow();

		if (_pendingMoves > 0 || _isDisposed || _manager.Layout is not { } root)
			return;

		Remember();

		foreach (LayoutAnchorSide side in new[] { root.TopSide, root.LeftSide, root.RightSide, root.BottomSide }.Where(static candidate => candidate is not null))
		{
			foreach (LayoutAnchorGroup group in side.Children.ToArray())
			{
				if (group.Children.FirstOrDefault()?.ContentId is { } id && _homes.TryGetValue(id, out AnchorSide home) && home != side.Side)
				{
					_pendingMoves++;
					_ = _manager.Dispatcher.BeginInvoke(DispatcherPriority.Background, () => Move(group, home));
				}
			}
		}
	}

	private void Move(LayoutAnchorGroup group, AnchorSide home)
	{
		try
		{
			if (_isDisposed || group.Parent is not LayoutAnchorSide from || _manager.Layout is not { } root)
				return;

			LayoutAnchorSide? target = home switch
			{
				AnchorSide.Top => root.TopSide,
				AnchorSide.Left => root.LeftSide,
				AnchorSide.Right => root.RightSide,
				_ => root.BottomSide
			};

			if (target is null || ReferenceEquals(target, from))
				return;

			from.Children.Remove(group);
			target.Children.Add(group);
		}
		finally
		{
			_pendingMoves--;
		}
	}
}
