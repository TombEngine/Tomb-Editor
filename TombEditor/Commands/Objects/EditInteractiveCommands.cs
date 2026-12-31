#nullable enable

using System;
using TombEditor.Commands.CopyPaste;
using TombEditor.Commands.Navigation;

namespace TombEditor.Commands.Objects;

/// <summary>
/// The entries of the interactive commands of the type <see cref="CommandType.Edit"/> in the command table. The family is split among four groups, and each body lives with the group that claims it:
/// Cut, Copy and the pastes with the Clipboard group (<see cref="ClipboardInteractiveCommands"/>); the deletes of objects (<see cref="ObjectDeletionCommands"/>), Select all and the search and replace of
/// objects with the Objects group (<see cref="ObjectSelectionCommands"/>), which owns most of the family and so holds the block; the event set editors
/// with the Volumes group; Search and the widening of a half selection with the Navigation group (<see cref="NavigationInteractiveCommands"/>).
/// </summary>
/// <remarks>
/// The bodies of the searches and of the event set editors open windows of feature slices, which the command groups do not reference, so the table passes them in.
/// </remarks>
internal static class EditInteractiveCommands
{
    /// <summary>
    /// Adds the entries of the type <see cref="CommandType.Edit"/> to the command table, in the order that the keyboard layout dialog and the default hotkeys show.
    /// </summary>
    /// <param name="table">The command table.</param>
    /// <param name="search">The body of the search command, which opens the search window of a feature slice.</param>
    /// <param name="editEventSets">Opens the event set editor, a window of a feature slice, for the global event sets or for those of the volumes.</param>
    /// <param name="replaceObjects">The body of the search and replace of objects, which opens the window of a feature slice.</param>
    public static void AddTo(InteractiveCommandTable table, Action<CommandArgs> search, Action<CommandArgs, bool> editEventSets, Action<CommandArgs> replaceObjects)
    {
        table.Add("Cut", "Cut", CommandType.Edit, static (ClipboardInteractiveCommands clipboard, CommandArgs _) => clipboard.Cut());
        table.Add("Copy", "Copy", CommandType.Edit, static (ClipboardInteractiveCommands clipboard, CommandArgs _) => clipboard.Copy());
        table.Add("Paste", "Paste", CommandType.Edit, static (ClipboardInteractiveCommands clipboard, CommandArgs args) => clipboard.Paste(args));
        table.Add("PasteTextures", "Paste textures only", CommandType.Edit, static (ClipboardInteractiveCommands clipboard, CommandArgs _) => clipboard.PasteTextures());
        table.Add("Delete", "Delete", CommandType.Edit, static (ObjectDeletionCommands deletion, CommandArgs args) => deletion.Delete(args.Window));
        table.Add("DeleteMissingObjects", "Delete missing objects", CommandType.Edit, static (ObjectDeletionCommands deletion, CommandArgs args) => deletion.DeleteMissing(args.Window));
        table.Add("DeleteAllObjects", "Delete objects in selected rooms", CommandType.Edit, static (ObjectDeletionCommands deletion, CommandArgs args) => deletion.DeleteAllObjects(args.Window));
        table.Add("DeleteAllTriggers", "Delete triggers in selected rooms", CommandType.Edit, static (ObjectDeletionCommands deletion, CommandArgs args) => deletion.DeleteAllTriggers(args.Window));
        table.Add("SelectAll", "Select all", CommandType.Edit, static (ObjectSelectionCommands selecting, CommandArgs _) => selecting.SelectAll());
        table.Add("WidenHalfSelection", "Widen half selection to whole sectors", CommandType.Edit, static (NavigationInteractiveCommands navigation, CommandArgs _) => navigation.WidenHalfSelection());
        table.Add("Search", "Search...", CommandType.Edit, search);
        table.Add("EditVolumeEventSets", "Edit volume event sets...", CommandType.Edit, args => editEventSets(args, false));
        table.Add("EditGlobalEventSets", "Edit global event sets...", CommandType.Edit, args => editEventSets(args, true));
        table.Add("SearchAndReplaceObjects", "Search and replace objects...", CommandType.Edit, replaceObjects);
        table.Add("DeleteAllLights", "Delete lights in selected rooms", CommandType.Edit, static (ObjectDeletionCommands deletion, CommandArgs args) => deletion.DeleteAllLights(args.Window));
    }
}
