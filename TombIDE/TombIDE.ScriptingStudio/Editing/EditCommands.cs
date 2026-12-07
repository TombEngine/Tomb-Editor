using Nickelony.Toolkit.Commands;
using Nickelony.Toolkit.Undo;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using TombIDE.ScriptingStudio.Commands;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Features.References;
using TombIDE.ScriptingStudio.Hosting;
using TombLib.Scripting.Editing;
using TombLib.Scripting.Languages;
using TombLib.Scripting.Wpf.Editor;
using TombLib.Workbench.Commands;
using TombLib.WPF.Services.Abstract;

namespace TombIDE.ScriptingStudio.Editing;

/// <summary>
/// The commands of the Edit, Selection and Go menus (plan T47f, T47b, T47e; parity inventory 1a and 1b): undo, redo, cut, copy, paste, select all, find, replace, expand and
/// shrink selection, go to definition, type definition and implementation, format, comment and trim trailing whitespace. The menus are the rows of <see cref="StudioMenuTable"/>.
/// </summary>
/// <remarks>
/// <para>
/// Cut, copy, paste, select all, undo and redo are the routed commands of Windows (<see cref="ApplicationCommands"/>), executed on the control that has the
/// keyboard focus inside the active editor (the text area, or the box of the find bar), so a key, a menu item and the palette do what the control itself
/// does, and the find bar keeps its own undo. Undo and redo of the text area reach the undo history of the document (the recorder of the session replaced
/// the bindings of the editor). Go to line is the palette command <c>palette.line</c> (Ctrl+G), which the workbench declares.
/// </para>
/// <para>
/// A command that needs a language feature is unavailable, with the reason, while the language of the active document has no provider for it (a plain text
/// file has none; the language modules of phase 6 bring them); the menus hide it for such a document (<c>WithSupport</c>) and dim it only for what is wrong now. Every command acts on the active editor and says so when there is none.
/// </para>
/// <para>
/// A project-scoped slice: a startup step that registers its commands and disposes the handle with the scope. The keys are declared up front by
/// <see cref="CoreKeyBindings"/>.
/// </para>
/// </remarks>
internal sealed class EditCommands(CommandHost host, DocumentSession documents, ILocalizationService localization, IEnumerable<IDefinitionFallback> fallbacks, EditorAvailability availability, ReferencesViewModel references) : IStudioStartupStep, IDisposable
{
	private const string MainToolbar = "Main";
	private const string DocumentToolbar = "Document";

	private IDisposable? _registration;
	private IStudioEditor? _editor;
	private UndoHistory? _history;
	private bool _isDisposed;

	/// <inheritdoc/>
	public StudioStage Stage => StudioStage.Commands;

	/// <inheritdoc/>
	public Task StartAsync(CancellationToken cancellationToken)
	{
		_registration = host.Register("studio.edit", CreateCommands());

		documents.ActiveViewChanged += HandleActiveViewChanged;
		Bind();

		return Task.CompletedTask;
	}

	/// <inheritdoc/>
	public void Dispose()
	{
		if (_isDisposed)
			return;

		_isDisposed = true;

		documents.ActiveViewChanged -= HandleActiveViewChanged;
		Unbind();
		_registration?.Dispose();
	}

	private void HandleActiveViewChanged(object? sender, EventArgs e)
		=> Bind();

	private void Bind()
	{
		if (ReferenceEquals(_editor, documents.ActiveEditor))
			return;

		Unbind();

		_editor = documents.ActiveEditor;

		// The undo of an editor is the undo of the history of its document, which an edit over several files shares.
		if (_editor?.DocumentUri is { } documentUri && documents.Undo.TryGetHistory(documentUri, out UndoHistory? history))
		{
			_history = history;
			_history.Changed += HandleUndoChanged;
		}

		host.RaiseCommandStateChanged();
	}

	private void Unbind()
	{
		if (_history is not null)
			_history.Changed -= HandleUndoChanged;

		_history = null;
		_editor = null;
	}

	private void HandleUndoChanged(object? sender, EventArgs e)
	{
		host.RaiseCommandStateChanged(StudioCommandIds.EditUndo);
		host.RaiseCommandStateChanged(StudioCommandIds.EditRedo);
	}

	private IEnumerable<CommandDescriptor> CreateCommands()
	{
		yield return CommandDescriptor
			.CreateWithoutResult(StudioCommandIds.EditUndo, CommandKind.Action, (_, _) => UndoAsync())
			.WithToolbarPlacement(MainToolbar, beginsGroup: true)
			.WithIcon("General/undo")
			.WithAvailability(() => NoDocumentReason() ?? (_history is { CanUndo: true } ? null : localization["~TombIDE.Edit.NothingToUndo"]));

		yield return CommandDescriptor
			.CreateWithoutResult(StudioCommandIds.EditRedo, CommandKind.Action, (_, _) => RedoAsync())
			.WithToolbarPlacement(MainToolbar)
			.WithIcon("General/redo")
			.WithAvailability(() => NoDocumentReason() ?? (_history is { CanRedo: true } ? null : localization["~TombIDE.Edit.NothingToRedo"]));

		yield return Clipboard(StudioCommandIds.EditCut, ApplicationCommands.Cut).WithToolbarPlacement(MainToolbar, beginsGroup: true).WithIcon("Actions/cut");
		yield return Clipboard(StudioCommandIds.EditCopy, ApplicationCommands.Copy).WithToolbarPlacement(MainToolbar).WithIcon("General/copy");
		yield return Clipboard(StudioCommandIds.EditPaste, ApplicationCommands.Paste).WithToolbarPlacement(MainToolbar).WithIcon("General/paste");

		yield return CommandDescriptor
			.CreateWithoutResult(StudioCommandIds.EditFind, CommandKind.Action, (_, _) => Run(static view => view.OpenFindBar(showReplace: false)))
			.WithIcon("General/search")
			.WithAvailability(NoEditorReason);

		yield return CommandDescriptor
			.CreateWithoutResult(StudioCommandIds.EditReplace, CommandKind.Action, (_, _) => Run(static view => view.OpenFindBar(showReplace: true)))
			.WithIcon("General/Find-and-replace")
			.WithAvailability(NoEditorReason);

		// F3 with the bar closed opens it (there is no search to repeat yet).
		yield return CommandDescriptor
			.CreateWithoutResult(StudioCommandIds.EditFindNext, CommandKind.Action, (_, _) => RunAsync(static view => FindStepAsync(view, forward: true)))
			.WithIcon("General/ArrowDown")
			.WithAvailability(NoEditorReason);

		yield return CommandDescriptor
			.CreateWithoutResult(StudioCommandIds.EditFindPrevious, CommandKind.Action, (_, _) => RunAsync(static view => FindStepAsync(view, forward: false)))
			.WithIcon("General/ArrowUp")
			.WithAvailability(NoEditorReason);

		// Lists the matches of the scope of the find widget in the Find in Files pane (Alt+Enter; the widget opens when it is closed, seeded as Ctrl+F seeds it).
		yield return CommandDescriptor
			.CreateWithoutResult(StudioCommandIds.EditFindAll, CommandKind.Action, (_, _) => RunAsync(static view => view.FindBar.FindAllAsync()))
			.WithAvailability(NoEditorReason);

		yield return Clipboard(StudioCommandIds.EditSelectAll, ApplicationCommands.SelectAll);

		yield return CommandDescriptor
			.CreateWithoutResult(StudioCommandIds.EditExpandSelection, CommandKind.Action, (_, _) => RunAsync(static view => view.ExpandSelectionAsync()))
			.WithSupport(() => Supports(static features => features.SelectionRanges is not null))
			.WithAvailability(() => FeatureReason(static features => features.SelectionRanges is not null));

		yield return CommandDescriptor
			.CreateWithoutResult(StudioCommandIds.EditShrinkSelection, CommandKind.Action, (_, _) => Run(static view => _ = view.ShrinkSelection()))
			.WithSupport(() => Supports(static features => features.SelectionRanges is not null))
			.WithAvailability(() => FeatureReason(static features => features.SelectionRanges is not null));

		// F12: the definition when the language has one at the caret, else what a fallback of a slice offers (the Script Catalog entry of an IrisScript command).
		yield return CommandDescriptor
			.CreateWithoutResult(StudioCommandIds.EditGoToDefinition, CommandKind.Action, (_, _) => RunAsync(GoToDefinitionAsync))
			.WithSupport(SupportsGoToDefinition)
			.WithAvailability(GoToDefinitionReason);

		yield return CommandDescriptor
			.CreateWithoutResult(StudioCommandIds.EditGoToTypeDefinition, CommandKind.Action, (_, _) => RunAsync(static view => view.GoToTypeDefinitionAsync()))
			.WithSupport(() => Supports(static features => features.TypeDefinitions is not null))
			.WithAvailability(() => FeatureReason(static features => features.TypeDefinitions is not null));

		yield return CommandDescriptor
			.CreateWithoutResult(StudioCommandIds.EditGoToImplementation, CommandKind.Action, (_, _) => RunAsync(GoToImplementationAsync))
			.WithSupport(() => Supports(static features => features.Implementations is not null))
			.WithAvailability(() => FeatureReason(static features => features.Implementations is not null));

		// The include of an IrisScript line, the require of a Lua line: whatever the document link provider of the language answers (F5 in WinForms).
		yield return CommandDescriptor
			.CreateWithoutResult(StudioCommandIds.EditOpenLink, CommandKind.Action, (_, _) => RunAsync(static view => view.OpenLinkAtCaretAsync()))
			.WithSupport(() => Supports(static features => features.DocumentLinks is not null))
			.WithAvailability(() => FeatureReason(static features => features.DocumentLinks is not null));

		// Reindent is the formatting provider of the language, so a language that has none (plain text) has no such command (T47e). It changes the text, so a read-only editor and the
		// find box refuse it (EditorAvailability).
		yield return CommandDescriptor
			.CreateWithoutResult(StudioCommandIds.DocumentReindent, CommandKind.Action, (_, _) => RunAsync(static view => view.FormatDocumentAsync()))
			.WithSupport(() => Supports(static features => features.Formatting is not null))
			.WithAvailability(() => availability.Edit() ?? FeatureReason(static features => features.Formatting is not null));

		// The whitespace at the end of the lines goes in every language, as WinForms did (T47e); the editor makes it one undo step. A read-only editor keeps its text.
		yield return CommandDescriptor
			.CreateWithoutResult(StudioCommandIds.DocumentTrimTrailingWhitespace, CommandKind.Action, (_, _) => Run(static view => view.TrimTrailingWhitespace()))
			.WithAvailability(availability.Edit);

		// The line comment of the language configuration; a plain text file has none, so the commands say so (WinForms listed them for the script languages only).
		yield return CommandDescriptor
			.CreateWithoutResult(StudioCommandIds.DocumentCommentLines, CommandKind.Action, (_, _) => Run(static view => view.CommentLines()))
			.WithSupport(SupportsComments)
			.WithToolbarPlacement(DocumentToolbar, beginsGroup: true)
			.WithIcon("Misc/script-comment")
			.WithAvailability(CommentReason);

		yield return CommandDescriptor
			.CreateWithoutResult(StudioCommandIds.DocumentUncommentLines, CommandKind.Action, (_, _) => Run(static view => view.UncommentLines()))
			.WithSupport(SupportsComments)
			.WithToolbarPlacement(DocumentToolbar)
			.WithIcon("Misc/script-uncomment")
			.WithAvailability(CommentReason);

		yield return CommandDescriptor
			.CreateWithoutResult(StudioCommandIds.EditToggleBookmark, CommandKind.Action, (_, _) => Run(static view => view.ToggleBookmark()))
			.WithToolbarPlacement(DocumentToolbar, beginsGroup: true)
			.WithIcon("Misc/script-bookmark")
			.WithAvailability(NoEditorReason);

		yield return CommandDescriptor
			.CreateWithoutResult(StudioCommandIds.EditPreviousBookmark, CommandKind.Action, (_, _) => Run(static view => _ = view.GoToPreviousBookmark()))
			.WithToolbarPlacement(DocumentToolbar)
			.WithIcon("Misc/script-prevbookmark")
			.WithAvailability(NoEditorReason);

		yield return CommandDescriptor
			.CreateWithoutResult(StudioCommandIds.EditNextBookmark, CommandKind.Action, (_, _) => Run(static view => _ = view.GoToNextBookmark()))
			.WithToolbarPlacement(DocumentToolbar)
			.WithIcon("Misc/script-nextbookmark")
			.WithAvailability(NoEditorReason);

		yield return CommandDescriptor
			.CreateWithoutResult(StudioCommandIds.EditClearBookmarks, CommandKind.Action, (_, _) => RunAsync(static view => view.ClearBookmarksAsync()))
			.WithToolbarPlacement(DocumentToolbar)
			.WithIcon("Misc/script-clearbookmarks")
			.WithAvailability(NoEditorReason);
	}

	private CommandDescriptor Clipboard(string id, RoutedUICommand command)
		=> CommandDescriptor
			.CreateWithoutResult(id, CommandKind.Action, (_, _) => RunClipboard(command))
			.WithAvailability(NoDocumentReason);

	// The undo of the text area goes through its own engine (the recorder of the session routes it to the history); the undo of any other editor, and of a
	// find bar, goes to the history of the document or the routed command.
	private async Task UndoAsync()
	{
		if (documents.ActiveView is { } view)
			ExecuteOrCall(view, ApplicationCommands.Undo, static editor => editor.Undo());
		else if (_history is not null)
			_ = await documents.Undo.UndoAsync(_history).ConfigureAwait(true);
	}

	private async Task RedoAsync()
	{
		if (documents.ActiveView is { } view)
			ExecuteOrCall(view, ApplicationCommands.Redo, static editor => editor.Redo());
		else if (_history is not null)
			_ = await documents.Undo.RedoAsync(_history).ConfigureAwait(true);
	}

	// The clipboard commands run on the control with the focus inside the active editor, whatever kind of editor it is.
	private Task RunClipboard(RoutedUICommand command)
	{
		if (documents.ActiveView is { } view)
		{
			Execute(view, command);
		}
		else if (documents.ActiveEditor is { } editor)
		{
			IInputElement target = Keyboard.FocusedElement is DependencyObject focused && IsInside(focused, editor.Element) ? (IInputElement)focused : editor.Element;

			if (command.CanExecute(null, target))
				command.Execute(null, target);
		}

		return Task.CompletedTask;
	}

	// A scope that spans documents goes on in the next document when no match follows in this one, so the step is awaited.
	private static async Task FindStepAsync(ScriptEditorView view, bool forward)
	{
		if (view.FindBar.Visibility != Visibility.Visible)
		{
			view.OpenFindBar(showReplace: false);

			return;
		}

		_ = await (forward ? view.FindBar.FindNextAsync() : view.FindBar.FindPreviousAsync()).ConfigureAwait(true);
	}

	private Task Run(Action<ScriptEditorView> action)
	{
		if (documents.ActiveView is { } view)
			action(view);

		return Task.CompletedTask;
	}

	private async Task GoToDefinitionAsync(ScriptEditorView view)
	{
		if (view.Features?.Definitions is not null && await view.GoToDefinitionAsync().ConfigureAwait(true))
			return;

		foreach (IDefinitionFallback fallback in fallbacks)
		{
			if (fallback.CanServe(view) && await fallback.GoToAsync(view).ConfigureAwait(true))
				return;
		}
	}

	private string? GoToDefinitionReason()
		=> NoEditorReason() ?? (documents.ActiveView is { } view && (view.Features?.Definitions is not null || fallbacks.Any(fallback => fallback.CanServe(view))) ? null : localization["~TombIDE.Edit.NoLanguageFeature"]);

	// One implementation is gone to; several (or one that could not be reached) are listed in the pane of the references, which the user picks from.
	private async Task GoToImplementationAsync(ScriptEditorView view)
	{
		ImplementationResult result = await view.GoToImplementationAsync().ConfigureAwait(true);

		if (!result.Navigated && result.Locations.Count > 0)
			await references.ShowImplementationsAsync(view, result.Locations).ConfigureAwait(true);
	}

	private async Task RunAsync(Func<ScriptEditorView, Task> action)
	{
		if (documents.ActiveView is { } view)
			await action(view).ConfigureAwait(true);
	}

	private string? NoEditorReason()
		=> documents.ActiveView is null ? localization["~TombIDE.Edit.NoEditor"] : null;

	// The commands that every editor has (undo, redo, the clipboard): unavailable while a box of the editor takes the keys, so the box keeps its own.
	private string? NoDocumentReason()
		=> documents.ActiveEditor is not { } editor ? localization["~TombIDE.Edit.NoEditor"] : editor.IsTextInputActive ? localization["~TombIDE.Edit.CellEditing"] : null;

	// What the language of the active document can never do is hidden from the menus; with no script editor open (none, or a string table) nothing is hidden, and the commands are dimmed with their reason.
	private bool Supports(Func<TombLib.Scripting.Languages.LanguageFeatures, bool> has)
		=> documents.ActiveView is not { } view || (view.Features is { } features && has(features));

	private bool SupportsGoToDefinition()
		=> documents.ActiveView is not { } view || view.Features?.Definitions is not null || fallbacks.Any(fallback => fallback.CanServe(view));

	private bool SupportsComments()
		=> documents.ActiveView?.ScriptLanguage is not PlainTextLanguage;

	private string? CommentReason()
		=> NoEditorReason() ?? (documents.ActiveView?.ScriptLanguage is PlainTextLanguage ? localization["~TombIDE.Edit.NoLanguageFeature"] : null);

	private string? FeatureReason(Func<TombLib.Scripting.Languages.LanguageFeatures, bool> has)
		=> NoEditorReason() ?? (documents.ActiveView?.Features is { } features && has(features) ? null : localization["~TombIDE.Edit.NoLanguageFeature"]);

	// The control with the keyboard focus inside the editor (the text area, the box of the find bar), or the text area when the focus is elsewhere.
	private static IInputElement TargetOf(ScriptEditorView view)
		=> Keyboard.FocusedElement is DependencyObject focused && IsInside(focused, view) ? (IInputElement)focused : view.Editor.TextArea;

	private static bool IsInside(DependencyObject element, DependencyObject ancestor)
	{
		for (DependencyObject? current = element; current is not null; current = current is System.Windows.Media.Visual or System.Windows.Media.Media3D.Visual3D ? System.Windows.Media.VisualTreeHelper.GetParent(current) : LogicalTreeHelper.GetParent(current))
		{
			if (ReferenceEquals(current, ancestor))
				return true;
		}

		return false;
	}

	private static void Execute(ScriptEditorView view, RoutedUICommand command)
	{
		IInputElement target = TargetOf(view);

		if (command.CanExecute(null, target))
			command.Execute(null, target);
	}

	// The text area of the editor undoes through its own engine; another control (the find bar) through the routed command.
	private static void ExecuteOrCall(ScriptEditorView view, RoutedUICommand command, Action<ICSharpCode.AvalonEdit.TextEditor> call)
	{
		if (ReferenceEquals(TargetOf(view), view.Editor.TextArea))
			call(view.Editor);
		else
			Execute(view, command);
	}
}
