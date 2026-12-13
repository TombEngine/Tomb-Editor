#nullable enable

using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media.Imaging;
using TombLib.Graphics;
using TombLib.Services;
using TombLib.Wad;
using TombLib.WPF;
using TombLib.WPF.Dialogs;
using TombLib.WPF.Features.About;
using TombLib.WPF.Features.AnimatedTextures;
using WadTool.Controls;
using WadTool.Features.Dialogs.MeshEditor;
using WadTool.Features.Dialogs.Options;

namespace WadTool.Services;

/// <summary>The dialogs of WadTool over the main window and the dialog host of TombLib.WPF.</summary>
public sealed class WadToolDialogs : IWadToolDialogs
{
    private readonly WadToolClass _tool;
    private readonly WadToolWindowSlot _slot;

    /// <summary>Initializes a new instance of the <see cref="WadToolDialogs"/> class.</summary>
    /// <param name="tool">The tool object that the dialogs read and write.</param>
    /// <param name="slot">The holder of the main window.</param>
    public WadToolDialogs(WadToolClass tool, WadToolWindowSlot slot)
    {
        _tool = tool;
        _slot = slot;
    }

    /// <inheritdoc />
    public IWindowOwner Owner
        => _slot.Window?.Window.GetWin32Window() ?? NoOwner.Instance;

    /// <inheritdoc />
    public DialogChoice AskToSaveChanges()
        => UserDialogs.Show(Owner, "You have unsaved changes. Do you want to save changes?", "Confirm", DialogButtons.YesNoCancel, DialogIcon.Question);

    /// <inheritdoc />
    public bool ConfirmDeleteObjects()
        => UserDialogs.Show(Owner, "Do you really want to delete selected objects?", "Delete objects", DialogButtons.YesNo, DialogIcon.Question) == DialogChoice.Yes;

    /// <inheritdoc />
    public string? PickWadToOpen(string? previousPath, bool destination)
        => WadFilePicker.PickWadToOpen(Owner, previousPath, destination);

    /// <inheritdoc />
    public string? PickWadToSave(string? currentPath)
        => WadFilePicker.PickWadToSave(Owner, currentPath);

    /// <inheritdoc />
    public void SelectInDestinationTree(IReadOnlyList<IWadObjectId> ids)
        => _slot.Window?.SelectDestination(ids);

    /// <inheritdoc />
    public void RequestClose()
        => _slot.Window?.Window.Close();

    /// <inheritdoc />
    public void ShowOptions()
    {
        DialogHost.Show(new OptionsWindowViewModel(_tool), _slot.Window?.Window);
        _slot.Window?.ApplyOptions();
    }

    /// <inheritdoc />
    public void ShowAbout()
    {
        var about = new AboutWindow(new BitmapImage(new Uri("pack://application:,,,/Resources/AboutScreen_800.png")))
        {
            Owner = _slot.Window?.Window
        };

        about.ShowDialog();
    }

    /// <inheritdoc />
    public void ShowAnimatedTextures()
    {
        if (_tool.DestinationWad is null)
            return;

        var context = new WadToolAnimatedTexturesContext(_tool, new List<WadTexture>());
        var textureMap = new WpfAnimatedTextureMapView(_tool);
        var viewModel = new AnimatedTexturesWindowViewModel(context, textureMap);

        DialogHost.Show(viewModel, _slot.Window?.Window, new DialogPlacement(_tool.Configuration, "FormAnimatedTextures"));
    }

    /// <inheritdoc />
    public void ShowMeshEditor(IWadObjectId? focusObjectId)
    {
        if (_tool.DestinationWad is null)
            return;

        var viewModel = new MeshEditorWindowViewModel(_tool, DeviceManager.DefaultDeviceManager, _tool.DestinationWad, focusObjectId: focusObjectId);

        DialogHost.Show(viewModel, _slot.Window?.Window);
    }

    private sealed class NoOwner : IWindowOwner
    {
        public static NoOwner Instance { get; } = new();

        public nint Handle => 0;
    }
}
