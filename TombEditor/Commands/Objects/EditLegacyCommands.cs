#nullable enable

using System;
using TombEditor.Commands.CopyPaste;
using TombEditor.Commands.Navigation;

namespace TombEditor.Commands.Objects;

/// <summary>
/// The entries of the legacy commands of the type <see cref="CommandType.Edit"/> in the legacy table. The family is split among four groups, and each body lives with the group that claims it:
/// Cut, Copy and Paste with the Clipboard group (<see cref="ClipboardLegacyCommands"/>); Delete, Select all, the deletes of every object, trigger or light of the selected rooms, the delete of the
/// missing objects and the search and replace of objects with the Objects group (<see cref="ObjectLegacyCommands"/>), which owns most of the family and so holds the block; the event set editors
/// with the Volumes group; Search and the widening of a half selection with the Navigation group (<see cref="NavigationLegacyCommands"/>).
/// </summary>
/// <remarks>
/// A command whose whole body is one call of <see cref="EditorActions"/> has no method: its entry makes that call. The body of Search opens the search window of a feature slice, which the command
/// groups do not reference, so the table passes it in.
/// </remarks>
internal static class EditLegacyCommands
{
    /// <summary>
    /// Adds the entries of the type <see cref="CommandType.Edit"/> to the legacy table, in the order that the keyboard layout dialog and the default hotkeys show.
    /// </summary>
    /// <param name="table">The legacy table.</param>
    /// <param name="search">The body of the search command, which opens the search window of a feature slice.</param>
    public static void AddTo(LegacyCommandTable table, Action<CommandArgs> search)
    {
        table.Add("Cut", "Cut", CommandType.Edit, ClipboardLegacyCommands.Cut);
        table.Add("Copy", "Copy", CommandType.Edit, ClipboardLegacyCommands.Copy);
        table.Add("Paste", "Paste", CommandType.Edit, ClipboardLegacyCommands.Paste);
        table.Add("Delete", "Delete", CommandType.Edit, ObjectLegacyCommands.Delete);
        table.Add("DeleteMissingObjects", "Delete missing objects", CommandType.Edit, ObjectLegacyCommands.DeleteMissing);
        table.Add("DeleteAllObjects", "Delete objects in selected rooms", CommandType.Edit, ObjectLegacyCommands.DeleteAllObjects);
        table.Add("DeleteAllTriggers", "Delete triggers in selected rooms", CommandType.Edit, ObjectLegacyCommands.DeleteAllTriggers);
        table.Add("SelectAll", "Select all", CommandType.Edit, ObjectLegacyCommands.SelectAll);
        table.Add("WidenHalfSelection", "Widen half selection to whole sectors", CommandType.Edit, NavigationLegacyCommands.WidenHalfSelection);
        table.Add("Search", "Search...", CommandType.Edit, search);
        table.Add("EditVolumeEventSets", "Edit volume event sets...", CommandType.Edit, args => EditorActions.EditEventSets(args.Window, false));
        table.Add("EditGlobalEventSets", "Edit global event sets...", CommandType.Edit, args => EditorActions.EditEventSets(args.Window, true));
        table.Add("SearchAndReplaceObjects", "Search and replace objects...", CommandType.Edit, args => EditorActions.ReplaceObject(args.Window));
        table.Add("DeleteAllLights", "Delete lights in selected rooms", CommandType.Edit, ObjectLegacyCommands.DeleteAllLights);
    }
}
