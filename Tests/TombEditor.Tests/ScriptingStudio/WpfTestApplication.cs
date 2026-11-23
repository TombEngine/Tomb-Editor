using System.Windows;
using System.Windows.Threading;

namespace TombEditor.Tests.ScriptingStudio;

/// <summary>
/// The one WPF <see cref="Application"/> of the test process, owned by a thread that lives as long as the process.
/// </summary>
/// <remarks>
/// <para>
/// A test that creates an <see cref="Application"/> on its own STA thread leaves it behind when the thread ends: the application
/// stays the <see cref="Application.Current"/> of the process while its dispatcher is gone, and a later test that finds an application
/// with no live thread has to skip (the dock host tests do), because that application can no longer run a frame. Tests that need
/// application resources (the DarkUI dictionaries) take the application from <see cref="Ensure"/> instead of creating one.
/// </para>
/// </remarks>
internal static class WpfTestApplication
{
    private static readonly object s_gate = new();

    private static Application? s_application;

    /// <summary>
    /// Gets the application of the test process, starting the thread that owns it on the first call.
    /// </summary>
    /// <returns>The application, whose dispatcher runs on a background thread until the process ends.</returns>
    /// <exception cref="InvalidOperationException">
    /// Another test created an application on a thread that has ended, which cannot be repaired.
    /// </exception>
    public static Application Ensure()
    {
        lock (s_gate)
            return s_application ??= Start();
    }

    private static Application Start()
    {
        Application? existing = Application.Current;

        if (existing is not null)
        {
            if (!existing.Dispatcher.Thread.IsAlive || existing.Dispatcher.HasShutdownStarted)
                throw new InvalidOperationException("A test created a WPF Application on a thread that has ended. Use WpfTestApplication.Ensure() instead of creating an Application in a test.");

            return existing;
        }

        Application? created = null;
        Exception? failure = null;
        using var ready = new ManualResetEventSlim();

        var thread = new Thread(() =>
        {
            try
            {
                created = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            }
            catch (Exception exception)
            {
                failure = exception;
            }
            finally
            {
                ready.Set();
            }

            if (created is not null)
                Dispatcher.Run();
        })
        {
            IsBackground = true,
            Name = "WpfTestApplication"
        };

        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        ready.Wait();

        return created ?? throw new InvalidOperationException("The test application could not be created.", failure);
    }
}
