#nullable enable

using Nickelony.Toolkit.MessageBox;
using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media.Imaging;
using TombLib.Services;
using TombLib.Wad;
using TombLib.Workbench.AgentBridge;
using TombLib.Workbench.Wpf.AgentBridge;
using TombLib.WPF;
using TombLib.WPF.Dialogs;
using TombLib.WPF.Features.About;
using TombLib.WPF.Features.AnimatedTextures;
using TombLib.WPF.Services;
using TombLib.WPF.Services.Abstract;
using WadTool.Controls;
using WadTool.Features.Dialogs.MeshEditor;
using WadTool.Features.Dialogs.Options;
using WadTool.Features.Dialogs.SelectSlot;
using WadTool.Settings;

namespace WadTool.Services;

/// <summary>The dialogs of WadTool over the main window and the dialog host of TombLib.WPF.</summary>
public sealed class WadToolDialogs : IWadToolDialogs
{
    private readonly WadToolClass _tool;
    private readonly WadToolSettingsSession _settings;
    private readonly WadToolWindowSlot _slot;
    private readonly Func<AgentToolController> _agents;
    private readonly AgentBridgeUserRequest _agentRequest;
    private readonly IMessageService _messages;

    /// <summary>Initializes a new instance of the <see cref="WadToolDialogs"/> class.</summary>
    /// <param name="tool">The tool object that the dialogs read and write.</param>
    /// <param name="settings">The settings session, which Options shows and writes and whose configuration the windows read.</param>
    /// <param name="slot">The holder of the main window.</param>
    /// <param name="agents">
    /// Gets the agent bridge of WadTool, whose settings and commands the AI agents tab of Options shows. It is read when Options opens, not here: the bridge needs the
    /// command host, whose contributors need these dialogs.
    /// </param>
    /// <param name="agentRequest">Marks the write of the agent settings that the user made in Options.</param>
    /// <param name="messages">Tells the user that a setting could not be saved.</param>
    public WadToolDialogs(
        WadToolClass tool,
        WadToolSettingsSession settings,
        WadToolWindowSlot slot,
        Func<AgentToolController> agents,
        AgentBridgeUserRequest agentRequest,
        IMessageService messages)
    {
        _messages = messages;
        _agents = agents;
        _agentRequest = agentRequest;
        _tool = tool;
        _settings = settings;
        _slot = slot;
    }

    /// <inheritdoc />
    public IWindowOwner Owner
        => _slot.Window?.Window.GetWin32Window() ?? NoOwner.Instance;

    /// <inheritdoc />
    public MessageBoxOutcome AskToSaveChanges()
        => UserDialogs.Show(Owner, "You have unsaved changes. Do you want to save changes?", "Confirm", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);

    /// <inheritdoc />
    public bool ConfirmDeleteObjects()
        => UserDialogs.Show(Owner, "Do you really want to delete selected objects?", "Delete objects", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == MessageBoxOutcome.Yes;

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
    public MessageBoxOutcome AskReplaceOccupiedSlot(string question)
        => UserDialogs.Show(Owner, question, "Occupied slot", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);

    /// <inheritdoc />
    public bool AskReplaceIncompatibleLara()
        => UserDialogs.Show(
            Owner,
            "You are trying to copy incompatible Lara object from legacy wad to TEN wad. \nReplace it with compatible Lara object from reference wad?",
            "Incompatible Lara object",
            MessageBoxButtons.YesNo,
            MessageBoxIcon.Question) == MessageBoxOutcome.Yes;

    /// <inheritdoc />
    public void WarnReferenceWadMissing()
        => UserDialogs.Show(
            Owner,
            "Reference wad can't be loaded.\nCopying original Lara object which is incompatible with TEN.",
            "Incompatible Lara object",
            MessageBoxButtons.OK,
            MessageBoxIcon.Warning);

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
        if (_tool.DestinationWad is null)
            return;

        var context = new WadToolAnimatedTexturesContext(_tool, new List<WadTexture>());
        var textureMap = new WpfAnimatedTextureMapView(_tool, _settings.Configuration);
        var viewModel = new AnimatedTexturesWindowViewModel(context, textureMap);

        AnimatedTextureChanges.Run(_tool, () => DialogHost.Show(viewModel, _slot.Window?.Window, new DialogPlacement(_settings.Configuration, "FormAnimatedTextures")));
    }

    /// <inheritdoc />
    public void ShowMeshEditor(IWadObjectId? focusObjectId)
    {
        if (_tool.DestinationWad is null)
            return;

        var viewModel = new MeshEditorWindowViewModel(_tool, _settings.Configuration, _tool.DestinationWad, focusObjectId: focusObjectId);

        DialogHost.Show(viewModel, _slot.Window?.Window);
    }

    private sealed class NoOwner : IWindowOwner
    {
        public static NoOwner Instance { get; } = new();

        public nint Handle => 0;
    }
}
