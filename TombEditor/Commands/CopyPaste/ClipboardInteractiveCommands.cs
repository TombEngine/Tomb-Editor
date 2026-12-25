#nullable enable

using System.Collections.Generic;
using System.Linq;
using TombEditor.Commands.Objects;
using TombEditor.Objects;
using TombEditor.Rooms;
using TombEditor.SectorEditing;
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
internal static class ClipboardInteractiveCommands
{
    /// <summary>
    /// Copies the selection, then deletes it: the selected rooms in the 2D map, the selected object when it can be copied, or else the geometry of the selected sectors, which goes back to a
    /// flat floor and ceiling. What the copy refuses is not deleted.
    /// </summary>
    /// <param name="args">The arguments of the command.</param>
    public static void Cut(CommandArgs args)
    {
        if (!TryCopy(args))
            return;

        if (args.Editor.Mode == EditorMode.Map2D)
        {
            if (args.Editor.SelectedObject == null)
                args.Editor.Service<RoomDeletion>().Delete(args.Editor.SelectedRooms);
        }
        else
        {
            if (args.Editor.SelectedObject == null && args.Editor.SelectedSectors.Valid)
            {
                Room room = args.Editor.SelectedRoom;
                SectorRegion region = args.Editor.SelectedSectors.Region;

                args.Editor.UndoManager.PushGeometryChanged(room);
                SurfaceHeightEdits.Flatten(room, region, null, false, true);
                SectorShapeEdits.SetSurface(room, region, false);
                SectorShapeEdits.SetSurface(room, region, true);
                SurfaceHeightEdits.Flatten(room, region, null, true, true);
                args.Editor.Service<RoomRebuild>().RebuildArea(room, region.Bounds);
            }
            else if (args.Editor.SelectedObject != null)
                args.Editor.Service<ObjectDeletion>().Delete([args.Editor.SelectedObject]);
        }
    }

    /// <summary>Copies the selected rooms in the 2D map, or the selected object, or else the selected sectors. Several ghost blocks are refused with a message.</summary>
    /// <param name="args">The arguments of the command.</param>
    public static void Copy(CommandArgs args)
        => TryCopy(args);

    /// <summary>
    /// Pastes the clipboard: rooms in the 2D map; in the other modes an object (a trigger over the selected sectors, a positioned object with the placement of the mouse), or else sectors
    /// over the selected sectors.
    /// </summary>
    /// <param name="args">The arguments of the command.</param>
    public static void Paste(CommandArgs args)
    {
        if (args.Editor.Mode != EditorMode.Map2D)
        {
            if (ClipboardHelper.Contains<ObjectClipboardData>())
            {
                var data = ClipboardHelper.Get<ObjectClipboardData>();
                if (data == null)
                    args.Editor.SendMessage("Clipboard contains no object data.", PopupType.Error);
                else
                {
                    var obj = data.MergeGetSingleObject(args.Editor, mergeSettings: false);
                    if (obj is TriggerInstance trigger)
                    {
                        if (args.Editor.SelectedSectors == SectorSelection.None)
                            args.Editor.SendMessage("Select sectors to paste trigger.", PopupType.Error);
                        else if (RectangularRegion.TryRequire(args.Editor, args.Editor.SelectedSectors.Region, "Pasting a trigger", out RectangleInt2 area))
                            args.Editor.Service<TriggerPlacing>().Place(args.Editor.SelectedRoom, area, [trigger]);
                    }
                    else if (obj is ISpatial)
                        args.Editor.Action = new EditorActionPlace(false, (_, _) => data.MergeGetSingleObject(args.Editor));
                    else
                    {
                        args.Editor.SendMessage("Clipboard level data is invalid. Nothing was pasted.", PopupType.Warning);
                        Clipboard.Clear();
                    }
                }
            }
            else if (args.Editor.SelectedSectors.Valid && ClipboardHelper.Contains<SectorsClipboardData>())
            {
                var data = ClipboardHelper.Get<SectorsClipboardData>();
                if (data == null)
                    args.Editor.SendMessage("Clipboard contains no sector data.", PopupType.Error);
                else
                    PasteSectors(args.Editor, data);
            }
        }
        else
        {
            var roomClipboardData = ClipboardHelper.Get<RoomClipboardData>();
            if (roomClipboardData == null)
                args.Editor.SendMessage("Clipboard contains no room data.", PopupType.Error);
            else
                roomClipboardData.Paste(args.Window, args.Editor, new VectorInt2());
        }
    }

    // Copies the selection and tells whether the clipboard holds it. This is the one check of both commands: Cut deletes only what was copied.
    private static bool TryCopy(CommandArgs args)
    {
        if (args.Editor.Mode == EditorMode.Map2D)
        {
            ClipboardHelper.Copy(new RoomClipboardData(args.Editor));
            return true;
        }

        if (HasSeveralGhostBlocks(args.Editor))
        {
            args.Editor.SendMessage("Several ghost blocks cannot be copied or cut at once. \nSelect one of them.", PopupType.Info);
            return false;
        }

        if (args.Editor.SelectedObject != null)
            return TryCopyObject(args.Editor, args.Editor.SelectedObject);

        return args.Editor.SelectedSectors.Valid && TryCopySectors(args.Editor);
    }

    /// <summary>
    /// Copies the selected object, or tells the user why it cannot be copied. When nothing is selected, the given object is selected and bookmarked first, for a menu that opens over an object.
    /// </summary>
    /// <param name="editor">The editor.</param>
    /// <param name="instance">The object that the user means.</param>
    /// <returns><see langword="true"/> when the clipboard holds an object; only then may a cut delete it.</returns>
    public static bool TryCopyObject(Editor editor, ObjectInstance instance)
    {
        if (instance is not ICopyable)
        {
            editor.SendMessage("No suitable object selected. \nYou have to select object before you can cut or copy it.", PopupType.Info);
            return false;
        }

        // An imported geometry without a model cannot be written to the clipboard, also not inside of a group.
        IEnumerable<ObjectInstance> copied = instance is ObjectGroup group ? group : [instance];

        if (copied.Any(static copy => copy is ImportedGeometryInstance { Model: null }))
        {
            editor.SendMessage("An imported geometry without a model cannot be cut or copied.", PopupType.Info);
            return false;
        }

        if (editor.SelectedObject is null)
        {
            editor.SelectedObject = instance;
            ObjectInteractiveCommands.Bookmark(editor, instance);
        }

        ClipboardHelper.Copy(new ObjectClipboardData(editor));

        return true;
    }

    private static bool TryCopySectors(Editor editor)
    {
        if (!RectangularRegion.TryRequire(editor, editor.SelectedSectors.Region, "Copying sectors", out RectangleInt2 area))
            return false;

        ClipboardHelper.Copy(new SectorsClipboardData(editor.SelectedRoom, area));

        return true;
    }

    /// <summary>
    /// Pastes sectors from the first selected sector on, as one undo step. One selected sector, or none, takes them all; several take only what lies within the selection. Nothing happens when no
    /// sector is left within the border walls.
    /// </summary>
    /// <param name="editor">The editor.</param>
    /// <param name="data">The copied sectors.</param>
    internal static void PasteSectors(Editor editor, SectorsClipboardData data)
    {
        Room room = editor.SelectedRoom;
        SectorSelection selection = editor.SelectedSectors;

        if (SectorPaste.GetArea(room, selection.Bounds.Start, new VectorInt2(data.Width, data.Height)) is not { } area)
            return;

        editor.UndoManager.PushGeometryChanged(room);
        SectorPaste.Apply(editor.Level, room, area, selection.Empty || selection.Single ? null : selection.Region, data.GetSectors());
        editor.Service<RoomRebuild>().RebuildArea(room, area);

        foreach (Room neighbor in SectorPaste.GetNeighborsTouched(room, area))
            editor.RoomGeometryChange(neighbor);

        editor.RoomSectorPropertiesChange(room);
    }

    // No group holds ghost blocks, so the selected object is only the first of several and a copy would leave the others behind.
    private static bool HasSeveralGhostBlocks(Editor editor)
        => editor.SelectedObject is GhostBlockInstance && editor.Service<ISelectionService>().Objects.Count > 1;
}
