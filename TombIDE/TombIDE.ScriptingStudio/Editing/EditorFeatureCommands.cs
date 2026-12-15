using Nickelony.CodeKit.Editor.LineEditing;
using Nickelony.Toolkit.Commands;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Hosting;
using TombLib.Scripting.Wpf.Editor;
using TombLib.Workbench.Commands;

namespace TombIDE.ScriptingStudio.Editing;

/// <summary>
/// The editing commands of the quality-of-life slice (owner feedback 2): go to the matching bracket and the line commands (duplicate, move, delete, insert, join, sort, reverse,
/// remove duplicates, change case). The toggles of the View menu are <see cref="EditorViewCommands"/>.
/// </summary>
/// <remarks>
/// <para>
/// A line command acts on the active editor and is one undo step; it is unavailable, with the reason, while no editor is active, while the editor is read-only, and while the
/// keyboard focus is in the find box or another box of the editor (<see cref="EditorAvailability"/>). Go to Bracket changes no text, so it needs only the focus.
/// </para>
/// <para>
/// A project-scoped startup step that registers its commands and disposes the handle with the scope. The keys are declared up front by <see cref="EditorKeyBindings"/>.
/// </para>
/// </remarks>
internal sealed class EditorFeatureCommands(CommandHost host, DocumentSession documents, EditorAvailability availability) : IStudioStartupStep, IDisposable
{
	private IDisposable? _registration;
	private bool _isDisposed;

	/// <inheritdoc/>
	public StudioStage Stage => StudioStage.Commands;

	/// <inheritdoc/>
	public Task StartAsync(CancellationToken cancellationToken)
	{
		_registration = host.Register("studio.editorFeatures", CreateCommands());

		return Task.CompletedTask;
	}

	/// <inheritdoc/>
	public void Dispose()
	{
		if (_isDisposed)
			return;

		_isDisposed = true;

		_registration?.Dispose();
	}

	private IEnumerable<CommandDescriptor> CreateCommands()
	{
		yield return Create(EditorCommandIds.EditGoToBracket, view => _ = view.MoveToMatchingBracket(), availability.Text);

		// The request needs a text that can be completed into, so a read-only editor and a box of the view have none.
		yield return Create(EditorCommandIds.EditTriggerCompletion, view => _ = view.RequestCompletionAsync(), availability.Edit);

		yield return Lines(EditorCommandIds.EditDuplicateLineUp, LineEditKind.DuplicateLinesUp);
		yield return Lines(EditorCommandIds.EditDuplicateLineDown, LineEditKind.DuplicateLinesDown);
		yield return Lines(EditorCommandIds.EditMoveLineUp, LineEditKind.MoveLinesUp);
		yield return Lines(EditorCommandIds.EditMoveLineDown, LineEditKind.MoveLinesDown);
		yield return Lines(EditorCommandIds.EditDeleteLine, LineEditKind.DeleteLines);
		yield return Lines(EditorCommandIds.EditInsertLineBelow, LineEditKind.InsertLineBelow);
		yield return Lines(EditorCommandIds.EditInsertLineAbove, LineEditKind.InsertLineAbove);
		yield return Lines(EditorCommandIds.EditJoinLines, LineEditKind.JoinLines);
		yield return Lines(EditorCommandIds.EditSortLinesAscending, LineEditKind.SortLinesAscending);
		yield return Lines(EditorCommandIds.EditSortLinesDescending, LineEditKind.SortLinesDescending);
		yield return Lines(EditorCommandIds.EditReverseLines, LineEditKind.ReverseLines);
		yield return Lines(EditorCommandIds.EditRemoveDuplicateLines, LineEditKind.RemoveDuplicateLines);
		yield return Lines(EditorCommandIds.EditToggleCase, LineEditKind.ToggleCase);
	}

	private CommandDescriptor Create(string id, Action<ScriptEditorView> run, Func<string?> unavailableReason)
		=> CommandDescriptor
			.CreateWithoutResult(id, CommandKind.Action, (_, _) => Run(run))
			.WithAvailability(unavailableReason);

	// A line command changes the text, so it needs an editor that can be changed, and the focus in the text.
	private CommandDescriptor Lines(string id, LineEditKind kind)
		=> Create(id, view => _ = view.EditLines(kind), availability.Edit);

	private Task Run(Action<ScriptEditorView> action)
	{
		if (documents.ActiveView is { } view)
			action(view);

		return Task.CompletedTask;
	}
}
