#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Media.Imaging;
using TombLib.Graphics;
using TombLib.LevelData;
using TombLib.Services;
using TombLib.Wad;
using TombLib.WPF;
using TombLib.WPF.Dialogs;
using TombLib.WPF.Features.About;
using TombLib.WPF.Features.AnimatedTextures;
using WadTool.Controls;
using WadTool.Features.Dialogs.MeshEditor;
using WadTool.Features.Dialogs.Options;
using WadTool.Features.Dialogs.SelectSlot;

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
    public IWadObjectId? PickSlot(Wad2 wad, IWadObjectId currentId, List<uint>? alreadyChosen, IEnumerable<uint>? allowedIds)
    {
        var viewModel = new SelectSlotWindowViewModel(wad, currentId, alreadyChosen, allowedIds);

        DialogHost.Show(viewModel, Owner);

        return viewModel.DialogResult == true ? viewModel.NewId : null;
    }

    /// <inheritdoc />
    public DialogChoice AskReplaceOccupiedSlot(string question)
        => UserDialogs.Show(Owner, question, "Occupied slot", DialogButtons.YesNoCancel, DialogIcon.Question);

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
        var about = new AboutWindow(new BitmapImage(new Uri("pack://application:,,,/WadTool;component/Resources/AboutScreen_800.png")))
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
        var before = _tool.DestinationWad.AnimatedTextureSets.ConvertAll(static set => set.Clone());

        DialogHost.Show(viewModel, _slot.Window?.Window, new DialogPlacement(_tool.Configuration, "FormAnimatedTextures"));

        // The sets are edited in place, so the dialog says nothing of what it changed: compare every field of the sets, because Equals of a set looks at its frames only.
        if (_tool.DestinationWad is { } wad && !AreSame(before, wad.AnimatedTextureSets))
            _tool.ToggleUnsavedChanges();
    }

    /// <summary>Tells whether two lists hold the same animated texture sets, comparing every field that the wad stores.</summary>
    /// <param name="first">The first list.</param>
    /// <param name="second">The second list.</param>
    /// <returns><see langword="true"/> when nothing differs.</returns>
    internal static bool AreSame(IReadOnlyList<AnimatedTextureSet> first, IReadOnlyList<AnimatedTextureSet> second)
        => first.Count == second.Count && first.Zip(second).All(static pair => AreSame(pair.First, pair.Second));

    private static bool AreSame(AnimatedTextureSet first, AnimatedTextureSet second)
    {
        return first.AnimationType == second.AnimationType &&
            first.Name == second.Name &&
            first.Fps.Equals(second.Fps) &&
            first.UvRotate == second.UvRotate &&
            first.TenUvRotateDirection.Equals(second.TenUvRotateDirection) &&
            first.TenUvRotateSpeed.Equals(second.TenUvRotateSpeed) &&
            first.Frames.Count == second.Frames.Count &&
            first.Frames.Zip(second.Frames).All(static pair => pair.First.Equals(pair.Second) && pair.First.Repeat == pair.Second.Repeat);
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
