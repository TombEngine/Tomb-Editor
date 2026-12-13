#nullable enable

using System;
using System.Threading;

namespace WadTool.Commands;

/// <summary>
/// Tells the undo history who started a run of a command: the user, or an agent. A step that an agent made carries a label, so the user sees in the Edit menu what an agent did.
/// </summary>
/// <remarks>
/// The agent bridge calls <see cref="BeginAgentRun"/> around the runs that it starts; the menus, the keys and the buttons need nothing, because a run is the user's by default.
/// The Toolkit command server (<c>CommandMcpServer</c>) has no hook around the runs of its tools, so the bridge of step 7 starts them through a runner that marks the run (a decorator of the
/// runner of the host, which also opens the undo group) and not through the server's own runner. The same decorator refuses an agent run while a user step records
/// (<see cref="History.WadHistory.IsRecording"/>): a command that asks the user questions pumps messages, and a second change that began meanwhile would be recorded twice and fail
/// at <see cref="History.WadHistory.Begin"/> (DECISIONS-SUITE G.24).
/// </remarks>
public static class WadToolRunOrigin
{
    private static readonly AsyncLocal<bool> s_isAgent = new();

    /// <summary>Gets a value indicating whether the run in this flow was started by an agent.</summary>
    public static bool IsAgentRun => s_isAgent.Value;

    /// <summary>Marks the runs in this flow as the runs of an agent until the returned handle is disposed.</summary>
    /// <returns>The handle that ends the mark.</returns>
    public static IDisposable BeginAgentRun()
    {
        var scope = new Scope(s_isAgent.Value);

        s_isAgent.Value = true;

        return scope;
    }

    private sealed class Scope(bool previous) : IDisposable
    {
        // The mark returns to what it was, so a run that an agent starts inside the run of an agent leaves the outer mark set.
        public void Dispose()
            => s_isAgent.Value = previous;
    }
}
