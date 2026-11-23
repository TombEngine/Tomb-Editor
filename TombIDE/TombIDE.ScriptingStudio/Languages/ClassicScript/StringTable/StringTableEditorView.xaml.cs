using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using TombLib.Workbench.Wpf.Input;

namespace TombIDE.ScriptingStudio.Languages.ClassicScript.StringTable;

/// <summary>
/// The string table grid. The view model owns the rows and the commands; this class wires the keys that belong to the grid, the clipboard of a whole cell, the
/// zoom of the wheel, and the new line of a cell that is being edited.
/// </summary>
internal sealed partial class StringTableEditorView : UserControl
{
	private readonly StringTableViewModel _viewModel;

	/// <summary>
	/// Initializes a new instance of the <see cref="StringTableEditorView"/> class.
	/// </summary>
	/// <param name="viewModel">The view model.</param>
	public StringTableEditorView(StringTableViewModel viewModel)
	{
		_viewModel = viewModel;

		InitializeComponent();

		DataContext = viewModel;

		// The grid is an editor for the key dispatch: the keys of the editor tier (undo, redo, the clipboard) reach the studio from it.
		EditorKeyScope.SetIsEditor(this, true);

		// The shortcuts of the grid work while the focus is inside it, and nowhere else.
		InputBindings.Add(new KeyBinding(viewModel.PreviousSectionCommand, Key.Left, ModifierKeys.Control));
		InputBindings.Add(new KeyBinding(viewModel.NextSectionCommand, Key.Right, ModifierKeys.Control));
		InputBindings.Add(new KeyBinding(viewModel.ClearStringCommand, Key.Delete, ModifierKeys.None));
		InputBindings.Add(new KeyBinding(viewModel.RemoveLastStringCommand, Key.Delete, ModifierKeys.Control));

		// A cell that is not being edited cuts, copies and pastes its whole string; the box of a cell in edit mode answers these first.
		CommandBindings.Add(new CommandBinding(ApplicationCommands.Copy, HandleCopy, HandleCanCopy));
		CommandBindings.Add(new CommandBinding(ApplicationCommands.Cut, HandleCut, HandleCanEdit));
		CommandBindings.Add(new CommandBinding(ApplicationCommands.Paste, HandlePaste, HandleCanPaste));

		viewModel.PropertyChanged += HandleViewModelPropertyChanged;
		PreviewMouseWheel += HandleMouseWheel;
	}

	/// <summary>
	/// Gets a value indicating whether the keyboard focus is in the box of a cell that is being edited, where the keys of the box win over the ones of the studio.
	/// </summary>
	public bool IsEditingCell
		=> Keyboard.FocusedElement is TextBox box && IsAncestorOf(box);

	private void HandleViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
	{
		if (e.PropertyName == nameof(StringTableViewModel.Zoom))
			ZoomHost.LayoutTransform = new ScaleTransform(_viewModel.Zoom, _viewModel.Zoom);
	}

	private void HandleMouseWheel(object sender, MouseWheelEventArgs e)
	{
		if (Keyboard.Modifiers != ModifierKeys.Control)
			return;

		if (e.Delta > 0)
			_viewModel.ZoomInCommand.Execute(null);
		else
			_viewModel.ZoomOutCommand.Execute(null);

		e.Handled = true;
	}

	// Enter commits a cell; Ctrl+Enter and Shift+Enter put a line break in it.
	private void HandleEditKeyDown(object sender, KeyEventArgs e)
	{
		if (e.Key != Key.Enter || sender is not TextBox box || (Keyboard.Modifiers & (ModifierKeys.Control | ModifierKeys.Shift)) == ModifierKeys.None)
			return;

		int caret = box.SelectionStart;

		box.SelectedText = "\n";
		box.SelectionStart = caret + 1;
		box.SelectionLength = 0;

		e.Handled = true;
	}

	private void HandleCanCopy(object sender, CanExecuteRoutedEventArgs e)
	{
		e.CanExecute = _viewModel.SelectedSection?.SelectedRow is not null;
		e.Handled = true;
	}

	private void HandleCanEdit(object sender, CanExecuteRoutedEventArgs e)
	{
		e.CanExecute = !_viewModel.IsReadOnly && _viewModel.SelectedSection?.SelectedRow is not null;
		e.Handled = true;
	}

	private void HandleCanPaste(object sender, CanExecuteRoutedEventArgs e)
	{
		e.CanExecute = !_viewModel.IsReadOnly && _viewModel.SelectedSection?.SelectedRow is not null && Clipboard.ContainsText();
		e.Handled = true;
	}

	private void HandleCopy(object sender, ExecutedRoutedEventArgs e)
	{
		if (_viewModel.SelectedSection?.SelectedRow is { } row)
			Clipboard.SetText(row.Text);

		e.Handled = true;
	}

	// Cut copies the string and empties the cell, which becomes NULL, as in the old editor.
	private void HandleCut(object sender, ExecutedRoutedEventArgs e)
	{
		HandleCopy(sender, e);
		_viewModel.ClearStringCommand.Execute(null);
	}

	private void HandlePaste(object sender, ExecutedRoutedEventArgs e)
	{
		if (_viewModel.SelectedSection?.SelectedRow is { } row)
			row.Text = Clipboard.GetText();

		e.Handled = true;
	}
}
