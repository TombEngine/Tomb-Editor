using Nickelony.Toolkit.AsyncCoordination.Threading;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace TombLib.Workbench.Threading;

/// <summary>
/// Lets a service announce on the UI thread, to which the views belong, what work in the background tells it.
/// </summary>
public static class UiThreadExtensions
{
    /// <summary>Gets a value that tells whether the caller may talk to the views: it runs on the UI thread, or the program has none.</summary>
    /// <param name="dispatcher">The dispatcher of the UI thread, or <see langword="null"/> when the program has none.</param>
    /// <returns><see langword="true"/> when nothing has to move to another thread.</returns>
    public static bool IsUiThread(this IUiDispatcher? dispatcher)
        => dispatcher is null || dispatcher.CheckAccess();

    /// <summary>
    /// Runs an action on the UI thread; the caller goes on when it ended. An action that comes after the UI thread ended is dropped, because the program ended with it and nobody is
    /// left to hear anything.
    /// </summary>
    /// <param name="dispatcher">The dispatcher of the UI thread, or <see langword="null"/> to run the action on the thread of the caller.</param>
    /// <param name="action">The action.</param>
    public static void RunOnUiThread(this IUiDispatcher? dispatcher, Action action)
    {
        if (dispatcher is null || dispatcher.CheckAccess())
        {
            action();
            return;
        }

        bool isStarted = false;

        try
        {
            dispatcher.Invoke(() =>
            {
                isStarted = true;
                action();
            });
        }
        catch (OperationCanceledException) when (!isStarted)
        {
            // The UI thread ended before it came to the action.
        }
    }

    /// <summary>
    /// Runs a function on the UI thread without holding up the caller. On the UI thread it runs at once.
    /// </summary>
    /// <typeparam name="T">The type of the result.</typeparam>
    /// <param name="dispatcher">The dispatcher of the UI thread, or <see langword="null"/> to run the function on the thread of the caller.</param>
    /// <param name="function">The function.</param>
    /// <param name="cancellationToken">Cancels a call that waits for the UI thread. One that has begun goes on.</param>
    /// <returns>The result. The task is canceled when the UI thread has ended.</returns>
    public static Task<T> RunOnUiThreadAsync<T>(this IUiDispatcher? dispatcher, Func<T> function, CancellationToken cancellationToken)
    {
        if (cancellationToken.IsCancellationRequested)
            return Task.FromCanceled<T>(cancellationToken);

        return dispatcher is null ? Task.FromResult(function()) : dispatcher.InvokeAsync(function, cancellationToken);
    }
}
