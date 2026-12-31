#nullable enable

using static TombEditor.Features.ContextMenus.WpfContextMenuHelper;
using System.Windows;
using System.Windows.Controls;
using TombEditor.Commands.CopyPaste;
using TombEditor.Commands.Objects;
using TombEditor.Documents;
using TombEditor.ExtensionHosting;
using TombEditor.Extensions;
using TombEditor.Selection;
using TombEditor.Sessions;
using TombLib;
using TombLib.LevelData;
using TombLib.Services;

namespace TombEditor.Features.ContextMenus;

/// <summary>The menu of a sector of the 3D view.</summary>
/// <param name="selection">The selection of the open level.</param>
/// <param name="document">The document of the open level.</param>
/// <param name="placement">Puts new objects on a sector.</param>
/// <param name="placementCommands">The placement commands, which move Lara.</param>
/// <param name="objects">Selects objects.</param>
/// <param name="objectCommands">Renames and moves objects.</param>
/// <param name="clipboard">The object of the clipboard.</param>
/// <param name="extensions">Adds the commands of the extensions, or <see langword="null"/> without them.</param>
internal sealed class SectorWpfContextMenu(
    ICurrent<ISelectionService> selection,
    ICurrent<ILevelDocument> document,
    ICurrent<ObjectPlacement> placement,
    ICurrent<ObjectPlacementCommands> placementCommands,
    ICurrent<ObjectSelectionCommands> objects,
    ICurrent<ObjectInteractiveCommands> objectCommands,
    ObjectClipboard clipboard,
    ExtensionMenuItems? extensions = null)
{
    public ContextMenu Show(IWindowOwner owner,
                            Room targetRoom, VectorInt2 targetSector,
                            UIElement? target)
    {
        var menu = new ContextMenu();

        menu.Items.Add(Item("Paste object", "General/paste",
            () => clipboard.Paste(targetRoom, targetSector),
            enabled: ClipboardHelper.Contains<ObjectClipboardData>()));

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

        menu.Items.Add(Item("Add camera", "Objects/Camera",
            () => placement.Value.Place(new CameraInstance(), targetRoom, targetSector)));

        if (document.Value.Level.Settings.Engine.Objects.HasRoomSprites)
            menu.Items.Add(Item("Add room sprite", "Objects/Sprite",
                () => placement.Value.Place(new SpriteInstance(), targetRoom, targetSector)));

        menu.Items.Add(FlybyCameraItem(placement, targetRoom, targetSector));

        menu.Items.Add(Item("Add sink", "Objects/tornado",
            () => placement.Value.Place(new SinkInstance(), targetRoom, targetSector)));

        menu.Items.Add(Item("Add sound source", "Objects/speaker",
            () => placement.Value.Place(new SoundSourceInstance(), targetRoom, targetSector)));

        menu.Items.Add(Item("Add ghost block", "Objects/geometry-override",
            () => placement.Value.Place(new GhostBlockInstance(), targetRoom, targetSector)));

        menu.Items.Add(Item("Add imported geometry", "Objects/custom-geometry",
            () => placement.Value.Place(new ImportedGeometryInstance(), targetRoom, targetSector)));

        menu.Items.Add(Item("Add memo", "Objects/Memo",
            () => placement.Value.Place(new MemoInstance(), targetRoom, targetSector)));

        if (document.Value.Level.Settings.Engine.Objects.HasVolumes)
        {
            menu.Items.Add(Item("Add box volume", "Objects/volume-box",
                () => placement.Value.Place(new BoxVolumeInstance(), targetRoom, targetSector)));
            menu.Items.Add(Item("Add sphere volume", "Objects/volume-sphere",
                () => placement.Value.Place(new SphereVolumeInstance(), targetRoom, targetSector)));
        }

        extensions?.AddTo(menu, LevelMenus.Sectors, new ClickedPart(targetRoom, Sector: targetSector));
        Open(menu, target);
        return menu;
    }
}
