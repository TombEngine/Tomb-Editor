#nullable enable

using Nickelony.Toolkit.AsyncCoordination.Threading;
using System;
using TombLib.Workbench.AgentBridge;

namespace TombEditor.Agent;

/// <summary>
/// The one place that tells when an agent session of Tomb Editor starts and ends: a session starts when the first agent connects to the bridge and ends when the last one leaves.
/// </summary>
/// <remarks>
/// <para>
/// What has to happen once per session (a backup copy of the level before an agent changes it, for example) subscribes to <see cref="Started"/>. The events are raised on the UI thread, in
/// the order of the changes of the bridge: the bridge reports a connection on its own thread, and the session posts it to the UI thread, where the commands of the agent run as well.
/// </para>
/// <para>
/// The session follows the bridge from <see cref="Attach"/> until it is disposed. A bridge that stops ends the session, because it disconnects every agent.
/// </para>
/// </remarks>
public sealed class TombEditorAgentSession : IDisposable
{
    private readonly AgentBridgeHost _bridge;
    private readonly IUiDispatcher _dispatcher;

    private bool _isAttached;

    /// <summary>Initializes a new instance of the <see cref="TombEditorAgentSession"/> class.</summary>
    /// <param name="bridge">The bridge of Tomb Editor.</param>
    /// <param name="dispatcher">The UI dispatcher, which the events are raised on.</param>
    public TombEditorAgentSession(AgentBridgeHost bridge, IUiDispatcher dispatcher)
    {
        _bridge = bridge;
        _dispatcher = dispatcher;
    }

    /// <summary>Raised on the UI thread when the first agent connects.</summary>
    public event EventHandler? Started;

    /// <summary>Raised on the UI thread when the last agent has left, or the bridge stopped.</summary>
    public event EventHandler? Ended;

    /// <summary>Gets a value indicating whether an agent session is running: an agent is connected. Read it on the UI thread.</summary>
    public bool IsActive { get; private set; }

    /// <summary>Starts following the bridge.</summary>
    public void Attach()
    {
        if (_isAttached)
            return;

        _isAttached = true;
        _bridge.StateChanged += HandleStateChanged;
    }

    /// <inheritdoc />
    public void Dispose()
    {
        _bridge.StateChanged -= HandleStateChanged;
        _isAttached = false;
    }

    // The bridge raises the event on its own threads, and for changes that are not connections too (the command that runs): the state is read again on the UI thread.
    private void HandleStateChanged(object? sender, EventArgs e)
    {
        if (_dispatcher.CheckAccess())
            Update();
        else
            _dispatcher.Post(Update);
    }

    private void Update()
    {
        if (!_isAttached)
            return;

        bool isConnected = _bridge.ConnectedAgents > 0;

        if (isConnected == IsActive)
            return;

        IsActive = isConnected;
        (isConnected ? Started : Ended)?.Invoke(this, EventArgs.Empty);
    }
}
