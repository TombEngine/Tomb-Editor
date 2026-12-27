using Microsoft.Extensions.Logging;
using Nickelony.Toolkit.AsyncCoordination.Threading;
using System;
using TombLib.Workbench.Threading;

namespace TombLib.Extensions.Hosting;

/// <summary>
/// Tells the extensions that something happened. The program goes on whatever they do, so one that fails is logged and named to the user, and the others are told.
/// </summary>
/// <param name="messages">Shows the user what an extension failed with.</param>
/// <param name="dispatcher">The dispatcher of the UI thread, or <see langword="null"/> to call the handlers on the thread of the caller.</param>
/// <param name="logger">Logs the handlers that failed.</param>
public sealed class ExtensionNotices(IExtensionMessages messages, IUiDispatcher? dispatcher = null, ILogger<ExtensionNotices>? logger = null)
{
    /// <summary>
    /// Calls the handlers of an event on the UI thread, and waits for them.
    /// </summary>
    /// <typeparam name="THandler">The type of the handlers.</typeparam>
    /// <param name="handlers">The event.</param>
    /// <param name="call">Calls one handler.</param>
    public void Raise<THandler>(THandler? handlers, Action<THandler> call)
        where THandler : Delegate
    {
        if (handlers is not null)
            dispatcher.RunOnUiThread(() => CallAll(handlers, call));
    }

    private void CallAll<THandler>(THandler handlers, Action<THandler> call)
        where THandler : Delegate
    {
        foreach (THandler handler in Delegate.EnumerateInvocationList(handlers))
        {
            try
            {
                call(handler);
            }
            catch (Exception exception)
            {
                string extension = handler.Method.Module.Assembly.GetName().Name!;

                logger?.LogError(exception, "The extension {Extension} failed in a notice.", extension);
                messages.Show($"The extension {extension} failed: {exception.Message}", MessageKind.Error);
            }
        }
    }
}
