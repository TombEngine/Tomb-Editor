#nullable enable

using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;

namespace TombIDE.ScriptingStudio.UI;

/// <summary>
/// Maps the <see cref="UICommand"/> values that have key bindings to the ids of the key-binding catalog.
/// </summary>
/// <remarks>
/// The ids are literals, not member names, so renaming a <see cref="UICommand"/> member cannot orphan a saved binding.
/// </remarks>
internal static class UICommandIds
{
	private static readonly Dictionary<UICommand, string> s_idsByCommand = new()
	{
		[UICommand.NewFile] = "NewFile",
		[UICommand.Save] = "Save",
		[UICommand.SaveAll] = "SaveAll",
		[UICommand.Build] = "Build",
		[UICommand.Exit] = "Exit",
		[UICommand.Undo] = "Undo",
		[UICommand.Redo] = "Redo",
		[UICommand.Cut] = "Cut",
		[UICommand.Copy] = "Copy",
		[UICommand.Paste] = "Paste",
		[UICommand.Find] = "Find",
		[UICommand.SelectAll] = "SelectAll",
		[UICommand.Reindent] = "Reindent",
		[UICommand.TrimWhiteSpace] = "TrimWhiteSpace",
		[UICommand.ToggleComment] = "ToggleComment",
		[UICommand.CommentOut] = "CommentOut",
		[UICommand.Uncomment] = "Uncomment",
		[UICommand.ToggleBookmark] = "ToggleBookmark",
		[UICommand.PrevBookmark] = "PrevBookmark",
		[UICommand.NextBookmark] = "NextBookmark",
		[UICommand.ClearBookmarks] = "ClearBookmarks",
		[UICommand.PrevSection] = "PrevSection",
		[UICommand.NextSection] = "NextSection",
		[UICommand.ClearString] = "ClearString",
		[UICommand.RemoveLastString] = "RemoveLastString",
		[UICommand.NavigateBack] = "NavigateBack",
		[UICommand.NavigateForward] = "NavigateForward",
		[UICommand.GoToDefinition] = "GoToDefinition",
		[UICommand.FindReferences] = "FindReferences",
		[UICommand.RenameSymbol] = "RenameSymbol",
		[UICommand.TypeFirstAvailableId] = "TypeFirstAvailableId",
		[UICommand.NewFileAtCaret] = "NewFileAtCaret",
	};

	private static readonly Dictionary<string, UICommand> s_commandsById = s_idsByCommand.ToDictionary(
		pair => pair.Value,
		pair => pair.Key,
		StringComparer.Ordinal);

	/// <summary>
	/// Returns the key-binding id of <paramref name="command"/>.
	/// </summary>
	/// <exception cref="KeyNotFoundException"><paramref name="command"/> has no key bindings.</exception>
	public static string Get(UICommand command)
		=> s_idsByCommand[command];

	/// <summary>
	/// Returns whether <paramref name="command"/> has a key-binding id, and that id.
	/// </summary>
	public static bool TryGetId(UICommand command, [NotNullWhen(true)] out string? id)
		=> s_idsByCommand.TryGetValue(command, out id);

	/// <summary>
	/// Returns whether <paramref name="id"/> names a command, and that command.
	/// </summary>
	public static bool TryGetCommand(string id, out UICommand command)
		=> s_commandsById.TryGetValue(id, out command);
}
