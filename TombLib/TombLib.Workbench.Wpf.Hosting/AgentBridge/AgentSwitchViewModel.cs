using System;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Nickelony.Toolkit.AsyncCoordination.Threading;
using TombLib.Workbench.AgentBridge;
using TombLib.Workbench.Dialogs;
using TombLib.WPF.Services.Abstract;

namespace TombLib.Workbench.Wpf.AgentBridge;

/// <summary>
/// The master switch of the agents of a tool for its menu: a check mark that follows the agent settings of the suite and writes them when the user clicks it, and the one
/// Copy agent setup of the suite.
/// </summary>
/// <remarks>
/// A click is the user's request (<see cref="AgentBridgeUserRequest"/>), so a start of the bridge that fails is shown. A write that fails leaves the switch as the file says,
/// and the user is told why. The model follows the settings file until it is disposed.
/// </remarks>
public sealed partial class AgentSwitchViewModel : ObservableObject, IDisposable
{
    private readonly AgentToolController _controller;
    private readonly AgentBridgeUserRequest _request;
    private readonly IMessageBoxService _messages;
    private readonly ILocalizationService _localization;
    private readonly IUiDispatcher _dispatcher;
    private readonly Func<string, bool> _copyText;

    /// <summary>
    /// Initializes a new instance of the <see cref="AgentSwitchViewModel"/> class.
    /// </summary>
    /// <param name="controller">The controller of the bridge of the tool.</param>
    /// <param name="request">Marks the writes of the switch as the user's request.</param>
    /// <param name="messages">Tells the user that the switch could not be saved, or that the setup could not be copied.</param>
    /// <param name="localization">
    /// An instance of the localization service for this model alone: the model keys it to <c>AgentSwitch</c> of <c>TombLib.json</c>, which changes the instance.
    /// </param>
    /// <param name="dispatcher">The UI dispatcher.</param>
    /// <param name="copyText">Puts the setup text on the clipboard, or <see langword="null"/> for <see cref="AgentSetupClipboard.TryCopy"/>.</param>
    public AgentSwitchViewModel(
        AgentToolController controller,
        AgentBridgeUserRequest request,
        IMessageBoxService messages,
        ILocalizationService localization,
        IUiDispatcher dispatcher,
        Func<string, bool>? copyText = null)
    {
        _controller = controller;
        _request = request;
        _messages = messages;
        _localization = localization.WithKeysFor(this);
        _dispatcher = dispatcher;
        _copyText = copyText ?? AgentSetupClipboard.TryCopy;

        _controller.Settings.Changed += HandleSettingsChanged;
    }

    /// <summary>Gets the text of the menu item of the switch.</summary>
    public string SwitchText => _localization.Format("Switch", _controller.Tool.DisplayName);

    /// <summary>Gets the text of the menu item that copies the setup of the agents.</summary>
    public string CopySetupText => _localization["CopySetup"];

    /// <summary>Gets a value indicating whether the tool can serve agents, so its switch can be turned on.</summary>
    public bool IsAvailable => _controller.Tool.IsAvailable;

    /// <summary>
    /// Gets or sets a value indicating whether the master switch of the tool is on. Setting it writes the agent settings of the suite at once.
    /// </summary>
    public bool IsOn
    {
        get => _controller.Settings.Get(_controller.Tool.Id).Enabled;
        set
        {
            if (value == IsOn || (value && !IsAvailable))
                return;

            AgentSettingsWriteResult result;

            using (_request.Begin())
                result = _controller.Settings.Update(_controller.Tool.Id, current => current with { Enabled = value });

            if (!result.IsSaved)
                _ = _messages.ShowErrorAsync(_localization.Format("NotSaved", _controller.Tool.DisplayName, result.Reason ?? string.Empty), _localization["Caption"]);

            OnPropertyChanged();
        }
    }

    /// <inheritdoc />
    public void Dispose()
        => _controller.Settings.Changed -= HandleSettingsChanged;

    /// <summary>Puts the configuration entries of every tool of the suite on the clipboard, for the configuration file of an agent.</summary>
    [RelayCommand]
    private void CopySetup()
    {
        if (_copyText(AgentSetupClipboard.CreateText()))
            _ = _messages.ShowInformationAsync(_localization["SetupCopied"], _localization["Caption"]);
        else
            _ = _messages.ShowErrorAsync(_localization["SetupNotCopied"], _localization["Caption"]);
    }

    private void HandleSettingsChanged(object? sender, EventArgs e)
    {
        if (_dispatcher.CheckAccess())
            OnPropertyChanged(nameof(IsOn));
        else
            _dispatcher.Post(() => OnPropertyChanged(nameof(IsOn)));
    }
}
