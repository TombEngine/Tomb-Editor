using System;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using TombLib.Workbench.Wpf.Input;
using TombLib.WPF;

namespace TombIDE.ScriptingStudio.Languages.IrisScript.StringTable;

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
		viewModel.RowRevealed += HandleRowRevealed;
		PreviewMouseWheel += HandleMouseWheel;
		PreviewKeyDown += HandlePreviewKeyDown;

		Unloaded += (_, _) => viewModel.RowRevealed -= HandleRowRevealed;
		Loaded += (_, _) =>
		{
			viewModel.RowRevealed -= HandleRowRevealed;
			viewModel.RowRevealed += HandleRowRevealed;
		};
	}

	/// <summary>
	/// Gets a value indicating whether the keyboard focus is in the box of a cell that is being edited, where the keys of the box win over the ones of the studio.
	/// </summary>
	public bool IsEditingCell
		=> Keyboard.FocusedElement is TextBox box && IsAncestorOf(box);

	// The box of the cell that is in edit mode, with or without keyboard focus (another application may be in front), or null.
	private TextBox? GetOpenBox()
		=> RowsGrid.CurrentItem is { } item && RowsGrid.CurrentColumn?.GetCellContent(item) is TextBox box ? box : null;

	/// <summary>
	/// Reads the text of the cell that is in edit mode when it differs from the text of its row, and changes nothing.
	/// </summary>
	/// <returns>The text in the box, or <see langword="null"/> when no cell is open or the box holds the text of its row.</returns>
	public string? PeekOpenText()
		=> GetOpenBox() is { } box && RowsGrid.CurrentItem is StringTableRowViewModel row && !string.Equals(box.Text, row.Text, StringComparison.Ordinal) ? box.Text : null;

	/// <summary>
	/// Puts the text of the open cell into the document through the view model. The box stays as it is (the same box, caret, selection and focus).
	/// </summary>
	public void PushOpenText()
	{
		if (PeekOpenText() is { } text && RowsGrid.CurrentItem is StringTableRowViewModel row)
			_viewModel.CommitValue(row, text);
	}

	/// <summary>
	/// Commits the cell that is being edited to its row and leaves edit mode, as Enter does: a save that the user started writes the text. The keyboard focus stays where it was unless the
	/// box had it (Save All and Build do not move the focus out of the code tab of another group).
	/// </summary>
	public void CommitOpenEdit()
	{
		if (GetOpenBox() is not { } box)
			return;

		bool hadFocus = box.IsKeyboardFocusWithin;
		IInputElement? keyboard = Keyboard.FocusedElement;
		DependencyObject scope = FocusManager.GetFocusScope(box);
		IInputElement? logical = scope is null ? null : FocusManager.GetFocusedElement(scope);

		_ = RowsGrid.CommitEdit(DataGridEditingUnit.Cell, true);
		_ = RowsGrid.CommitEdit(DataGridEditingUnit.Row, true);

		if (hadFocus)
			return;

		// The cell took the focus on the way out; it goes back to the element that had it, which is not the box that is gone.
		if (scope is not null && logical is not null && !ReferenceEquals(logical, box) && !ReferenceEquals(FocusManager.GetFocusedElement(scope), logical))
			FocusManager.SetFocusedElement(scope, logical);

		if (keyboard is not null && !ReferenceEquals(keyboard, box) && !ReferenceEquals(Keyboard.FocusedElement, keyboard))
			_ = keyboard.Focus();
	}

	/// <summary>
	/// Drops the text of the cell that is being edited: the cell shows the value of its row again.
	/// </summary>
	public void CancelOpenEdit()
	{
		if (GetOpenBox() is null)
			return;

		_ = RowsGrid.CancelEdit(DataGridEditingUnit.Cell);
		_ = RowsGrid.CancelEdit(DataGridEditingUnit.Row);
	}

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

	// The keys of a grid editor (the WinForms editor had Enter and typing; the rest follows VS Code and Visual Studio): F2 edits the string, Ctrl+F goes to the filter,
	// Ctrl+Home and Ctrl+End go to the first and the last row, F8 and Shift+F8 to the next and the previous row with a diagnostic. Escape cancels an edit by itself.
	private void HandlePreviewKeyDown(object sender, KeyEventArgs e)
	{
		if (e.Key == Key.F && Keyboard.Modifiers == ModifierKeys.Control)
		{
			_ = FilterBox.Focus();
			FilterBox.SelectAll();
			e.Handled = true;

			return;
		}

		if (IsEditingCell || _viewModel.SelectedSection is not { } section)
			return;

		if (e.Key == Key.F2 && Keyboard.Modifiers == ModifierKeys.None && section.SelectedRow is not null)
		{
			RowsGrid.CurrentCell = new DataGridCellInfo(section.SelectedRow, RowsGrid.Columns[^1]);
			_ = RowsGrid.BeginEdit();
			e.Handled = true;
		}
		else if (e.Key is Key.Home or Key.End && Keyboard.Modifiers == ModifierKeys.Control && RowsGrid.Items.Count > 0)
		{
			SelectRow(section, (StringTableRowViewModel)RowsGrid.Items[e.Key == Key.Home ? 0 : RowsGrid.Items.Count - 1]);
			e.Handled = true;
		}
		else if (e.Key == Key.F8)
		{
			int step = Keyboard.Modifiers == ModifierKeys.Shift ? -1 : 1;
			int start = section.SelectedRow is { } selected ? RowsGrid.Items.IndexOf(selected) : -1;

			for (int i = start + step; i >= 0 && i < RowsGrid.Items.Count; i += step)
			{
				if (RowsGrid.Items[i] is StringTableRowViewModel { HasDiagnostic: true } row)
				{
					SelectRow(section, row);
					e.Handled = true;

					return;
				}
			}
		}
	}

	private void SelectRow(StringTableSectionViewModel section, StringTableRowViewModel row)
	{
		section.SelectedRow = row;
		RowsGrid.ScrollIntoView(row);
		RowsGrid.CurrentCell = new DataGridCellInfo(row, RowsGrid.Columns[^1]);
	}

	// A diagnostic that was followed from another pane: the row is selected, in view, and the string cell has the focus.
	private void HandleRowRevealed(object? sender, RowRevealedEventArgs e)
	{
		_ = Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () =>
		{
			RowsGrid.UpdateLayout();
			RowsGrid.ScrollIntoView(e.Row);
			RowsGrid.CurrentCell = new DataGridCellInfo(e.Row, RowsGrid.Columns[^1]);

			// A jump that was not asked to activate keeps the focus where it was.
			if (e.Activate)
				_ = RowsGrid.Focus();
		});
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

	// The row under the pointer is the row of the menu.
	private void HandleGridRightMouseDown(object sender, MouseButtonEventArgs e)
	{
		if ((e.OriginalSource as DependencyObject).FindVisualAncestorOrSelf<DataGridRow>() is { } row)
		{
			// The view model gets the row first, so the menu acts on it whatever the grid does with the press (it keeps a selection that is not changed by the right button).
			if (row.Item is StringTableRowViewModel model && _viewModel.SelectedSection is { } section)
				section.SelectedRow = model;

			row.IsSelected = true;
		}
	}

	// A press on the header or on the empty area under the rows opens no menu, as in the Script Catalog: Cut and Paste would act on a row that may be out of sight. The scroll bar keeps its own
	// menu, and a menu that the keyboard opens (no place of the pointer) acts on the selected row.
	private void HandleGridContextMenuOpening(object sender, ContextMenuEventArgs e)
	{
		if (e.CursorLeft < 0.0 || (e.OriginalSource as DependencyObject).FindVisualAncestorOrSelf<ScrollBar>() is not null)
			return;

		e.Handled = (e.OriginalSource as DependencyObject).FindVisualAncestorOrSelf<DataGridRow>() is null;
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
