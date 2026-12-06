using DarkUI.WPF.CustomControls;
using Nickelony.Toolkit.TreeList.Wpf;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using TombIDE.ScriptingStudio.Workbench;
using TombLib.Workbench.Wpf.Theming;

namespace TombIDE.ScriptingStudio.Features.Results;

/// <summary>
/// The control of a results pane: a toolbar slot, an optional filter box and the tree list of a <see cref="ResultTreeModel"/>.
/// </summary>
/// <remarks>
/// A single click on a row activates it when <c>activatesOnClick</c> is set (the Outline); the keys never do (an arrow key only selects), so moving through the
/// rows does not move the editor. The class holds the one piece of interaction code of the pane: the hit test of the click.
/// </remarks>
internal sealed class ResultTreeView : Grid
{
	private readonly ResultTreeModel _model;
	private readonly SearchBox? _filter;
	private readonly DebouncedFilter? _debouncedFilter;

	/// <summary>
	/// Initializes a new instance of the <see cref="ResultTreeView"/> class.
	/// </summary>
	/// <param name="model">The model of the tree.</param>
	/// <param name="toolbar">The toolbar above the tree, or <see langword="null"/>.</param>
	/// <param name="hasFilter">Whether the pane has a filter box.</param>
	/// <param name="filterTip">The tooltip and the watermark of the filter box.</param>
	/// <param name="clearTip">The tooltip of the clear button of the filter box.</param>
	/// <param name="activatesOnClick">Whether a click on a row activates it.</param>
	public ResultTreeView(ResultTreeModel model, UIElement? toolbar, bool hasFilter, string? filterTip, string? clearTip, bool activatesOnClick)
	{
		_model = model;
		ActivatesOnClick = activatesOnClick;

		RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
		RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
		RowDefinitions.Add(new RowDefinition());

		if (toolbar is not null)
		{
			SetRow(toolbar, 0);
			Children.Add(toolbar);
		}

		if (hasFilter)
		{
			_filter = new SearchBox { Margin = new Thickness(4, 2, 4, 4), ToolTip = filterTip, Watermark = filterTip ?? string.Empty, ClearButtonToolTip = clearTip };
			_debouncedFilter = new DebouncedFilter(ApplyFilter);
			_filter.TextChanged += HandleFilterChanged;

			SetRow(_filter, 1);
			Children.Add(_filter);
		}

		Tree = new TreeListView(model.Controller);

		PaneFocus.SetIsTarget(Tree, true);

		ThemedTreeIcons.Follow(Tree, ResultIcons.Create);

		SetRow(Tree, 2);
		Children.Add(Tree);

		Tree.PreviewMouseLeftButtonUp += HandleTreeClick;
	}

	/// <summary>
	/// Gets the tree list control.
	/// </summary>
	public TreeListView Tree { get; }

	/// <summary>
	/// Gets a value indicating whether a click on a row activates it.
	/// </summary>
	public bool ActivatesOnClick { get; }

	private void HandleFilterChanged(object sender, TextChangedEventArgs e)
		=> _debouncedFilter?.Change(_filter?.Text ?? string.Empty);

	// The filter over thousands of rows takes half a second, so it waits for the end of the typing (DebouncedFilter).
	private void ApplyFilter(string text)
	{
		if (text.Length == 0)
			_model.Controller.ClearFilter();
		else
			_model.Controller.SetFilterText(text);
	}

	// The selection already follows the press; the release over a row activates it. A scroll bar has no row under it.
	private void HandleTreeClick(object sender, MouseButtonEventArgs e)
	{
		if (!ActivatesOnClick || e.ChangedButton != MouseButton.Left || Keyboard.Modifiers != ModifierKeys.None)
			return;

		if (e.OriginalSource is DependencyObject source && !IsInsideScrollBar(source))
			_model.ActivateSelected();
	}

	private static bool IsInsideScrollBar(DependencyObject start)
	{
		for (DependencyObject? node = start; node is not null; node = node is Visual or System.Windows.Media.Media3D.Visual3D ? VisualTreeHelper.GetParent(node) : null)
		{
			if (node is ScrollBar)
				return true;
		}

		return false;
	}
}
