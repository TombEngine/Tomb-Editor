#nullable enable

using ContextMenu = System.Windows.Controls.ContextMenu;
using MenuItem = System.Windows.Controls.MenuItem;
using PopUpInfo = TombLib.WPF.PopUpInfo;
using Separator = System.Windows.Controls.Separator;
using System;
using System.Collections.Generic;
using System.Linq;
using TombLib.Input;
using TombLib.Wad;
using TombLib.WPF.Input;
using WadTool.Commands;
using WadTool.Documents;
using WadTool.Selection;

namespace WadTool;

/// <summary>Object tree event handlers of the main window.</summary>
public partial class MainWindow
{
    private void treeDestWad_SelectedWadObjectIdsChanged(object? sender, EventArgs e)
    {
        SelectInTree(WadArea.Destination, _treeDestWad.SelectedWadObjectIds);

        var currentSelection = _treeDestWad.SelectedWadObjectIds.FirstOrDefault();
        if (currentSelection is not null)
            _workspace.MainSelection = new MainSelection { WadArea = WadArea.Destination, Id = currentSelection };

        // Update context menu
        if (currentSelection is WadMoveableId)
            _treeDestWad.ContextMenu = _contextMenuMoveableItem;
        else if (currentSelection is WadStaticId)
            _treeDestWad.ContextMenu = _contextMenuStatics;
        else if (currentSelection is WadSpriteSequenceId)
            _treeDestWad.ContextMenu = _contextMenuSpriteSequences;
        else
            _treeDestWad.ContextMenu = null;
    }

    private void treeSourceWad_SelectedWadObjectIdsChanged(object? sender, EventArgs e)
    {
        SelectInTree(WadArea.Source, _treeSourceWad.SelectedWadObjectIds);

        var currentSelection = _treeSourceWad.SelectedWadObjectIds.FirstOrDefault();
        if (currentSelection is not null)
            _workspace.MainSelection = new MainSelection { WadArea = WadArea.Source, Id = currentSelection };
    }

    // A tree shows the wad of its role, so what it reports is the selection of the session of that wad; a tree without a wad has nothing to report.
    private void SelectInTree(WadArea area, IEnumerable<IWadObjectId> ids)
    {
        if (_workspace.Get(area) is { } session)
            WadTreeSelection.Of(session).Set(ids);
    }

    // The tree has set the selection itself when the user clicked in it.
    private void ShowTreeSelection(TreeSelectionChangedMessage message)
    {
        if ((message.Session == _workspace.Destination ? _treeDestWad : message.Session == _workspace.Source ? _treeSourceWad : null) is { } tree
            && !message.Current.ToHashSet().SetEquals(tree.SelectedWadObjectIds))
        {
            tree.Select([.. message.Current]);
        }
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
        if (_workspace.Destination is { } destination)
            WadDocumentState.Of(destination).MarkUnsaved();
    }

}
