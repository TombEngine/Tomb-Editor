#nullable enable

using static TombEditor.Features.ContextMenus.WpfContextMenuHelper;
using System.Windows;
using System.Windows.Controls;
using TombEditor.Commands.Objects;
using TombEditor.Objects;
using TombLib;
using TombLib.LevelData;
using TombLib.Services;

namespace TombEditor.Features.ContextMenus;

internal static class SectorWpfContextMenu
{
    public static ContextMenu Show(Editor editor, IWindowOwner owner,
                                   Room targetRoom, VectorInt2 targetSector,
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

        menu.Items.Add(Item("Add camera", "Objects/Camera",
            () => ObjectPlacement.Place(editor, new CameraInstance(), targetRoom, targetSector)));

        if (editor.Level.Settings.Engine.Objects.HasRoomSprites)
            menu.Items.Add(Item("Add room sprite", "Objects/Sprite",
                () => ObjectPlacement.Place(editor, new SpriteInstance(), targetRoom, targetSector)));

        menu.Items.Add(FlybyCameraItem(editor, targetRoom, targetSector));

        menu.Items.Add(Item("Add sink", "Objects/tornado",
            () => ObjectPlacement.Place(editor, new SinkInstance(), targetRoom, targetSector)));

        menu.Items.Add(Item("Add sound source", "Objects/speaker",
            () => ObjectPlacement.Place(editor, new SoundSourceInstance(), targetRoom, targetSector)));

        menu.Items.Add(Item("Add ghost block", "Objects/geometry-override",
            () => ObjectPlacement.Place(editor, new GhostBlockInstance(), targetRoom, targetSector)));

        menu.Items.Add(Item("Add imported geometry", "Objects/custom-geometry",
            () => ObjectPlacement.Place(editor, new ImportedGeometryInstance(), targetRoom, targetSector)));

        menu.Items.Add(Item("Add memo", "Objects/Memo",
            () => ObjectPlacement.Place(editor, new MemoInstance(), targetRoom, targetSector)));

        if (editor.Level.Settings.Engine.Objects.HasVolumes)
        {
            menu.Items.Add(Item("Add box volume", "Objects/volume-box",
                () => ObjectPlacement.Place(editor, new BoxVolumeInstance(), targetRoom, targetSector)));
            menu.Items.Add(Item("Add sphere volume", "Objects/volume-sphere",
                () => ObjectPlacement.Place(editor, new SphereVolumeInstance(), targetRoom, targetSector)));
        }

        Open(menu, target);
        return menu;
    }
}
