using System;
using System.Collections.Generic;
using Nickelony.Toolkit.Commands;

namespace TombLib.Workbench.AgentBridge;

/// <summary>
/// The settings of an <see cref="AgentBridgeHost"/>.
/// </summary>
public sealed record AgentBridgeOptions
{
    /// <summary>The default name of the bridge, which an agent's relay and the pipe name derive from.</summary>
    public const string DefaultName = "tombide";

    /// <summary>The argument that starts the executable as the relay of an agent instead of as a window.</summary>
    public const string DefaultRelayArgument = "--mcp-relay";

    /// <summary>
    /// Gets the name of the bridge: at most 24 letters, digits, <c>.</c>, <c>-</c> or <c>_</c>. The pipe name derives from it and
    /// from the current user, so a second running instance of the application needs its own name.
    /// </summary>
    public string Name { get; init; } = DefaultName;

    /// <summary>
    /// Gets the text that tells an agent about the application, such as how positions are counted and which command edits a
    /// document. The policy of the bridge (the approval, its time limit, the refusal wait) is added by the library.
    /// </summary>
    public string? Instructions { get; init; }

    /// <summary>Gets how long the user has to answer an approval question before the call ends as refused.</summary>
    public TimeSpan ApprovalTimeout { get; init; } = TimeSpan.FromMinutes(1);

    /// <summary>Gets how long the same command is refused without a new question after the user refused it.</summary>
    public TimeSpan RefusalCooldown { get; init; } = TimeSpan.FromSeconds(30);

    /// <summary>
    /// Gets the arguments that start the executable as the relay of an agent. They must match the check the entry point makes
    /// before it creates a window.
    /// </summary>
    public IReadOnlyList<string> RelayArguments { get; init; } = [DefaultRelayArgument];

    /// <summary>
    /// Gets the gate that every run of an action of an agent passes before the undo groups of the host open, or <see langword="null"/> for none. A query opens no undo group, so it
    /// passes no gate. The gate receives the command, may throw to refuse the run (the agent gets a failed run), and returns what the runner disposes when the run ends. An application
    /// uses it to label the steps of an agent and to refuse a run while the user is busy (<see cref="Commands.CommandHost.CreateRunner"/>).
    /// </summary>
    public Func<CommandDescriptor, IDisposable?>? BeginRun { get; init; }

    /// <summary>
    /// Gets a check that every call of an agent passes before a command is shown or run, or <see langword="null"/> for none (every command that the rule lists is open). It runs on a thread of the
    /// bridge, once for each listed command of the rule and each call, so it reads no UI state; a check that does I/O is paid for on every call. A command for which it answers
    /// <see langword="false"/> is not found, as one that the rule does not list, and the agent gets no text of the host. An application uses it for a command that opens no undo group (a query), which <see cref="BeginRun"/> never sees.
    /// </summary>
    public Func<CommandDescriptor, bool>? IsOpenFor { get; init; }

    /// <summary>
    /// Gets the check whether an action of an agent runs without asking the user, as the mode of the tool says (<see cref="AgentToolSwitch.RunsWithoutAsking"/>), or
    /// <see langword="null"/> to ask about every action. It runs on the thread that runs the command handlers, once for each action an agent asks to run that has no approval
    /// yet, so a change of the mode applies to the next call. A query never asks the user, whatever it answers.
    /// </summary>
    public Func<CommandDescriptor, bool>? RunsWithoutAsking { get; init; }
}
