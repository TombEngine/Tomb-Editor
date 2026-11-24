using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace TombIDE.ScriptingStudio.Composition;

/// <summary>
/// Ends the root service provider of the application, so the services that hold something unwritten flush it before the process exits.
/// </summary>
public static class StudioRootExit
{
	private static readonly TimeSpan s_defaultTimeout = TimeSpan.FromSeconds(10);

	/// <summary>
	/// Disposes the root provider and waits for its asynchronous disposals, which is how the named layouts reach the disk at exit.
	/// </summary>
	/// <param name="provider">The root provider of the application.</param>
	/// <param name="timeout">How long to wait, or <see langword="null"/> for ten seconds; the exit never hangs on a service that does not end.</param>
	/// <returns><see langword="true"/> when every service was disposed in time.</returns>
	/// <remarks>
	/// <para>
	/// The call comes from the UI thread after its last window is gone. The message loop of that thread has ended, so a disposal that resumed on its synchronization context
	/// would never run: the call takes the context away while it waits and puts it back. A disposal that has to wait for something (the writes of the layouts) therefore resumes
	/// on a pool thread, and the services after it end there; they must not need the UI thread (the controller of the palette posts its teardown to the UI context, which is gone,
	/// and the post is dropped).
	/// </para>
	/// </remarks>
	public static bool DisposeAtExit(this ServiceProvider provider, TimeSpan? timeout = null)
	{
		ILogger? logger = provider.GetService<ILoggerFactory>()?.CreateLogger("TombIDE.Exit");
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
