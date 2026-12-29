#nullable enable

using static TombEditor.Features.ContextMenus.WpfContextMenuHelper;
using System.Windows;
using System.Windows.Controls;
using TombEditor.Commands;
using TombEditor.Commands.CopyPaste;
using TombEditor.Commands.Objects;
using TombEditor.ExtensionHosting;
using TombEditor.Extensions;
using TombEditor.Features.Dialogs.ResizeRoom;
using TombEditor.Features.DockableViews;
using TombEditor.Selection;
using TombEditor.Sessions;
using TombLib;
using TombLib.LevelData;
using TombLib.Services;

namespace TombEditor.Features.ContextMenus;

/// <summary>The menu of the selected sectors of the 3D view.</summary>
/// <param name="selection">The selection of the open level.</param>
/// <param name="placement">Puts new objects on a sector.</param>
/// <param name="placementCommands">The placement commands, which move Lara.</param>
/// <param name="objects">Selects objects.</param>
/// <param name="objectCommands">Renames and moves objects.</param>
/// <param name="clipboard">The object of the clipboard.</param>
/// <param name="crop">Crops a room.</param>
/// <param name="rooms">Splits a room.</param>
/// <param name="actions">Runs interactive commands.</param>
/// <param name="extensions">Adds the commands of the extensions, or <see langword="null"/> without them.</param>
internal sealed class SelectedGeometryWpfContextMenu(
    ICurrent<ISelectionService> selection,
    ICurrent<ObjectPlacement> placement,
    ICurrent<ObjectPlacementCommands> placementCommands,
    ICurrent<ObjectSelectionCommands> objects,
    ICurrent<ObjectInteractiveCommands> objectCommands,
    ObjectClipboard clipboard,
    ICurrent<RoomCropDialog> crop,
    ICurrent<RoomInteractiveCommands> rooms,
    IPanelActions actions,
    ExtensionMenuItems? extensions = null)
{
    public ContextMenu Show(IWindowOwner owner, Room targetRoom,
                            RectangleInt2 targetArea, VectorInt2 targetSector,
                            UIElement? target)
    {
        var menu = new ContextMenu();

        menu.Items.Add(Item("Paste object", "General/paste",
            () => clipboard.Paste(targetRoom, targetSector),
            enabled: ClipboardHelper.Contains<ObjectClipboardData>()));

        menu.Items.Add(Item("Paste textures only", null,
            () => actions.GetCommand("PasteTextures").Execute(null),
            enabled: ClipboardHelper.HoldsSectors()));

        menu.Items.Add(Item("Select objects", null,
            () => objects.Value.SelectInArea(selection.Value.Sectors)));

        menu.Items.Add(Sep());

        menu.Items.Add(Item("Move Lara", null,
            () => placementCommands.Value.MoveLara(targetRoom, targetSector)));

        menu.Items.Add(Item("Move Object", "General/target",
            () =>
            {
                if (selection.Value.Object is PositionBasedObjectInstance obj)
                    objectCommands.Value.MoveToSector(obj, targetRoom, targetSector);
            },
            enabled: selection.Value.Object is PositionBasedObjectInstance and not ObjectGroup));

        menu.Items.Add(Sep());

        menu.Items.Add(Item("Add trigger", null,
            () => actions.GetCommand("AddTrigger").Execute(null)));
        menu.Items.Add(Item("Add portal", null,
            () => actions.GetCommand("AddPortal").Execute(null)));

        menu.Items.Add(Sep());

        menu.Items.Add(Item("Detach floor halves", null,
            () => actions.GetCommand("DetachFloorHalves").Execute(null)));
        menu.Items.Add(Item("Join floor halves", null,
            () => actions.GetCommand("JoinFloorHalves").Execute(null)));
        menu.Items.Add(Item("Detach ceiling halves", null,
            () => actions.GetCommand("DetachCeilingHalves").Execute(null)));
        menu.Items.Add(Item("Join ceiling halves", null,
            () => actions.GetCommand("JoinCeilingHalves").Execute(null)));

        menu.Items.Add(Sep());

        menu.Items.Add(Item("Add camera",            "Objects/Camera",          () => placement.Value.Place(new CameraInstance(), targetRoom, targetSector)));
        menu.Items.Add(FlybyCameraItem(placement, targetRoom, targetSector));
        menu.Items.Add(Item("Add sink",              "Objects/tornado",         () => placement.Value.Place(new SinkInstance(), targetRoom, targetSector)));
        menu.Items.Add(Item("Add sound source",      "Objects/speaker",         () => placement.Value.Place(new SoundSourceInstance(), targetRoom, targetSector)));
        menu.Items.Add(Item("Add imported geometry", "Objects/custom-geometry", () => placement.Value.Place(new ImportedGeometryInstance(), targetRoom, targetSector)));
        menu.Items.Add(Item("Add memo",              "Objects/Memo",            () => placement.Value.Place(new MemoInstance(), targetRoom, targetSector)));

        menu.Items.Add(Sep());

        menu.Items.Add(Item("Crop room",  "General/crop", () => crop.Value.Crop(targetRoom, targetArea, owner)));
        menu.Items.Add(Item("Split room", "Actions/Split", () => rooms.Value.Split(owner)));

        // The pointer can be over another room, at the place that is selected in this one.
        extensions?.AddTo(menu, LevelMenus.Sectors, targetRoom == selection.Value.Room ? null : new ClickedPart(targetRoom, Sector: targetSector));
        Open(menu, target);
        return menu;
    }
}
