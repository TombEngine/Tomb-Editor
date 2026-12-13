#nullable enable

using System;
using System.Threading;

namespace WadTool.Commands;

/// <summary>
/// Tells the undo history who started a run of a command: the user, or an agent. A step that an agent made carries a label, so the user sees in the Edit menu what an agent did.
/// </summary>
/// <remarks>The agent bridge calls <see cref="BeginAgentRun"/> around the runs that it starts; the menus, the keys and the buttons need nothing, because a run is the user's by default.</remarks>
public static class WadToolRunOrigin
{
    private static readonly AsyncLocal<bool> s_isAgent = new();

    /// <summary>Gets a value indicating whether the run in this flow was started by an agent.</summary>
    public static bool IsAgentRun => s_isAgent.Value;

    /// <summary>Marks the runs in this flow as the runs of an agent until the returned handle is disposed.</summary>
    /// <returns>The handle that ends the mark.</returns>
    public static IDisposable BeginAgentRun()
    {
        s_isAgent.Value = true;

        return new Scope();
    }

    private sealed class Scope : IDisposable
    {
        public void Dispose()
            => s_isAgent.Value = false;
    }
}
