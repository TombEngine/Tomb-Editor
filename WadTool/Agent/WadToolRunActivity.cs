#nullable enable

using Nickelony.Toolkit.Commands;
using System;
using System.Threading;
using System.Threading.Tasks;
using WadTool.Commands;

namespace WadTool.Agent;

/// <summary>
/// Counts what the user is doing that an agent must not interrupt: the runs of commands that the user started and that have not ended yet (with the dialogs and the editor windows
/// that such a run keeps open), and the questions that WadTool asks outside a run (the question about unsaved changes when the window closes, the load of the files at startup).
/// </summary>
/// <remarks>
/// The agent bridge refuses the runs of an agent while the count is not zero (DECISIONS-SUITE G.24, G.27): a command that asks the user a question, or opens an editor, pumps messages
/// while it waits, and a change that an agent made in the meantime would be overwritten by the answer or saved with the wad. The runs that an agent started are not counted
/// (<see cref="WadToolRunOrigin"/>), so an agent never blocks itself. The class is a source of undo groups of the command host, which opens one for every run of an action or an
/// interactive command, so the count follows the runs that can change the wad or open a window; a query reads only and is not counted. What is not a run of a command uses
/// <see cref="BeginUserRun()"/>.
/// </remarks>
public sealed class WadToolRunActivity
{
    private readonly object _gate = new();

    private int _userRuns;
    private TaskCompletionSource? _idle;

    /// <summary>Gets a value indicating whether the user is running a command or answering a question now.</summary>
    public bool IsUserRunInProgress
    {
        get
        {
            lock (_gate)
                return _userRuns > 0;
        }
    }

    /// <summary>Opens the record of a run, as a source of undo groups of the command host does.</summary>
    /// <param name="descriptor">The command that starts to run.</param>
    /// <returns>What ends the record when the run ends, or <see langword="null"/> for the run of an agent.</returns>
    public IDisposable? Begin(CommandDescriptor descriptor)
        => WadToolRunOrigin.IsAgentRun ? null : BeginUserRun();

    /// <summary>Opens the record of something that the user is doing outside a run of a command, such as the question about unsaved changes.</summary>
    /// <returns>What ends the record when the question is answered.</returns>
    public IDisposable BeginUserRun()
    {
        lock (_gate)
            _userRuns++;

        return new Run(this);
    }

    /// <summary>Waits until the user is not running a command or answering a question.</summary>
    /// <param name="cancellationToken">Ends the wait.</param>
    /// <returns>A task that ends at once when nothing is in progress.</returns>
    public Task WhenIdleAsync(CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            if (_userRuns == 0)
                return Task.CompletedTask;

            _idle ??= new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

            return _idle.Task.WaitAsync(cancellationToken);
        }
    }

    private void End()
    {
        TaskCompletionSource? idle = null;

        lock (_gate)
        {
            if (--_userRuns == 0)
            {
                idle = _idle;
                _idle = null;
            }
        }

        idle?.TrySetResult();
    }

    private sealed class Run(WadToolRunActivity owner) : IDisposable
    {
        private int _isDisposed;

        public void Dispose()
        {
            if (Interlocked.Exchange(ref _isDisposed, 1) == 0)
                owner.End();
        }
    }
}
