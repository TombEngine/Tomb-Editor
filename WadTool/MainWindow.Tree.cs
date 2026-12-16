#nullable enable

using ContextMenu = System.Windows.Controls.ContextMenu;
using MenuItem = System.Windows.Controls.MenuItem;
using PopUpInfo = TombLib.WPF.PopUpInfo;
using Separator = System.Windows.Controls.Separator;
using System;
using System.Linq;
using TombLib.Input;
using TombLib.Wad;
using TombLib.WPF.Input;
using WadTool.Commands;

namespace WadTool;

/// <summary>Object tree event handlers of the main window.</summary>
public partial class MainWindow
{
    private void treeDestWad_SelectedWadObjectIdsChanged(object? sender, EventArgs e)
    {
        _tool.SetSelectedObjects(WadArea.Destination, _treeDestWad.SelectedWadObjectIds);

        var currentSelection = _treeDestWad.SelectedWadObjectIds.FirstOrDefault();
        if (currentSelection is not null)
            _tool.MainSelection = new MainSelection { WadArea = WadArea.Destination, Id = currentSelection };

        // Update context menu
        if (currentSelection is WadMoveableId)
            _treeDestWad.ContextMenu = _contextMenuMoveableItem;
        else if (currentSelection is WadStaticId)
            _treeDestWad.ContextMenu = _contextMenuStatics;
        else
            _treeDestWad.ContextMenu = null;
    }

    private void treeSourceWad_SelectedWadObjectIdsChanged(object? sender, EventArgs e)
    {
        _tool.SetSelectedObjects(WadArea.Source, _treeSourceWad.SelectedWadObjectIds);

        var currentSelection = _treeSourceWad.SelectedWadObjectIds.FirstOrDefault();
        if (currentSelection is not null)
            _tool.MainSelection = new MainSelection { WadArea = WadArea.Source, Id = currentSelection };
    }

    private void treeDestWad_DoubleClick(object? sender, EventArgs e)
    {
        if (_treeDestWad.ItemSelected)
            Commands.Start(WadToolCommandIds.ObjectEdit);
    }

    private void treeSourceWad_DoubleClick(object? sender, EventArgs e)
    {
        if (_treeSourceWad.SelectedWadObjectIds.Count() > 0)
        {
            bool otherSlot = KeyboardState.ModifierKeys.HasFlag(EditorKey.Alt);

            Commands.Start(otherSlot ? WadToolCommandIds.ObjectCopyFromSourceToSlot : WadToolCommandIds.ObjectCopyFromSource);
        }
    }

    private void treeDestWad_ClickOnEmpty(object? sender, EventArgs e) => Commands.Start(WadToolCommandIds.FileOpenDestination);

    private void treeSourceWad_ClickOnEmpty(object? sender, EventArgs e) => Commands.Start(WadToolCommandIds.FileOpenSource);

    private void treeDestWad_MetadataChanged(object? sender, EventArgs e)
    {
        _tool.ToggleUnsavedChanges(true);
    }

}
