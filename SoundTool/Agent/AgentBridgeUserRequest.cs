#nullable enable

using System;

namespace SoundTool.Agent;

/// <summary>
/// Marks the writes of the settings that come from the user's choice in the Options window, so the bridge controller can tell a start that the user asked for from a change of the
/// setting that came from anywhere else (the file of another instance that was merged in, a migration).
/// </summary>
/// <remarks>
/// The Options window opens a <see cref="Begin"/> scope around the write of its settings. The settings store raises its change event on the thread of the write, inside the scope, so the
/// controller reads <see cref="IsActive"/> in the handler. Only the user's request shows an error box when the start fails; every other source is logged.
/// </remarks>
public sealed class AgentBridgeUserRequest
{
    private int _depth;

    /// <summary>Gets a value indicating whether the write that is being made is the user's request.</summary>
    public bool IsActive => _depth > 0;

    /// <summary>Opens the scope of a write that the user asked for.</summary>
    /// <returns>The scope; dispose it when the write is done.</returns>
    public IDisposable Begin()
    {
        _depth++;

        return new Scope(this);
    }

    private sealed class Scope(AgentBridgeUserRequest owner) : IDisposable
    {
        private bool _isDisposed;

        public void Dispose()
        {
            if (_isDisposed)
                return;

            _isDisposed = true;
            owner._depth--;
        }
    }
}
