using System;
using System.Diagnostics.CodeAnalysis;
using System.Threading;

namespace TombLib.Extensions.Wpf;

/// <summary>
/// A window of an extension while it is open.
/// </summary>
[Experimental(ExperimentalTypes.Panels)]
public sealed class OpenWindow
{
    private readonly Action<bool> _close;

    internal OpenWindow(Action<bool> close, CancellationToken cancellationToken)
        => (_close, CancellationToken) = (close, cancellationToken);

    /// <summary>Gets the token that is cancelled when the window has closed. Timers and handlers of events end with it. Content that is <see cref="IDisposable"/> is disposed then too.</summary>
    public CancellationToken CancellationToken { get; }

    /// <summary>
    /// Closes the window without asking <see cref="ExtensionWindow.CanClose"/>. It can be called on any thread, and does nothing when the window has closed.
    /// </summary>
    /// <param name="isAccepted">Whether the user accepted what the window shows, so that <see cref="IExtensionWindows.ShowDialogAsync"/> ends with <see cref="OutcomeKind.Done"/>.</param>
    public void Close(bool isAccepted = false)
        => _close(isAccepted);
}
