#nullable enable

using Nickelony.Toolkit.Commands;
using System;
using TombLib.Workbench.Commands;
using TombLib.WPF.Services.Abstract;

namespace SoundTool.Commands;

/// <summary>
/// Tells the user when a command that the user started failed: the operations of the commands of the kinds Action and Query show nothing themselves
/// (an agent that runs them must never wait for a dialog), so the failure is shown here, from the history of the host.
/// </summary>
/// <remarks>
/// <see cref="CommandHost.CommandRunCompleted"/> is the history of the runs of the menus, buttons and keys. The agent bridge runs through a runner of its own
/// (<see cref="CommandHost.CreateRunner"/>), so an agent run never reaches this class and an agent never causes a message box; the agent gets the failed result.
/// </remarks>
public sealed class CommandFailureReporter
{
    private readonly IMessageService _messages;

    /// <summary>
    /// Initializes a new instance of the <see cref="CommandFailureReporter"/> class and starts listening.
    /// </summary>
    /// <param name="host">The host whose runs are watched.</param>
    /// <param name="messages">Shows the error.</param>
    public CommandFailureReporter(CommandHost host, IMessageService messages)
    {
        _messages = messages;

        host.CommandRunCompleted += HandleCommandRunCompleted;
    }

    private void HandleCommandRunCompleted(object? sender, CommandRunCompletedEventArgs e)
    {
        if (e.Result.Outcome is not CommandRunOutcome.Failed)
            return;

        string message = e.Result.Exception?.Message ?? e.Result.Message ?? e.Request.CommandId;

        _messages.ShowError(message, "SoundTool");
    }
}
