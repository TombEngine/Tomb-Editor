#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using TombEditor.Commands.Objects;
using TombEditor.Modes;
using TombEditor.Notifications;
using TombEditor.Objects;
using TombEditor.Rooms;
using TombEditor.Selection;
using TombEditor.Triggers;
using TombLib;
using TombLib.LevelData;
using TombLib.Utils;
using Clipboard = System.Windows.Clipboard;

namespace TombEditor.Commands.CopyPaste;

/// <summary>
/// The bodies of the interactive commands of the Clipboard group (<see cref="ClipboardCommandContributor"/>): Cut, Copy and Paste of the Edit menu. Every caller of an interactive id (the menu, the keys,
/// the host) runs the body of its entry, so every path runs the same code.
/// </summary>
/// <remarks>
/// In the 2D map the commands work on the selected rooms; in the other modes on the selected object, or else on the selected sectors. The clipboard is the clipboard of the system, which every
/// window of the editor shares.
/// </remarks>
/// <param name="selection">The selection of the user.</param>
/// <param name="modes">The mode, the tool and the action of the editor.</param>
/// <param name="notifications">Shows messages to the user.</param>
/// <param name="rooms">Deletes rooms.</param>
/// <param name="objects">Deletes objects.</param>
/// <param name="triggers">Places triggers.</param>
/// <param name="sectors">Copies, cuts and pastes sectors.</param>
/// <param name="selecting">Bookmarks an object that is copied from a menu.</param>
internal sealed class ClipboardInteractiveCommands(
    ISelectionService selection,
    IModeService modes,
    INotificationService notifications,
    RoomDeletion rooms,
    ObjectDeletion objects,
    TriggerPlacing triggers,
    SectorClipboard sectors,
    ObjectSelectionCommands selecting)
{
    /// <summary>
    /// Copies the selection, then deletes it: the selected rooms in the 2D map, the selected object when it can be copied, or else the geometry of the selected sectors, which goes back to a
    /// flat floor and ceiling. What the copy refuses is not deleted.
    /// </summary>
    /// <param name="args">The arguments of the command.</param>
    public void Cut(CommandArgs args)
    {
        if (!TryCopy(args))
            return;

        if (modes.Mode == EditorMode.Map2D)
        {
            if (selection.Object == null)
                rooms.Delete(selection.Rooms);
        }
        else
        {
            if (selection.Object == null && selection.Sectors.Valid)
                sectors.FlattenSelected();
            else if (selection.Object is { } selected)
                objects.Delete([selected]);
        }
    }

    /// <summary>Copies the selected rooms in the 2D map, or the selected object, or else the selected sectors. Several ghost blocks are refused with a message.</summary>
    /// <param name="args">The arguments of the command.</param>
    public void Copy(CommandArgs args)
        => TryCopy(args);

    /// <summary>
    /// Pastes the clipboard: rooms in the 2D map; in the other modes an object (a trigger over the selected sectors, a positioned object with the placement of the mouse), or else sectors
    /// over the selected sectors.
    /// </summary>
    /// <param name="args">The arguments of the command.</param>
    public void Paste(CommandArgs args)
    {
        if (modes.Mode != EditorMode.Map2D)
        {
            if (ClipboardHelper.Contains<ObjectClipboardData>())
            {
                var data = ClipboardHelper.Get<ObjectClipboardData>();
                if (data == null)
                    notifications.NotifyOrClear("Clipboard contains no object data.", PopupType.Error);
                else
                {
                    var obj = data.MergeGetSingleObject(CommandEditor.Of(args), mergeSettings: false);
                    if (obj is TriggerInstance trigger)
                    {
                        if (selection.Sectors == SectorSelection.None)
                            notifications.NotifyOrClear("Select sectors to paste trigger.", PopupType.Error);
                        else if (RectangularRegion.TryRequire(notifications, selection.Sectors.Region, "Pasting a trigger", out RectangleInt2 area) && selection.Room is { } room)
                            triggers.Place(room, area, [trigger]);
                    }
                    else if (obj is ISpatial)
                        modes.SetAction(new EditorActionPlace(false, (_, _) => data.MergeGetSingleObject(CommandEditor.Of(args))));
                    else
                    {
                        notifications.NotifyOrClear("Clipboard level data is invalid. Nothing was pasted.", PopupType.Warning);
                        Clipboard.Clear();
                    }
                }
            }
            else if (selection.Sectors.Valid && ClipboardHelper.Contains<SectorsClipboardData>())
            {
                var data = ClipboardHelper.Get<SectorsClipboardData>();
                if (data == null)
                    notifications.NotifyOrClear("Clipboard contains no sector data.", PopupType.Error);
                else
                    sectors.Paste(data);
            }
        }
        else
        {
            var roomClipboardData = ClipboardHelper.Get<RoomClipboardData>();
            if (roomClipboardData == null)
                notifications.NotifyOrClear("Clipboard contains no room data.", PopupType.Error);
            else
                roomClipboardData.Paste(args.Window, CommandEditor.Of(args), new VectorInt2());
        }
    }

    // Copies the selection and tells whether the clipboard holds it. This is the one check of both commands: Cut deletes only what was copied.
    private bool TryCopy(CommandArgs args)
    {
        if (modes.Mode == EditorMode.Map2D)
        {
            ClipboardHelper.Copy(new RoomClipboardData(CommandEditor.Of(args)));
            return true;
        }

        if (HasSeveralGhostBlocks())
        {
            notifications.NotifyOrClear("Several ghost blocks cannot be copied or cut at once. \nSelect one of them.", PopupType.Info);
            return false;
        }

        if (selection.Object is { } selected)
            return TryCopyObject(selected, () => new ObjectClipboardData(CommandEditor.Of(args)));

        return selection.Sectors.Valid && sectors.TryCopySelected();
    }

    /// <summary>
    /// Copies the selected object, or tells the user why it cannot be copied. When nothing is selected, the given object is selected and bookmarked first, for a menu that opens over an object.
    /// </summary>
    /// <param name="editor">The editor.</param>
    /// <param name="instance">The object that the user means.</param>
    /// <returns><see langword="true"/> when the clipboard holds an object; only then may a cut delete it.</returns>
    public static bool TryCopyObject(Editor editor, ObjectInstance instance)
        => editor.Service<ClipboardInteractiveCommands>().TryCopyObject(instance, () => new ObjectClipboardData(editor));

    /// <summary>
    /// Copies the selected object, or tells the user why it cannot be copied. When nothing is selected, the given object is selected and bookmarked first, for a menu that opens over an object.
    /// </summary>
    /// <param name="instance">The object that the user means.</param>
    /// <param name="copy">Makes the clipboard data of the selected object.</param>
    /// <returns><see langword="true"/> when the clipboard holds an object; only then may a cut delete it.</returns>
    public bool TryCopyObject(ObjectInstance instance, Func<ObjectClipboardData> copy)
    {
        if (instance is not ICopyable)
        {
            notifications.NotifyOrClear("No suitable object selected. \nYou have to select object before you can cut or copy it.", PopupType.Info);
            return false;
        }

        // An imported geometry without a model cannot be written to the clipboard, also not inside of a group.
        IEnumerable<ObjectInstance> copied = instance is ObjectGroup group ? group : [instance];

        if (copied.Any(static copy => copy is ImportedGeometryInstance { Model: null }))
        {
            notifications.NotifyOrClear("An imported geometry without a model cannot be cut or copied.", PopupType.Info);
            return false;
        }

        if (selection.Object is null)
        {
            selection.SelectObject(instance);
            selecting.Bookmark(instance);
        }

        ClipboardHelper.Copy(copy());

        return true;
    }

    // No group holds ghost blocks, so the selected object is only the first of several and a copy would leave the others behind.
    private bool HasSeveralGhostBlocks()
        => selection.Object is GhostBlockInstance && selection.Objects.Count > 1;

    /// <summary>Pastes sectors (<see cref="SectorClipboard.Paste"/>).</summary>
    /// <param name="editor">The editor.</param>
    /// <param name="data">The copied sectors.</param>
    internal static void PasteSectors(Editor editor, SectorsClipboardData data)
        => editor.Service<SectorClipboard>().Paste(data);
}
