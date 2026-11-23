using Nickelony.Toolkit.Undo;
using Nickelony.Toolkit.Commands;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using TombIDE.ScriptingStudio.Commands;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Hosting;
using TombLib.Scripting.Wpf.Editor;
using TombLib.Workbench.Commands;
using TombLib.WPF.Services.Abstract;

namespace TombIDE.ScriptingStudio.Editing;

/// <summary>
/// The Edit and Document menus (plan T47f, T47b, T47e; parity inventory 1a and 1b): undo, redo, cut, copy, paste, select all, find, replace, expand and
/// shrink selection, go to type definition, go to implementation, and trim ending whitespace.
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
/// file has none; the language modules of phase 6 bring them). Every command acts on the active editor and says so when there is none.
/// </para>
/// <para>
/// A project-scoped slice: a startup step that registers its commands and disposes the handle with the scope. The keys are declared up front by
/// <see cref="CoreKeyBindings"/>. The Edit menu holds these commands before the navigation commands of the history, because this slice registers first.
/// </para>
/// </remarks>
internal sealed class EditCommands(CommandHost host, DocumentSession documents, ILocalizationService localization) : IStudioStartupStep, IDisposable
{
	private const string EditMenu = "Edit";
	private const string DocumentMenu = "Document";

	private IDisposable? _registration;
	private ScriptEditorView? _view;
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
		if (ReferenceEquals(_view, documents.ActiveView))
			return;

		Unbind();

		_view = documents.ActiveView;

		// The undo of an editor is the undo of the history of its document, which an edit over several files shares.
		if (_view?.DocumentUri is { } documentUri && documents.Undo.TryGetHistory(documentUri, out UndoHistory? history))
		{
			_history = history;
			_history.Changed += HandleUndoChanged;
		}

		host.RaiseStateChanged();
	}

	private void Unbind()
	{
		if (_history is not null)
			_history.Changed -= HandleUndoChanged;

		_history = null;
		_view = null;
	}

	private void HandleUndoChanged(object? sender, EventArgs e)
	{
		host.RaiseStateChanged(StudioCommandIds.EditUndo);
		host.RaiseStateChanged(StudioCommandIds.EditRedo);
	}

	private IEnumerable<CommandDescriptor> CreateCommands()
	{
		yield return CommandDescriptor
			.CreateWithoutResult(StudioCommandIds.EditUndo, CommandKind.Action, (_, _) => Run(view => ExecuteOrCall(view, ApplicationCommands.Undo, static editor => editor.Undo())))
			.WithMenuPlacement(EditMenu)
			.WithAvailability(() => NoEditorReason() ?? (_history is { CanUndo: true } ? null : localization["~TombIDE.Edit.NothingToUndo"]));

		yield return CommandDescriptor
			.CreateWithoutResult(StudioCommandIds.EditRedo, CommandKind.Action, (_, _) => Run(view => ExecuteOrCall(view, ApplicationCommands.Redo, static editor => editor.Redo())))
			.WithMenuPlacement(EditMenu)
			.WithAvailability(() => NoEditorReason() ?? (_history is { CanRedo: true } ? null : localization["~TombIDE.Edit.NothingToRedo"]));

		yield return Clipboard(StudioCommandIds.EditCut, ApplicationCommands.Cut, beginsGroup: true);
		yield return Clipboard(StudioCommandIds.EditCopy, ApplicationCommands.Copy, beginsGroup: false);
		yield return Clipboard(StudioCommandIds.EditPaste, ApplicationCommands.Paste, beginsGroup: false);

		yield return CommandDescriptor
			.CreateWithoutResult(StudioCommandIds.EditFind, CommandKind.Action, (_, _) => Run(static view => view.OpenFindBar(showReplace: false)))
			.WithMenuPlacement(EditMenu, beginsGroup: true)
			.WithAvailability(NoEditorReason);

		yield return CommandDescriptor
			.CreateWithoutResult(StudioCommandIds.EditReplace, CommandKind.Action, (_, _) => Run(static view => view.OpenFindBar(showReplace: true)))
			.WithMenuPlacement(EditMenu)
			.WithAvailability(NoEditorReason);

		yield return Clipboard(StudioCommandIds.EditSelectAll, ApplicationCommands.SelectAll, beginsGroup: true);

		yield return CommandDescriptor
			.CreateWithoutResult(StudioCommandIds.EditExpandSelection, CommandKind.Action, (_, _) => RunAsync(static view => view.ExpandSelectionAsync()))
			.WithMenuPlacement(EditMenu, beginsGroup: true)
			.WithAvailability(() => FeatureReason(static features => features.SelectionRanges is not null));

		yield return CommandDescriptor
			.CreateWithoutResult(StudioCommandIds.EditShrinkSelection, CommandKind.Action, (_, _) => Run(static view => _ = view.ShrinkSelection()))
			.WithMenuPlacement(EditMenu)
			.WithAvailability(() => FeatureReason(static features => features.SelectionRanges is not null));

		yield return CommandDescriptor
			.CreateWithoutResult(StudioCommandIds.EditGoToTypeDefinition, CommandKind.Action, (_, _) => RunAsync(static view => view.GoToTypeDefinitionAsync()))
			.WithMenuPlacement(EditMenu)
			.WithAvailability(() => FeatureReason(static features => features.TypeDefinitions is not null));

		yield return CommandDescriptor
			.CreateWithoutResult(StudioCommandIds.EditGoToImplementation, CommandKind.Action, (_, _) => RunAsync(static view => view.GoToImplementationAsync()))
			.WithMenuPlacement(EditMenu)
			.WithAvailability(() => FeatureReason(static features => features.Implementations is not null));

		// The include of a ClassicScript line, the require of a Lua line: whatever the document link provider of the language answers (F5 in WinForms).
		yield return CommandDescriptor
			.CreateWithoutResult(StudioCommandIds.EditOpenLink, CommandKind.Action, (_, _) => RunAsync(static view => view.OpenLinkAtCaretAsync()))
			.WithMenuPlacement(EditMenu)
			.WithAvailability(() => FeatureReason(static features => features.DocumentLinks is not null));

		// Reindent is the formatting provider of the language, so a language that has none (plain text) has no such command (T47e).
		yield return CommandDescriptor
			.CreateWithoutResult(StudioCommandIds.DocumentReindent, CommandKind.Action, (_, _) => RunAsync(static view => view.FormatDocumentAsync()))
			.WithMenuPlacement(DocumentMenu)
			.WithAvailability(() => FeatureReason(static features => features.Formatting is not null));

		// The whitespace at the end of the lines goes in every language, as WinForms did (T47e); the editor makes it one undo step.
		yield return CommandDescriptor
			.CreateWithoutResult(StudioCommandIds.DocumentTrimTrailingWhitespace, CommandKind.Action, (_, _) => Run(static view => view.TrimTrailingWhitespace()))
			.WithMenuPlacement(DocumentMenu)
			.WithAvailability(NoEditorReason);
	}

	private CommandDescriptor Clipboard(string id, RoutedUICommand command, bool beginsGroup)
		=> CommandDescriptor
			.CreateWithoutResult(id, CommandKind.Action, (_, _) => Run(view => Execute(view, command)))
			.WithMenuPlacement(EditMenu, beginsGroup)
			.WithAvailability(NoEditorReason);

	private Task Run(Action<ScriptEditorView> action)
	{
		if (documents.ActiveView is { } view)
			action(view);

		return Task.CompletedTask;
	}

	private async Task RunAsync(Func<ScriptEditorView, Task> action)
	{
		if (documents.ActiveView is { } view)
			await action(view).ConfigureAwait(true);
	}

	private string? NoEditorReason()
		=> documents.ActiveView is null ? localization["~TombIDE.Edit.NoEditor"] : null;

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
