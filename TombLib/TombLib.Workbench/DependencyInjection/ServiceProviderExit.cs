using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace TombLib.Workbench.DependencyInjection;

/// <summary>
/// Ends the root service provider of an application, so the services that hold something unwritten flush it and the services that watch or serve something stop before the
/// process exits.
/// </summary>
public static class ServiceProviderExit
{
    private static readonly TimeSpan s_defaultTimeout = TimeSpan.FromSeconds(10);

    /// <summary>
    /// Disposes the root provider and waits for its asynchronous disposals, within a cap.
    /// </summary>
    /// <typeparam name="TProvider">The type of the provider: the root <c>ServiceProvider</c> of the application.</typeparam>
    /// <param name="provider">The root provider of the application.</param>
    /// <param name="timeout">How long to wait, or <see langword="null"/> for ten seconds; the exit never hangs on a service that does not end.</param>
    /// <returns><see langword="true"/> when every service was disposed in time; a service that did not end in time, or whose disposal failed, is logged.</returns>
    /// <remarks>
    /// <para>
    /// The call comes from the UI thread after its last window is gone. The message loop of that thread has ended, so a disposal that resumed on its synchronization context
    /// would never run: the call takes the context away while it waits and puts it back. A disposal that has to wait for something (a write to the disk, a server that stops)
    /// therefore resumes on a pool thread, and the services after it end there; they must not need the UI thread (a post to the UI context, which is gone, is dropped). A service
    /// that holds a window or a control lets go of it when its window closes.
    /// </para>
    /// <para>
    /// The provider disposes the services in the reverse order of their creation, and a service that is only <see cref="IAsyncDisposable"/> needs this asynchronous disposal: a
    /// synchronous one refuses it.
    /// </para>
    /// </remarks>
    public static bool DisposeAtExit<TProvider>(this TProvider provider, TimeSpan? timeout = null)
        where TProvider : IServiceProvider, IAsyncDisposable
    {
        ILogger? logger = provider.GetService<ILoggerFactory>()?.CreateLogger(typeof(ServiceProviderExit));
        SynchronizationContext? context = SynchronizationContext.Current;

        SynchronizationContext.SetSynchronizationContext(null);

        try
        {
            Task disposal = provider.DisposeAsync().AsTask();

            if (disposal.Wait(timeout ?? s_defaultTimeout))
                return true;

            logger?.LogWarning("The services did not end in time at exit; the process exits with them.");

            return false;
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            logger?.LogWarning(exception, "A service of the application failed to end at exit.");

            return false;
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(context);
        }
    }
}
