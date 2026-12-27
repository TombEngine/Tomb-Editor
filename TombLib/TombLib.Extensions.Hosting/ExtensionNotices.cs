using Microsoft.Extensions.Logging;
using Nickelony.Toolkit.AsyncCoordination.Threading;
using System;
using System.Runtime.Loader;
using TombLib.Workbench.Threading;

namespace TombLib.Extensions.Hosting;

/// <summary>
/// Tells the extensions that something happened. The program goes on whatever they do, so one that fails is logged and named to the user, and the others are told.
/// </summary>
/// <param name="messages">Shows the user what an extension failed with.</param>
/// <param name="dispatcher">The dispatcher of the UI thread, or <see langword="null"/> to call the handlers on the thread of the caller.</param>
/// <param name="logger">Logs the handlers that failed.</param>
/// <param name="runs">Knows the runs of the commands, to which the handlers do not belong, or <see langword="null"/> when no extension has a command.</param>
public sealed class ExtensionNotices(IExtensionMessages messages, IUiDispatcher? dispatcher = null, ILogger<ExtensionNotices>? logger = null, ExtensionRuns? runs = null)
{
    /// <summary>
    /// Tells whether what an extension has registered with a service of the program counts. An extension that failed while it started takes part in nothing, although its handlers are still there.
    /// </summary>
    /// <param name="handler">The method that the extension registered.</param>
    /// <returns><see langword="false"/> when the method belongs to an extension that does not run.</returns>
    public static bool Counts(Delegate handler)
        => AssemblyLoadContext.GetLoadContext(handler.Method.Module.Assembly) is not ExtensionLoadContext { IsRunning: false };

    /// <summary>
    /// Calls the handlers of an event on the UI thread, and waits for them.
    /// </summary>
    /// <typeparam name="THandler">The type of the handlers.</typeparam>
    /// <param name="handlers">The event.</param>
    /// <param name="call">Calls one handler.</param>
    public void Raise<THandler>(THandler? handlers, Action<THandler> call)
        where THandler : Delegate
    {
        if (handlers is null)
            return;

        dispatcher.RunOnUiThread(() =>
        {
            if (runs is null)
                CallAll(handlers, call);
            else
                runs.CallOutside(() => CallAll(handlers, call));
        });
    }

    private void CallAll<THandler>(THandler handlers, Action<THandler> call)
        where THandler : Delegate
    {
        foreach (THandler handler in Delegate.EnumerateInvocationList(handlers))
        {
            if (!Counts(handler))
                continue;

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
