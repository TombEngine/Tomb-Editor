using Nickelony.Toolkit.Commands.Surface;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Controls;
using System.Windows.Input;
using TombIDE.ScriptingStudio.Commands;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Hosting;
using TombLib.Scripting.Languages;
using TombLib.Scripting.Wpf.Editor;
using TombLib.Workbench.Palette;

namespace TombIDE.ScriptingStudio.Editing;

/// <summary>
/// Where a language module adds entries to the context menu of the text editor of its files.
/// </summary>
public interface IStudioEditorMenus
{
	/// <summary>
	/// Adds a group of commands to the context menu of the editors of one language, after the entries of every editor.
	/// </summary>
	/// <param name="language">The language whose editors show the group.</param>
	/// <param name="commandIds">The ids of the commands of the group, in order.</param>
	/// <returns>The registration; disposing it takes the group out of the menus.</returns>
	IDisposable Add(ScriptLanguageId language, IReadOnlyList<string> commandIds);
}

/// <summary>
/// The context menu of the text editors (in the order of Visual Studio Code): the navigation of the language, rename and format, cut, copy and
/// paste, the comment commands, the bookmark and the lookup in the catalog, the groups that the module of the language of the file added, and the command palette.
/// </summary>
/// <remarks>
/// <para>
/// The menu is the surface of the workbench: the entries are command ids, so a title, a key and the availability come from the command and cannot differ from
/// the menus and the palette. It is built each time it opens, so a file that moved to another language shows the entries of the new one. A right-click
/// with no selection moves the caret to the place that was clicked, as in WinForms. The service belongs to the UI thread.
/// </para>
/// </remarks>
internal sealed class EditorContextMenus(DocumentSession documents) : IStudioEditorMenus, IDisposable
{
	// The order of Visual Studio Code. A command that the language of the file can never run (Go to Type Definition for a script that has none) is hidden by the menu, with its divider,
	// so the one list serves every language.
	private static readonly string[] s_navigation = [StudioCommandIds.EditGoToDefinition, StudioCommandIds.EditGoToTypeDefinition, StudioCommandIds.EditGoToImplementation, StudioCommandIds.EditFindReferences];
	private static readonly string[] s_refactor = [StudioCommandIds.EditRename, StudioCommandIds.DocumentReindent];
	private static readonly string[] s_clipboard = [StudioCommandIds.EditCut, StudioCommandIds.EditCopy, StudioCommandIds.EditPaste];
	private static readonly string[] s_comments = [StudioCommandIds.DocumentCommentLines, StudioCommandIds.DocumentUncommentLines];
	private static readonly string[] s_bookmark = [StudioCommandIds.EditToggleBookmark, StudioCommandIds.EditLookUpInCatalog];
	private static readonly string[] s_palette = [PaletteModes.Commands.CommandId];

	private readonly List<Group> _groups = [];

	private Func<Func<IReadOnlyList<ContextMenuEntry>>, ContextMenu>? _create;

	/// <summary>
	/// Raised when the menu of an editor opens, after its entries were written.
	/// </summary>
	public event EventHandler<StudioEditorMenuEventArgs>? Opening;

	/// <summary>
	/// Starts giving every text editor its context menu.
	/// </summary>
	/// <param name="create">Makes a context menu over a function that lists its entries, which the surface of the workbench does.</param>
	public void Attach(Func<Func<IReadOnlyList<ContextMenuEntry>>, ContextMenu> create)
	{
		_create = create;

		documents.ViewOpened += HandleViewOpened;

		foreach (ScriptEditorView view in documents.Views)
			Apply(view);
	}

	/// <inheritdoc/>
	public IDisposable Add(ScriptLanguageId language, IReadOnlyList<string> commandIds)
	{
		var group = new Group(language, [.. commandIds]);

		_groups.Add(group);

		return new Handle(this, group);
	}

	/// <summary>
	/// Lists the entries of the menu of an editor.
	/// </summary>
	/// <param name="view">The editor.</param>
	/// <returns>The entries, in order, with a separator between the groups.</returns>
	public IReadOnlyList<ContextMenuEntry> EntriesOf(ScriptEditorView view)
		=> [.. CommandIdsOf(view).Select(static id => id is null ? ContextMenuEntry.Separator : ContextMenuEntry.ForCommand(id))];

	/// <summary>
	/// Lists the commands of the menu of an editor.
	/// </summary>
	/// <param name="view">The editor.</param>
	/// <returns>The ids of the commands in order, with <see langword="null"/> for a separator between the groups.</returns>
	public IReadOnlyList<string?> CommandIdsOf(ScriptEditorView view)
	{
		var sections = new List<IReadOnlyList<string>> { s_navigation, s_refactor, s_clipboard, s_comments, s_bookmark };

		sections.AddRange(_groups.Where(group => group.Language == view.ScriptLanguage.Id).Select(static group => group.CommandIds));
		sections.Add(s_palette);

		var ids = new List<string?>();

		foreach (IReadOnlyList<string> section in sections)
		{
			if (ids.Count > 0)
				ids.Add(null);

			ids.AddRange(section);
		}

		return ids;
	}

	/// <inheritdoc/>
	public void Dispose()
		=> documents.ViewOpened -= HandleViewOpened;

	private void HandleViewOpened(object? sender, DocumentViewEventArgs e)
		=> Apply(e.View);

	private void Apply(ScriptEditorView view)
	{
		if (_create is null)
			return;

		ContextMenu menu = _create(() => EntriesOf(view));

		menu.Opened += (_, _) => Opening?.Invoke(this, new StudioEditorMenuEventArgs(menu));
		view.Editor.ContextMenu = menu;
		view.Editor.TextArea.PreviewMouseRightButtonDown += (_, e) => MoveCaretToMouse(view, e);
	}

	// WinForms moved the caret under the mouse when there was no selection, so the commands of the menu act where the user pointed.
	private static void MoveCaretToMouse(ScriptEditorView view, MouseButtonEventArgs e)
	{
		if (view.Editor.SelectionLength > 0 || view.Editor.GetPositionFromPoint(e.GetPosition(view.Editor)) is not { } position)
			return;

		view.Editor.TextArea.Caret.Position = position;
	}

	private sealed record Group(ScriptLanguageId Language, IReadOnlyList<string> CommandIds);

	private sealed class Handle(EditorContextMenus owner, Group group) : IDisposable
	{
		public void Dispose()
			=> _ = owner._groups.Remove(group);
	}
}
