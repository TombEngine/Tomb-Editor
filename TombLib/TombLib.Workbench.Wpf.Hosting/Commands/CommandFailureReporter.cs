using System;
using Nickelony.Toolkit.Commands;
using TombLib.Workbench.Commands;
using TombLib.WPF.Services.Abstract;

namespace TombLib.Workbench.Wpf.Commands;

/// <summary>
/// Tells the user when a command that the user started failed: the operations of the commands of the kinds Action and Query show nothing themselves
/// (an agent that runs them must never wait for a dialog), so the failure is shown here, from the history of the host.
/// The box reads "&lt;command title&gt;: &lt;reason&gt;", so the user sees which command failed, whether it was started from a key, a menu or a button.
/// </summary>
/// <remarks>
/// <see cref="CommandHost.CommandRunCompleted"/> is the history of the runs of the menus, buttons and keys. The agent bridge runs through a runner of its own
/// (<see cref="CommandHost.CreateRunner"/>), so an agent run never reaches this class and an agent never causes a message box; the agent gets the failed result.
/// The title is the localized title of the command from the catalog of the host, or the id of the command when the catalog has no descriptor for it.
/// The class does not log: the host logs every failed run at the level Warning with its exception, and a second entry for the same failure would only repeat it.
/// </remarks>
public sealed class CommandFailureReporter
{
    private readonly CommandHost _host;
    private readonly IMessageService _messages;
    private readonly string _caption;
    private readonly Func<string, bool>? _isReported;

    /// <summary>
    /// Initializes a new instance of the <see cref="CommandFailureReporter"/> class and starts listening.
    /// </summary>
    /// <param name="host">The host whose runs are watched.</param>
    /// <param name="messages">Shows the error.</param>
    /// <param name="caption">The caption of the error box, usually the name of the program.</param>
    /// <param name="isReported">Tells whether the failure of the command with an id is shown, or <see langword="null"/> to show them all. A program whose own commands tell about their failures leaves them out.</param>
    public CommandFailureReporter(CommandHost host, IMessageService messages, string caption, Func<string, bool>? isReported = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(caption);

        _host = host;
        _messages = messages;
        _caption = caption;
        _isReported = isReported;

        host.CommandRunCompleted += HandleCommandRunCompleted;
    }

    private void HandleCommandRunCompleted(object? sender, CommandRunCompletedEventArgs e)
    {
        if (e.Result.Outcome is not CommandRunOutcome.Failed || _isReported?.Invoke(e.Request.CommandId) == false)
            return;

        string reason = e.Result.Exception?.Message ?? e.Result.Message ?? e.Request.CommandId;
        string title = _host.Catalog.TryGetDescriptor(e.Request.CommandId, out CommandDescriptor? descriptor) ? descriptor.Title : e.Request.CommandId;

        _messages.ShowError($"{title}: {reason}", _caption);
    }
}
