#nullable enable

using CommunityToolkit.Mvvm.Messaging;
using System;
using System.Collections.Generic;
using System.Windows.Media.Imaging;
using TombLib.Extensions.Hosting;
using TombLib.Services;
using TombLib.Wad;
using TombLib.Workbench.Commands;
using TombLib.Workbench.Wpf.Extensions;
using TombLib.WPF;
using TombLib.WPF.Dialogs;
using TombLib.WPF.Features.About;
using TombLib.WPF.Services;
using WadTool.Features.Dialogs.Options;
using WadTool.Features.Dialogs.ResizeModel;
using WadTool.Notifications;
using WadTool.Operations;
using WadTool.Sessions;
using WadTool.Settings;

namespace WadTool.Services;

/// <summary>The dialogs of WadTool over the main window and the dialog host of TombLib.WPF.</summary>
public sealed class WadToolDialogs : IWadToolDialogs
{
    private readonly IWadWorkspace _workspace;
    private readonly IMessenger _messenger;
    private readonly WadToolSettingsSession _settings;
    private readonly WadToolWindowSlot _slot;
    private readonly INotificationService _notifications;
    private readonly WadModelService _models;
    private readonly ExtensionHost _extensions;
    private readonly ExtensionProgram _program;
    private readonly ExtensionStatusItems _statusItems;

    /// <summary>Initializes a new instance of the <see cref="WadToolDialogs"/> class.</summary>
    /// <param name="workspace">The open wads, whose destination the animated texture editor edits.</param>
    /// <param name="messenger">The messenger of WadTool, on which the animated texture editor follows the changes of the destination.</param>
    /// <param name="settings">The settings session, which Options shows and writes and whose configuration the windows read.</param>
    /// <param name="slot">The holder of the main window.</param>
    /// <param name="notifications">The notifications of the main window, which tell the result of an export.</param>
    /// <param name="models">Resizes the models.</param>
    /// <param name="extensions">The extensions, which Options turns on and off.</param>
    /// <param name="program">Names the program on the page of the extensions.</param>
    /// <param name="statusItems">What the extensions show in the status bar, which Options hides.</param>
    public WadToolDialogs(
        IWadWorkspace workspace,
        IMessenger messenger,
        WadToolSettingsSession settings,
        WadToolWindowSlot slot,
        INotificationService notifications,
        WadModelService models,
        ExtensionHost extensions,
        ExtensionProgram program,
        ExtensionStatusItems statusItems)
    {
        _extensions = extensions;
        _program = program;
        _statusItems = statusItems;
        _models = models;
        _notifications = notifications;
        _workspace = workspace;
        _messenger = messenger;
        _settings = settings;
        _slot = slot;
    }

    /// <inheritdoc />
    public IWindowOwner Owner
        => _slot.Owner;

    /// <inheritdoc />
    public void SelectInDestinationTree(IReadOnlyList<IWadObjectId> ids)
        => _slot.Window?.SelectDestination(ids);

    /// <inheritdoc />
    public bool RequestClose()
        => _slot.Window?.Window.TryClose() == true;

    /// <inheritdoc />
    public bool ShowOptions()
    {
        bool isAccepted = DialogHost.Show(new OptionsWindowViewModel(_settings, extensions: new ExtensionsViewModel(_extensions, _program, _statusItems)), _slot.Window?.Window);
        _slot.Window?.ApplyOptions();

        return isAccepted;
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
        if (_workspace.Destination is { } destination)
            AnimatedTextureChanges.Edit(destination, _messenger, _settings.Configuration, [], _slot.Window?.Window);
    }

    /// <inheritdoc />
    public CommandEnd ExportModel()
    {
        return _workspace.MainSelection is { Id: WadMoveableId id } selection && _workspace.Get(selection.WadArea)?.Wad is { } wad && wad.Moveables.TryGetValue(id, out var moveable)
            ? ModelFilePrompts.Export(wad, moveable, [], _settings.Configuration, _notifications, Owner)
            : CommandEnd.NotPossible("No moveable is selected.");
    }

    /// <inheritdoc />
    public CommandEnd ResizeModel()
    {
        if (_workspace.MainSelection is not { WadArea: WadArea.Destination, Id: var id } || _workspace.Destination?.Wad is not { } wad || wad.TryGet(id) is not { } wadObject)
            return CommandEnd.NotPossible("No model of the destination wad is selected.");

        var preview = _slot.Window?.ObjectPreview;

        try
        {
            return CommandEnd.FromWindow(DialogHost.Show(new ResizeModelWindowViewModel(wad, wadObject, (factors, movement) => _models.Resize(id, factors, movement), new LocalizationService(), preview), Owner));
        }
        finally
        {
            preview?.End();
        }
    }
}
