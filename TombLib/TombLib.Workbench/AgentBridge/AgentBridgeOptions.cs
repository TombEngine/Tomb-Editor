using System;
using System.Text.Json;
using Nickelony.Toolkit.Commands;
using TombLib.Workbench.AgentBridge.Instances;

namespace TombLib.Workbench.AgentBridge;

/// <summary>
/// The settings of an <see cref="AgentBridgeHost"/>.
/// </summary>
public sealed record AgentBridgeOptions
{
    /// <summary>The argument that starts the executable as the relay of an agent instead of as a window.</summary>
    public const string DefaultRelayArgument = "--mcp-relay";

    /// <summary>
    /// Gets the name of the bridge: at most 24 letters, digits, <c>.</c>, <c>-</c> or <c>_</c>. The pipe name derives from it and from the current user, so every running
    /// bridge needs a name of its own: a tool makes one for each bridge with <see cref="AgentInstance.CreateBridgeName"/>. <see cref="AgentBridgeHost.Start"/> refuses the empty
    /// default as an invalid name.
    /// </summary>
    public string Name { get; init; } = string.Empty;

    /// <summary>
    /// Gets where the bridge enters itself in the list of the running instances while it serves, so the relay of an agent finds it and can tell it from the other windows of the
    /// tool, or <see langword="null"/> to stay out of the list, where no relay finds it.
    /// </summary>
    public AgentInstanceListing? Listing { get; init; }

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
    /// Gets the gate that every run of an action of an agent passes before the undo groups of the host open, or <see langword="null"/> for none. A query opens no undo group, so it
    /// passes no gate. The gate receives the command, may throw to refuse the run (the agent gets a failed run), and returns what the runner disposes when the run ends. An application
    /// uses it to label the steps of an agent and to refuse a run while the user is busy (<see cref="Commands.CommandHost.CreateRunner"/>).
    /// </summary>
    public Func<CommandDescriptor, IDisposable?>? BeginRun { get; init; }

    /// <summary>
    /// Gets the gate that every batch of an agent (the <c>run_batch</c> tool) passes before its undo step opens, or <see langword="null"/> for none. It receives the title of the batch,
    /// may throw to refuse it (the agent gets a failed batch and no command runs), and returns what the runner disposes when the batch is kept or taken back. Every command of the
    /// batch passes <see cref="BeginRun"/> as well. An application uses it to label the step of the batch as a step of an agent and to refuse a batch while the user is busy
    /// (<see cref="Commands.CommandHost.CreateRunner"/>). The bridge offers batches only when the application keeps an undo history that can take one back
    /// (<see cref="Commands.CommandHost.AddBatchUndoSource"/>).
    /// </summary>
    public Func<string, IDisposable?>? BeginBatch { get; init; }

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

    /// <summary>
    /// Gets the check whether the mode of the tool asks about nothing (<see cref="AgentToolSwitch.IsFullControl"/>), or <see langword="null"/> when no mode does. The bridge calls it only for a
    /// call that asks although <see cref="RunsWithoutAsking"/> lets the command run (<see cref="AgentCallEffect.AsksInAuto"/>).
    /// </summary>
    public Func<bool>? IsFullControl { get; init; }

    /// <summary>
    /// Gets the function that tells what a call of an action would do now, from the command and its arguments, or <see langword="null"/> for none. It answers <see langword="null"/> for a
    /// command that it does not know, and a description for every call of one that it does, with or without a text. It runs on the thread that runs the command handlers, before the user is
    /// asked; when it throws, the call ends as refused.
    /// </summary>
    public Func<CommandDescriptor, JsonElement?, AgentCallEffect?>? DescribeCall { get; init; }
}
