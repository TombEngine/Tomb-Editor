using System;
using Microsoft.Extensions.Logging;
using Nickelony.Toolkit.Commands;
using TombLib.Workbench.Commands;
using TombLib.WPF.Services.Abstract;

namespace TombLib.Workbench.Wpf.Commands;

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
    private readonly string _caption;
    private readonly ILogger? _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="CommandFailureReporter"/> class and starts listening.
    /// </summary>
    /// <param name="host">The host whose runs are watched.</param>
    /// <param name="messages">Shows the error.</param>
    /// <param name="caption">The caption of the error box, usually the name of the program.</param>
    /// <param name="logger">Receives the whole exception of a failed run, which the box does not show, or <see langword="null"/> to log nowhere.</param>
    public CommandFailureReporter(CommandHost host, IMessageService messages, string caption, ILogger? logger = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(caption);

        _messages = messages;
        _caption = caption;
        _logger = logger;

        host.CommandRunCompleted += HandleCommandRunCompleted;
    }

    private void HandleCommandRunCompleted(object? sender, CommandRunCompletedEventArgs e)
    {
        if (e.Result.Outcome is not CommandRunOutcome.Failed)
            return;

        string message = e.Result.Exception?.Message ?? e.Result.Message ?? e.Request.CommandId;

        _logger?.LogError(e.Result.Exception, "The command {CommandId} that the user started failed.", e.Request.CommandId);
        _messages.ShowError(message, _caption);
    }
}
