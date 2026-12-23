using System;
using System.Threading;

namespace TombLib.Workbench.AgentBridge;

/// <summary>
/// Tells who started a run of a command: the user, or an agent. The undo history of a tool records it as the author of the step, so the user sees in the Edit menu what an agent did,
/// and an agent can undo its own steps and no step of the user.
/// </summary>
/// <remarks>
/// <para>
/// The gate of the agent bridge (<see cref="AgentRunGuard.Begin"/>) calls <see cref="BeginAgentRun"/> around the runs that an agent starts, before the undo groups of the command host
/// open; the menus, the keys and the buttons need nothing, because a run is the user's by default.
/// </para>
/// <para>
/// The mark flows with the execution context, like every ambient value of .NET: a callback that is posted to the dispatcher during an agent run, and a task that the run starts, carry it.
/// A handler of a command that an agent can reach therefore posts no user command; one that does would have to clear the mark first.
/// </para>
/// </remarks>
public static class AgentRunOrigin
{
    /// <summary>The author of an undo step that the user made, as the undo history of the Toolkit records it.</summary>
    public const string UserAuthor = "user";

    /// <summary>The author of an undo step that an agent made, as the undo history of the Toolkit records it.</summary>
    public const string AgentAuthor = "agent";

    private static readonly AsyncLocal<bool> s_isAgent = new();

    /// <summary>Gets a value indicating whether the run in this flow was started by an agent.</summary>
    public static bool IsAgentRun => s_isAgent.Value;

    /// <summary>Gets the author of the undo step of the run in this flow: <see cref="AgentAuthor"/> in a run of an agent, otherwise <see cref="UserAuthor"/>.</summary>
    public static string UndoAuthor => IsAgentRun ? AgentAuthor : UserAuthor;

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
