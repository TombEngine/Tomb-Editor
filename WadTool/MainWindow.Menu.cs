#nullable enable

using System.Windows;
using TombLib.Graphics;
using TombLib.Wad.Catalog;
using TombLib.WPF;
using TombLib.WPF.Dialogs;
using WadTool.Commands;

namespace WadTool;

/// <summary>The handlers of the main window that are not commands: the debug menu and the click on the label of the reference level.</summary>
public partial class MainWindow
{
    private void RefLevelLabel_Click(object? sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (_tool.ReferenceLevel is null)
            Commands.Start(WadToolCommandIds.ReferenceLoad);
    }

    private void DebugReloadCatalogMenu_Click(object? sender, RoutedEventArgs? e)
    {
        TrCatalog.LoadCatalog("Editor\\TRCatalog.xml");
    }

    private void DebugMeshEditorMenu_Click(object? sender, RoutedEventArgs? e)
    {
        var meshViewModel = new Features.Dialogs.MeshEditor.MeshEditorWindowViewModel(
            _tool, DeviceManager.DefaultDeviceManager, _tool.DestinationWad);
        DialogHost.Show(meshViewModel, this);
    }
}
