#nullable enable

using static TombEditor.Features.ContextMenus.WpfContextMenuHelper;
using System.Windows;
using System.Windows.Controls;
using TombEditor.Commands;
using TombEditor.Commands.Objects;
using TombEditor.Features.Dialogs.ResizeRoom;
using TombEditor.Objects;
using TombLib;
using TombLib.LevelData;
using TombLib.Services;

namespace TombEditor.Features.ContextMenus;

internal static class SelectedGeometryWpfContextMenu
{
    public static ContextMenu Show(Editor editor, IWindowOwner owner, Room targetRoom,
                                   RectangleInt2 targetArea, VectorInt2 targetSector,
                                   UIElement? target)
    {
        var menu = new ContextMenu();

        menu.Items.Add(Item("Paste object", "General/paste",
            () => ObjectPlacement.Paste(editor, targetRoom, targetSector),
            enabled: ClipboardHelper.Contains<ObjectClipboardData>()));

        menu.Items.Add(Item("Select objects", null,
            () => ObjectInteractiveCommands.SelectInArea(editor, editor.SelectedSectors)));

        menu.Items.Add(Sep());

        menu.Items.Add(Item("Move Lara", null,
            () => ObjectInteractiveCommands.MoveLara(editor, targetRoom, targetSector)));

        menu.Items.Add(Item("Move Object", "General/target",
            () =>
            {
                if (editor.SelectedObject is PositionBasedObjectInstance obj)
                    new ObjectTransforms(editor).MoveToSector(obj, targetRoom, targetSector);
            },
            enabled: editor.SelectedObject is PositionBasedObjectInstance
                     && editor.SelectedObject is not ObjectGroup));

        menu.Items.Add(Sep());

        menu.Items.Add(Item("Add trigger", null,
            () => HostedCommands.GetCommand("AddTrigger", editor).Execute(null)));
        menu.Items.Add(Item("Add portal", null,
            () => HostedCommands.GetCommand("AddPortal", editor).Execute(null)));

        menu.Items.Add(Sep());

        menu.Items.Add(Item("Detach floor halves", null,
            () => HostedCommands.GetCommand("DetachFloorHalves", editor).Execute(null)));
        menu.Items.Add(Item("Join floor halves", null,
            () => HostedCommands.GetCommand("JoinFloorHalves", editor).Execute(null)));
        menu.Items.Add(Item("Detach ceiling halves", null,
            () => HostedCommands.GetCommand("DetachCeilingHalves", editor).Execute(null)));
        menu.Items.Add(Item("Join ceiling halves", null,
            () => HostedCommands.GetCommand("JoinCeilingHalves", editor).Execute(null)));

        menu.Items.Add(Sep());

        menu.Items.Add(Item("Add camera",            "Objects/Camera",          () => ObjectPlacement.Place(editor, new CameraInstance(), targetRoom, targetSector)));
        menu.Items.Add(FlybyCameraItem(editor, targetRoom, targetSector));
        menu.Items.Add(Item("Add sink",              "Objects/tornado",         () => ObjectPlacement.Place(editor, new SinkInstance(), targetRoom, targetSector)));
        menu.Items.Add(Item("Add sound source",      "Objects/speaker",         () => ObjectPlacement.Place(editor, new SoundSourceInstance(), targetRoom, targetSector)));
        menu.Items.Add(Item("Add imported geometry", "Objects/custom-geometry", () => ObjectPlacement.Place(editor, new ImportedGeometryInstance(), targetRoom, targetSector)));
        menu.Items.Add(Item("Add memo",              "Objects/Memo",            () => ObjectPlacement.Place(editor, new MemoInstance(), targetRoom, targetSector)));

        menu.Items.Add(Sep());

        menu.Items.Add(Item("Crop room",  "General/crop", () => RoomCropDialog.Crop(editor, targetRoom, targetArea, owner)));
        menu.Items.Add(Item("Split room", "Actions/Split", () => RoomInteractiveCommands.For(editor).Split(owner)));

        Open(menu, target);
        return menu;
    }
}
