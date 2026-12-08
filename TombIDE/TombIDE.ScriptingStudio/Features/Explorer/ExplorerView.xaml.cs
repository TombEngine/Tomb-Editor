using Nickelony.Toolkit.TreeList;
using Nickelony.Toolkit.TreeList.Wpf;
using System;
using System.Windows.Controls;
using System.Windows.Input;
using TombIDE.ScriptingStudio.Workbench;
using TombLib.Icons;
using TombLib.Workbench.Wpf.Theming;

namespace TombIDE.ScriptingStudio.Features.Explorer;

/// <summary>
/// The File Explorer pane. The view model owns the tree and the operations; the view hosts the toolbar of catalog commands, the tree list control over the
/// controller (with its clipboard, drag and drop and context menu) and forwards the filter text.
/// </summary>
internal sealed partial class ExplorerView : UserControl
{
	private readonly ExplorerViewModel _viewModel;

	/// <summary>
	/// Initializes a new instance of the <see cref="ExplorerView"/> class.
	/// </summary>
	/// <param name="viewModel">The view model.</param>
	/// <param name="surfaces">The command surface of the window, which makes the toolbar and the context menu.</param>
	public ExplorerView(ExplorerViewModel viewModel, StudioSurfaceHost surfaces)
	{
		InitializeComponent();

		_viewModel = viewModel;
		DataContext = viewModel;

		Toolbar.Content = surfaces.CreateToolbar(ExplorerCommands.ToolbarName);

		var tree = new TreeListView(viewModel.Controller, viewModel.Coordinator)
		{
			// The glyph is the fallback of a row that the factory gives no image.
			GetIconGlyph = static key => key is null ? null : key == "folder" ? "\U0001F4C1" : "\U0001F4C4"
		};

		PaneFocus.SetIsTarget(tree, true);

		ThemedTreeIcons.Follow(tree, ExplorerIcons.CreateFactory(() => viewModel.Controller.Edit));
		FollowNewItemIcon(tree, viewModel);

		tree.ContextMenu = surfaces.CreateContextMenu(static () => ExplorerCommands.ContextMenu);
		tree.PreviewKeyDown += HandleTreeKeyDown;

		// The search box above the tree is its one filter box: the tree draws none, and Control+F in the pane goes to the box.
		TreeSearchBoxLink.Attach(this, tree, viewModel.Controller, Filter, text => viewModel.FilterText = text);

		viewModel.UseClipboard(new TreeListFileClipboard(tree));

		Tree.Content = tree;
	}

	// The tree keeps the icon of a row until the row changes its kind or key, and the row of a new item keeps both while its name is typed, so the tree is told to ask again when the typed name
	// brings another icon (the factory is set again, which asks for every visible row); typing within one kind of file asks for nothing.
	// The view model outlives the view, so the handler is on the controller only while the tree is in a window.
	private static void FollowNewItemIcon(TreeListView tree, ExplorerViewModel viewModel)
	{
		IconId shown = ExplorerIcons.PickNewItem(viewModel.Controller.Edit);

		void HandleStateChanged(object? sender, EventArgs e)
		{
			IconId next = ExplorerIcons.PickNewItem(viewModel.Controller.Edit);

			if (next == shown)
				return;

			shown = next;

			Func<TreeListRow, object?>? factory = tree.IconFactory;

			tree.IconFactory = factory;
		}

		tree.Loaded += (_, _) =>
		{
			shown = ExplorerIcons.PickNewItem(viewModel.Controller.Edit);
			viewModel.Controller.StateChanged -= HandleStateChanged;
			viewModel.Controller.StateChanged += HandleStateChanged;
		};

		tree.Unloaded += (_, _) => viewModel.Controller.StateChanged -= HandleStateChanged;
	}

	// Ctrl+Z and Ctrl+Y undo and redo the file operations while the tree has the focus (the text in a box that is being edited keeps its own undo).
	private void HandleTreeKeyDown(object sender, KeyEventArgs e)
	{
		if (_viewModel.Controller.Edit is not null || (Keyboard.Modifiers & ModifierKeys.Control) == 0)
			return;

		if (e.Key == Key.Z && (Keyboard.Modifiers & ModifierKeys.Shift) == 0)
		{
			_ = _viewModel.UndoAsync();
			e.Handled = true;
		}
		else if (e.Key == Key.Y || (e.Key == Key.Z && (Keyboard.Modifiers & ModifierKeys.Shift) != 0))
		{
			_ = _viewModel.RedoAsync();
			e.Handled = true;
		}
	}
}
