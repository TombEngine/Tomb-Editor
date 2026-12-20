using System;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Nickelony.Toolkit.AsyncCoordination.Threading;
using TombLib.Workbench.AgentBridge;
using TombLib.WPF.Services.Abstract;

namespace TombLib.Workbench.Wpf.AgentBridge;

/// <summary>
/// The status of the agents of a tool for its main window: shown while an agent is connected, it says whether the agent is running a command and whether auto mode is on,
/// and its Stop button disconnects the agents and turns auto mode off.
/// </summary>
/// <remarks>
/// The bridge reports its changes on any thread; the model posts them to the UI thread. The model follows the bridge until it is disposed.
/// </remarks>
public sealed partial class AgentStatusViewModel : ObservableObject, IDisposable
{
    private readonly AgentToolController _controller;
    private readonly ILocalizationService _localization;
    private readonly IUiDispatcher _dispatcher;

    private int _refreshPosted;

    [ObservableProperty]
    private bool _isVisible;

    [ObservableProperty]
    private bool _isWorking;

    [ObservableProperty]
    private string _text = string.Empty;

    [ObservableProperty]
    private string _toolTipText = string.Empty;

    /// <summary>
    /// Initializes a new instance of the <see cref="AgentStatusViewModel"/> class.
    /// </summary>
    /// <param name="controller">The controller of the bridge of the tool.</param>
    /// <param name="localization">
    /// An instance of the localization service for this model alone: the model keys it to <c>AgentStatus</c> of <c>TombLib.json</c>, which changes the instance.
    /// </param>
    /// <param name="dispatcher">The UI dispatcher.</param>
    public AgentStatusViewModel(AgentToolController controller, ILocalizationService localization, IUiDispatcher dispatcher)
    {
        _controller = controller;
        _localization = localization.WithKeysFor(this);
        _dispatcher = dispatcher;

        _controller.Bridge.StateChanged += HandleStateChanged;
        _controller.Settings.Changed += HandleStateChanged;

        Refresh();
    }

    /// <summary>Gets the text of the Stop button.</summary>
    public string StopText => _localization["Stop"];

    /// <summary>Gets the tooltip of the Stop button.</summary>
    public string StopToolTip => _localization["StopTip"];

    /// <inheritdoc />
    public void Dispose()
    {
        _controller.Bridge.StateChanged -= HandleStateChanged;
        _controller.Settings.Changed -= HandleStateChanged;
    }

    /// <summary>Disconnects the agents of the tool, cancels the command they run and turns auto mode off.</summary>
    /// <returns>A task that ends when the agents are disconnected.</returns>
    [RelayCommand]
    private Task StopAsync()
        => _controller.StopAgentsAsync();

    // One refresh answers the changes that come together (a run starts and ends at once).
    private void HandleStateChanged(object? sender, EventArgs e)
    {
        if (_dispatcher.CheckAccess())
        {
            Refresh();

            return;
        }

        if (Interlocked.Exchange(ref _refreshPosted, 1) == 0)
        {
            _dispatcher.Post(() =>
            {
                _ = Interlocked.Exchange(ref _refreshPosted, 0);
                Refresh();
            });
        }
    }

    private void Refresh()
    {
        AgentBridgeHost bridge = _controller.Bridge;
        int agents = bridge.ConnectedAgents;
        string? command = bridge.ActiveCommandTitle;
        bool autoMode = _controller.Settings.Get(_controller.Tool.Id).AutoMode;

        IsVisible = bridge.IsRunning && (agents > 0 || command is not null);
        IsWorking = command is not null;

        string state = DescribeState(agents, command);

        Text = autoMode ? _localization.Format("WithAutoMode", state) : state;
        ToolTipText = autoMode ? _localization["AutoModeTip"] : _localization["ApprovalTip"];
    }

    private string DescribeState(int agents, string? command)
    {
        if (command is not null)
            return _localization.Format("Working", command);

        return agents > 1 ? _localization.Format("ConnectedMany", agents) : _localization["Connected"];
    }
}
