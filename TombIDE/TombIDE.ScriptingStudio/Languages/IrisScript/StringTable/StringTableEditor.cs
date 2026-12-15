using Nickelony.CodeKit.Documents.Views.Coordination;
using Nickelony.Toolkit.LocalPaths;
using System;
using System.Windows;
using TombIDE.ScriptingStudio.Documents;
using TombLib.Scripting.Wpf.Editor;

namespace TombIDE.ScriptingStudio.Languages.IrisScript.StringTable;

/// <summary>
/// The string table in a tab (plan phase 6, string table editor): the grid, its view of the document, and the record of its changes in the history.
/// </summary>
/// <remarks>
/// <para>
/// The editor is the <see cref="IStudioEditor"/> of a tab, so the documents core lists, saves, restores and closes it like any other tab; it has no text
/// view, so the Edit commands that need text are unavailable for it, and the ones that do not (undo, redo, the clipboard) reach it through the history
/// of the document and the focused grid.
/// </para>
/// </remarks>
internal sealed class StringTableEditor : IStudioEditor
{
	private readonly IDocumentViewCoordinator _coordinator;
	private readonly StringTableDocumentView _document;
	private readonly StringTableHistory _history;
	private readonly StringTableViewModel _viewModel;
	private readonly StringTableEditorView _view;

	private bool _isDisposed;

	/// <summary>
	/// Initializes a new instance of the <see cref="StringTableEditor"/> class.
	/// </summary>
	/// <param name="coordinator">The coordinator the view is attached to.</param>
	/// <param name="document">The view of the document.</param>
	/// <param name="history">The record of the changes.</param>
	/// <param name="viewModel">The view model.</param>
	public StringTableEditor(IDocumentViewCoordinator coordinator, StringTableDocumentView document, StringTableHistory history, StringTableViewModel viewModel)
	{
		_coordinator = coordinator;
		_document = document;
		_history = history;
		_viewModel = viewModel;
		_view = new StringTableEditorView(viewModel);
	}

	/// <inheritdoc/>
	public string EditorId => TombLib.Scripting.IrisScript.IrisScriptLanguage.StringTableEditorId;

	/// <inheritdoc/>
	public UIElement Element => _view;

	/// <inheritdoc/>
	public DocumentUri? DocumentUri => _document.DocumentUri;

	/// <inheritdoc/>
	public ScriptEditorView? TextView => null;

	/// <inheritdoc/>
	public string? TabSuffix => _viewModel.TabSuffix;

	/// <inheritdoc/>
	public bool HasPendingEdits => _document.HasPendingEdits || _view.PeekOpenText() is not null;

	/// <inheritdoc/>
	public void CommitInput()
		=> _view.CommitOpenEdit();

	/// <inheritdoc/>
	public void PushInput()
		=> _view.PushOpenText();

	/// <inheritdoc/>
	public void CancelInput()
		=> _view.CancelOpenEdit();

	/// <inheritdoc/>
	public bool IsTextInputActive => _view.IsEditingCell;

	/// <inheritdoc/>
	public bool Reveal(int line, int column, bool activate = true)
		=> _viewModel.TryReveal(line, activate);

	/// <summary>
	/// Gets the view model, for the commands of the module.
	/// </summary>
	public StringTableViewModel ViewModel => _viewModel;

	/// <inheritdoc/>
	public void Dispose()
	{
		if (_isDisposed)
			return;

		_isDisposed = true;

		_viewModel.Dispose();
		_history.Dispose();

		_coordinator.DetachView(_document);
		_document.Dispose();
	}
}
