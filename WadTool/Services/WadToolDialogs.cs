#nullable enable

using CommunityToolkit.Mvvm.Messaging;
using System;
using System.Collections.Generic;
using System.Windows.Media.Imaging;
using TombLib.Services;
using TombLib.Wad;
using TombLib.Workbench.AgentBridge;
using TombLib.Workbench.Wpf.AgentBridge;
using TombLib.WPF.Dialogs;
using TombLib.WPF.Features.About;
using TombLib.WPF.Services;
using TombLib.WPF.Services.Abstract;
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
    private readonly Func<AgentToolController> _agents;
    private readonly AgentBridgeUserRequest _agentRequest;
    private readonly IMessageService _messages;
    private readonly INotificationService _notifications;
    private readonly WadModelService _models;

    /// <summary>Initializes a new instance of the <see cref="WadToolDialogs"/> class.</summary>
    /// <param name="workspace">The open wads, whose destination the animated texture editor edits.</param>
    /// <param name="messenger">The messenger of WadTool, on which the animated texture editor follows the changes of the destination.</param>
    /// <param name="settings">The settings session, which Options shows and writes and whose configuration the windows read.</param>
    /// <param name="slot">The holder of the main window.</param>
    /// <param name="agents">
    /// Gets the agent bridge of WadTool, whose settings and commands the Agents tab of Options shows. It is read when Options opens, not here: the bridge needs the
    /// command host, whose contributors need these dialogs.
    /// </param>
    /// <param name="agentRequest">Marks the write of the agent settings that the user made in Options.</param>
    /// <param name="messages">Tells the user that a setting could not be saved.</param>
    /// <param name="notifications">The notifications of the main window, which tell the result of an export.</param>
    /// <param name="models">Resizes the models.</param>
    public WadToolDialogs(
        IWadWorkspace workspace,
        IMessenger messenger,
        WadToolSettingsSession settings,
        WadToolWindowSlot slot,
        Func<AgentToolController> agents,
        AgentBridgeUserRequest agentRequest,
        IMessageService messages,
        INotificationService notifications,
        WadModelService models)
    {
        _models = models;
        _notifications = notifications;
        _messages = messages;
        _agents = agents;
        _agentRequest = agentRequest;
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
    public void RequestClose()
        => _slot.Window?.Window.Close();

    /// <inheritdoc />
    public void ShowOptions()
    {
        // WithKeysFor scopes the service it is called on, so the agents get a service of their own.
        AgentToolController controller = _agents();
        var agents = new AgentToolOptionsViewModel(controller.Settings, controller.Tool, controller.Permissions, new LocalizationService(), _agentRequest);

        DialogHost.Show(new OptionsWindowViewModel(_settings, agents: agents, messages: _messages), _slot.Window?.Window);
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
        if (_workspace.Destination is { } destination)
            AnimatedTextureChanges.Edit(destination, _messenger, _settings.Configuration, [], _slot.Window?.Window);
    }

    /// <inheritdoc />
    public void ExportModel()
    {
        if (_workspace.MainSelection is { Id: WadMoveableId id } selection && _workspace.Get(selection.WadArea)?.Wad is { } wad && wad.Moveables.TryGetValue(id, out var moveable))
            ModelFilePrompts.Export(wad, moveable, [], _settings.Configuration, _notifications, Owner);
    }

    /// <inheritdoc />
    public void ResizeModel()
    {
        if (_workspace.MainSelection is not { WadArea: WadArea.Destination, Id: var id } || _workspace.Destination?.Wad is not { } wad || wad.TryGet(id) is not { } wadObject)
            return;

        var preview = _slot.Window?.ObjectPreview;

        try
        {
            DialogHost.Show(new ResizeModelWindowViewModel(wad, wadObject, (factors, movement) => _models.Resize(id, factors, movement, ofOriginal: true), new LocalizationService(), preview), Owner);
        }
        finally
        {
            preview?.End();
        }
    }
}
