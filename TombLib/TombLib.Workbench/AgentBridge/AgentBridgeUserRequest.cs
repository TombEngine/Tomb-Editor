using System;
using System.Threading;

namespace TombLib.Workbench.AgentBridge;

/// <summary>
/// Marks the writes of the agent settings that come from the user's choice in this process (the Options window, the AI agents page, the menu), so the controller of the bridge
/// can tell a start that the user asked for from a change that came from anywhere else (another process wrote the file, a migration).
/// </summary>
/// <remarks>
/// The view that writes opens a <see cref="Begin"/> scope around the write. The settings store raises its change event on the thread of the write, inside the scope, so the
/// controller reads <see cref="IsActive"/> in the handler. Only the user's request shows an error box when the start fails; every other source is logged.
/// </remarks>
public sealed class AgentBridgeUserRequest
{
    private int _depth;

    /// <summary>Gets a value indicating whether the write that is being made is the user's request.</summary>
    public bool IsActive => Volatile.Read(ref _depth) > 0;

    /// <summary>Opens the scope of a write that the user asked for.</summary>
    /// <returns>The scope; dispose it when the write is done.</returns>
    public IDisposable Begin()
    {
        _ = Interlocked.Increment(ref _depth);

        return new Scope(this);
    }

    private sealed class Scope(AgentBridgeUserRequest owner) : IDisposable
    {
        private int _isDisposed;

        public void Dispose()
        {
            if (Interlocked.Exchange(ref _isDisposed, 1) == 0)
                _ = Interlocked.Decrement(ref owner._depth);
        }
    }
}
