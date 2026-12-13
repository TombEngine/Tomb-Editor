#nullable enable

using Nickelony.Toolkit.Commands;
using TombLib.Workbench.Commands;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Commands;

/// <summary>
/// Tells the user when a command that the user started from a key, a menu or a button failed.
/// </summary>
/// <remarks>
/// <para>
/// A command that the old key filter or a menu ran reached the exception handler of the application when it threw, which logged it and asked whether to go on. A command that runs through
/// the command host is a failed run with a line in the log and no box, so the reporter shows the failure from the history of the host (<see cref="CommandHost.CommandRunCompleted"/>).
/// The legacy commands that show a box of their own return normally and are no failed run, so there is no double report.
/// </para>
/// <para>
/// The agent bridge runs through a runner of its own (<see cref="CommandHost.CreateRunner"/>) and never reaches this class, so an agent never causes a message box.
/// </para>
/// <para>
/// <b>Temporary copy.</b> Replaced by the type in <c>TombLib.Workbench.Wpf.Hosting</c> after the WadTool merge (DECISIONS G.19), which has this public shape: the constructor takes the host, the
/// message service and the caption.
/// </para>
/// </remarks>
public sealed class CommandFailureReporter
{
    private readonly CommandHost _host;
    private readonly IMessageService _messages;
    private readonly string _caption;

    /// <summary>
    /// Initializes a new instance of the <see cref="CommandFailureReporter"/> class and starts listening.
    /// </summary>
    /// <param name="host">The host whose runs are watched.</param>
    /// <param name="messages">Shows the error.</param>
    /// <param name="caption">The caption of the message box, the name of the program.</param>
    public CommandFailureReporter(CommandHost host, IMessageService messages, string caption)
    {
        _host = host;
        _messages = messages;
        _caption = caption;

        host.CommandRunCompleted += HandleCommandRunCompleted;
    }

    private void HandleCommandRunCompleted(object? sender, CommandRunCompletedEventArgs e)
    {
        if (e.Result.Outcome is not CommandRunOutcome.Failed)
            return;

        string reason = e.Result.Exception?.Message ?? e.Result.Message ?? e.Request.CommandId;
        string title = _host.Catalog.TryGetDescriptor(e.Request.CommandId, out CommandDescriptor? descriptor) ? descriptor.Title : e.Request.CommandId;

        _messages.ShowError($"{title}: {reason}", _caption);
    }
}
