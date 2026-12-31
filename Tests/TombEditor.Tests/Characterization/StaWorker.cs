using System.Globalization;
using System.Windows;
using System.Windows.Threading;

namespace TombEditor.Tests.Characterization;

/// <summary>
/// Runs a piece of work on its own STA thread: with the invariant culture unless a test asks for another (the text of a golden must not depend on the culture of the
/// machine), with a timeout, and with the exception of the work passed back to the test.
/// </summary>
/// <remarks>
/// A worker that does not finish in time cannot be stopped, and its services stay alive as the ones of <c>ServiceLocator.Current</c>. The run is then poisoned: this and every later
/// piece of work fails at once, so no later case shares the state of the stuck one.
/// </remarks>
internal static class StaWorker
{
    /// <summary>The default time that a piece of work may take; a command that waits for a window would take longer.</summary>
    public static readonly TimeSpan DefaultTimeout = TimeSpan.FromSeconds(60);

    private static string? s_poisonedBy;

    /// <summary>Runs work on a new STA thread and returns its result.</summary>
    /// <typeparam name="T">The type of the result.</typeparam>
    /// <param name="what">What the work is, for the failure messages.</param>
    /// <param name="work">The work.</param>
    /// <param name="timeout">How long to wait for the work, or <see langword="null"/> for <see cref="DefaultTimeout"/>.</param>
    /// <param name="culture">The culture of the thread, or <see langword="null"/> for the invariant culture.</param>
    public static T Run<T>(string what, Func<T> work, TimeSpan? timeout = null, CultureInfo? culture = null)
    {
        if (s_poisonedBy is not null)
            Assert.Fail($"{what} was not started: the work \"{s_poisonedBy}\" did not finish earlier and may still hold its services, so this run is poisoned.");

        var completion = new TaskCompletionSource<T>();

        // The application of the view tests belongs to their thread: the editor code of a case must not find it (see NoApplicationScope). Work that
        // a view test left queued on that thread runs first, while the application is still there.
        FlushApplicationDispatcher();

        using var headless = new NoApplicationScope();

        var thread = new Thread(() =>
        {
            Thread.CurrentThread.CurrentCulture = culture ?? CultureInfo.InvariantCulture;
            Thread.CurrentThread.CurrentUICulture = culture ?? CultureInfo.InvariantCulture;

            try
            {
                completion.SetResult(work());
            }
            catch (Exception exception)
            {
                completion.SetException(exception);
            }
        });

        thread.SetApartmentState(ApartmentState.STA);
        thread.IsBackground = true;
        thread.Start();

        TimeSpan limit = timeout ?? DefaultTimeout;

        if (!thread.Join(limit))
        {
            s_poisonedBy = what;
            Assert.Fail($"{what} did not finish within {limit.TotalSeconds:0} seconds; it probably waits for a window. The run is poisoned: the later work fails at once.");
        }

        if (completion.Task.Exception is { } failure)
            throw new InvalidOperationException($"{what} failed: {failure.InnerException?.Message}", failure.InnerException);

        return completion.Task.Result;
    }

    private static void FlushApplicationDispatcher()
    {
        if (Application.Current?.Dispatcher is { HasShutdownStarted: false } dispatcher)
            dispatcher.Invoke(static () => { }, DispatcherPriority.ApplicationIdle, CancellationToken.None, TimeSpan.FromSeconds(10));
    }
}
