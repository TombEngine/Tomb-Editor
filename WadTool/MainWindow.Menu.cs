#nullable enable

using System.Windows;
using TombLib.Wad.Catalog;
using WadTool.Commands;

namespace WadTool;

/// <summary>The handlers of the main window that are not commands: the debug menu and the click on the label of the reference level.</summary>
public partial class MainWindow
{
    private void RefLevelLabel_Click(object? sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (_referenceLevel.Level is null)
            Commands.Start(WadToolCommandIds.ReferenceLoad);
    }

    private void DebugReloadCatalogMenu_Click(object? sender, RoutedEventArgs? e)
    {
        TrCatalog.LoadCatalog("Editor\\TRCatalog.xml");
    }

    private void DebugMeshEditorMenu_Click(object? sender, RoutedEventArgs? e)
    {
        _shell.ShowDebugMeshEditor();
    }
}
