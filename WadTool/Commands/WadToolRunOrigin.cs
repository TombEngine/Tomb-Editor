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
/// runner of the host, which also opens the undo group) and not through the server's own runner. The same decorator refuses an agent run while any user run of the host is in
/// progress, its questions and editor windows included (DECISIONS-SUITE G.24): the questions of a command and the editors run outside the record of a step and pump messages, so a guard
/// on <see cref="History.WadHistory.IsRecording"/> alone would never fire, while an agent that changes the wad during a question would be overwritten by the answer.
/// The mark flows with the execution context, like every ambient value of .NET: a callback that is posted to the dispatcher during an agent run, and a task that the run starts,
/// carry it. No handler of the commands that an agent can reach posts anything, so no user command starts from such a callback today; a command that does would have to clear the mark
/// first.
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
