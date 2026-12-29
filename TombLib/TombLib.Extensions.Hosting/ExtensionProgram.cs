using Microsoft.Extensions.Logging;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace TombLib.Extensions.Hosting;

/// <summary>
/// Tells the extensions about the program: what it is, when the user can work with it and when it ends.
/// </summary>
/// <param name="environment">Names the program.</param>
/// <param name="notices">Calls the extensions.</param>
/// <param name="logger">Takes what the extensions did not end in time.</param>
public sealed class ExtensionProgram(ExtensionEnvironment environment, ExtensionNotices notices, ILogger<ExtensionProgram>? logger = null) : IProgram
{
    /// <summary>The longest time that a program waits for its extensions when it ends.</summary>
    public static readonly TimeSpan EndingLimit = TimeSpan.FromSeconds(5);

    // It lives as long as the process: work that goes on past the end can still ask its token.
    private readonly CancellationTokenSource _ending = new();

    /// <inheritdoc />
    public event Func<ProgramNotice, Task>? Ready;

    /// <inheritdoc />
    public event Func<ProgramNotice, Task>? Ending;

    /// <inheritdoc />
    public string Id => environment.ProgramId;

    /// <inheritdoc />
    public string Name => environment.ProgramName;

    /// <inheritdoc />
    public CancellationToken CancellationToken => _ending.Token;

    /// <summary>Gets whether the main window was shown.</summary>
    public bool IsReady { get; private set; }

    /// <summary>Tells the extensions that the main window is shown. The program calls it once. When the user has closed the window by then, they hear only of the end.</summary>
    public void AnnounceReady()
    {
        if (CancellationToken.IsCancellationRequested)
            return;

        IsReady = true;
        notices.Raise(Ready, new ProgramNotice(CancellationToken));
    }

    /// <summary>
    /// Ends the work of the extensions and tells them that the user has closed the program. The program calls it once, while the UI thread still runs, and keeps it running until the task ends.
    /// </summary>
    /// <param name="limit">The longest time to wait, or <see langword="null"/> for <see cref="EndingLimit"/>.</param>
    /// <returns>A task that ends when the extensions have ended or the time is over. It does not fail.</returns>
    public async Task EndAsync(TimeSpan? limit = null)
    {
        // It is not disposed, because an extension that is late can still ask it.
        var time = new CancellationTokenSource();

        // What listens to the token is code of the extensions, which must neither hold up the UI thread nor throw into the program.
        Task cancel = _ending.CancelAsync();
        Task all = Task.WhenAll(cancel, notices.RaiseAsync(Ending, _ => new ProgramNotice(time.Token)));

        try
        {
            await all.WaitAsync(limit ?? EndingLimit);
        }
        catch (TimeoutException)
        {
            logger?.LogWarning("The program ends although an extension still works.");
            _ = time.CancelAsync();
        }
        catch (Exception exception)
        {
            logger?.LogError(exception, "An extension failed when its work was cancelled.");
        }
    }
}
