#nullable enable

using Nickelony.Toolkit.Commands;
using System;
using System.Threading;
using WadTool.Commands;

namespace WadTool.Agent;

/// <summary>
/// Counts the runs of commands that the user started and that have not ended yet, which includes the dialogs and the editor windows that such a run keeps open.
/// </summary>
/// <remarks>
/// The agent bridge refuses the runs of an agent while the count is not zero (DECISIONS-SUITE G.24): a command that asks the user a question, or opens an editor, pumps messages while
/// it waits, and a change that an agent made in the meantime would be overwritten by the answer or ended by the barrier of the editor. The runs that an agent started are not counted
/// (<see cref="WadToolRunOrigin"/>), so an agent never blocks itself. The class is a source of undo groups of the command host, which opens one for every run of an action or an
/// interactive command, so the count follows exactly the runs that can change the wad or open a window; a query reads only and is not counted.
/// </remarks>
public sealed class WadToolRunActivity
{
    private int _userRuns;

    /// <summary>Gets a value indicating whether a run that the user started is in progress.</summary>
    public bool IsUserRunInProgress => Volatile.Read(ref _userRuns) > 0;

    /// <summary>Opens the record of a run, as a source of undo groups of the command host does.</summary>
    /// <param name="descriptor">The command that starts to run.</param>
    /// <returns>What ends the record when the run ends, or <see langword="null"/> for the run of an agent.</returns>
    public IDisposable? Begin(CommandDescriptor descriptor)
    {
        if (WadToolRunOrigin.IsAgentRun)
            return null;

        _ = Interlocked.Increment(ref _userRuns);

        return new Run(this);
    }

    private sealed class Run(WadToolRunActivity owner) : IDisposable
    {
        private int _isDisposed;

        public void Dispose()
        {
            if (Interlocked.Exchange(ref _isDisposed, 1) == 0)
                _ = Interlocked.Decrement(ref owner._userRuns);
        }
    }
}
