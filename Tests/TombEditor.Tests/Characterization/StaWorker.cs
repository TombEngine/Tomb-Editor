using System.Globalization;

namespace TombEditor.Tests.Characterization;

/// <summary>
/// Runs a piece of work on its own STA thread: with the invariant culture (the text of a golden must not depend on the culture of the machine), with a
/// timeout, and with the exception of the work passed back to the test.
/// </summary>
internal static class StaWorker
{
    /// <summary>The default time that a piece of work may take; a command that waits for a window would take longer.</summary>
    public static readonly TimeSpan DefaultTimeout = TimeSpan.FromSeconds(60);

    /// <summary>Runs work on a new STA thread and returns its result.</summary>
    /// <typeparam name="T">The type of the result.</typeparam>
    /// <param name="what">What the work is, for the failure messages.</param>
    /// <param name="work">The work.</param>
    /// <param name="timeout">How long to wait for the work, or <see langword="null"/> for <see cref="DefaultTimeout"/>.</param>
    public static T Run<T>(string what, Func<T> work, TimeSpan? timeout = null)
    {
        var completion = new TaskCompletionSource<T>();

        var thread = new Thread(() =>
        {
            Thread.CurrentThread.CurrentCulture = CultureInfo.InvariantCulture;
            Thread.CurrentThread.CurrentUICulture = CultureInfo.InvariantCulture;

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
            Assert.Fail($"{what} did not finish within {limit.TotalSeconds:0} seconds; it probably waits for a window.");

        if (completion.Task.Exception is { } failure)
            throw new InvalidOperationException($"{what} failed: {failure.InnerException?.Message}", failure.InnerException);

        return completion.Task.Result;
    }
}
