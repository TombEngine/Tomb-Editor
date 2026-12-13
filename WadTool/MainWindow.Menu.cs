#nullable enable

using System.Linq;
using System.Windows;
using TombLib.Graphics;
using TombLib.Wad;
using TombLib.Wad.Catalog;
using TombLib.WPF;
using TombLib.WPF.Dialogs;
using WadTool.Features.Main;

namespace WadTool;

/// <summary>Menu, toolbar and button handlers of the main window. Each one asks <see cref="WadToolShell"/> to do what it names.</summary>
public partial class MainWindow
{
    private void NewWad2Menu_Click(object? sender, RoutedEventArgs? e) => _shell.NewWad();

    private void OpenSourceWadMenu_Click(object? sender, RoutedEventArgs? e) => _shell.OpenSource();

    private void OpenDestinationWadMenu_Click(object? sender, RoutedEventArgs? e) => _shell.OpenDestination();

    private void OpenReferenceLevelMenu_Click(object? sender, RoutedEventArgs? e) => _shell.LoadReference();

    private void CloseReferenceLevelMenu_Click(object? sender, RoutedEventArgs? e) => _shell.UnloadReference();

    private void RefLevelLabel_Click(object? sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (_tool.ReferenceLevel is null)
            _shell.LoadReference();
    }

    private void SaveMenu_Click(object? sender, RoutedEventArgs? e) => _shell.Save(saveAs: false);

    private void SaveAsMenu_Click(object? sender, RoutedEventArgs? e) => _shell.Save(saveAs: true);

    private void ExitMenu_Click(object? sender, RoutedEventArgs? e) => Close();

    private void NewMoveableMenu_Click(object? sender, RoutedEventArgs? e) => _shell.CreateObject(WadObjectKind.Moveable);

    private void NewStaticMenu_Click(object? sender, RoutedEventArgs? e) => _shell.CreateObject(WadObjectKind.Static);

    private void NewSpriteSequenceMenu_Click(object? sender, RoutedEventArgs? e) => _shell.CreateObject(WadObjectKind.SpriteSequence);

    private void ConvertToStaticLightingMenu_Click(object? sender, RoutedEventArgs? e)
    {
        WadActions.ConvertSelectedObjectLighting(_tool, this.GetWin32Window(), _treeDestWad.SelectedWadObjectIds.ToList(), WadMeshLightingType.VertexColors);
    }

    private void ConvertToDynamicLightingMenu_Click(object? sender, RoutedEventArgs? e)
    {
        WadActions.ConvertSelectedObjectLighting(_tool, this.GetWin32Window(), _treeDestWad.SelectedWadObjectIds.ToList(), WadMeshLightingType.Normals);
    }

    private void ConvertToTiledMenu_Click(object? sender, RoutedEventArgs? e)
    {
        WadActions.ConvertSelectedObjectUVMapping(_tool, this.GetWin32Window(), _treeDestWad.SelectedWadObjectIds.ToList(), false);
    }

    private void ConvertToUVMappedMenu_Click(object? sender, RoutedEventArgs? e)
    {
        WadActions.ConvertSelectedObjectUVMapping(_tool, this.GetWin32Window(), _treeDestWad.SelectedWadObjectIds.ToList(), true);
    }

    private void ConsolidateTexturesMenu_Click(object? sender, RoutedEventArgs? e)
    {
        WadActions.ConsolidateSelectedObjectTextures(_tool, this.GetWin32Window(), _treeDestWad.SelectedWadObjectIds.ToList());
    }

    private void AnimatedTexturesMenu_Click(object? sender, RoutedEventArgs? e) => _shell.ShowAnimatedTextures();

    private void MeshEditorMenu_Click(object? sender, RoutedEventArgs? e) => _shell.ShowMeshEditor();

    private void ItemPropertiesMenu_Click(object? sender, RoutedEventArgs? e) => _shell.EditProperties(focusSelected: false);

    private void EditSelectedObjectProperties() => _shell.EditProperties(focusSelected: true);

    private void ConvertWadToTombEngineMenu_Click(object? sender, RoutedEventArgs? e) => _shell.ConvertToTombEngine();

    private void OptionsMenu_Click(object? sender, RoutedEventArgs? e) => _shell.ShowOptions();

    private void AboutMenu_Click(object? sender, RoutedEventArgs? e) => _shell.ShowAbout();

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

    private void EditItemButton_Click(object? sender, RoutedEventArgs? e) => _shell.EditObject();

    private void EditSkeletonButton_Click(object? sender, RoutedEventArgs? e) => _shell.EditSkeleton();

    private void ChangeSlotButton_Click(object? sender, RoutedEventArgs? e) => _shell.ChangeSlot();

    private void DeleteObjectButton_Click(object? sender, RoutedEventArgs? e) => _shell.DeleteSelected();

    private void AddObjectButton_Click(object? sender, RoutedEventArgs? e) => _shell.CopyFromSource(otherSlot: false);

    private void AddObjectToDifferentSlotButton_Click(object? sender, RoutedEventArgs? e) => _shell.CopyFromSource(otherSlot: true);
}
