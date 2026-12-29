using Nickelony.Toolkit.AsyncCoordination.Threading;
using System.Threading;

namespace TombLib.Workbench.Threading;

/// <summary>
/// The context in which an <c>await</c> goes on in the UI thread with normal priority, whatever priority the work had that called the method.
/// </summary>
/// <param name="dispatcher">The dispatcher of the UI thread.</param>
internal sealed class UiThreadContext(IUiDispatcher dispatcher) : SynchronizationContext
{
    /// <inheritdoc />
    public override void Post(SendOrPostCallback callback, object? state)
        => dispatcher.Post(() => callback(state));

    /// <inheritdoc />
    public override void Send(SendOrPostCallback callback, object? state)
        => dispatcher.Invoke(() => callback(state));

    /// <inheritdoc />
    public override SynchronizationContext CreateCopy()
        => new UiThreadContext(dispatcher);
}
