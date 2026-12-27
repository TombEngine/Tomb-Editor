using Nickelony.Toolkit.AsyncCoordination.Threading;
using System;
using TombEditor.Extensions;

namespace TombEditor.ExtensionHosting;

/// <summary>
/// Hands on the wish of an extension that the editor asks for the state of its commands again.
/// </summary>
/// <param name="dispatcher">The dispatcher of the UI thread, or <see langword="null"/> to raise the event on the thread of the extension.</param>
public sealed class CommandStateRequests(IUiDispatcher? dispatcher = null) : ICommandStates
{
    /// <summary>Raised on the UI thread for each wish.</summary>
    public event Action? Requested;

    /// <inheritdoc />
    public void Refresh()
        => dispatcher.RunOnUiThread(() => Requested?.Invoke());
}
