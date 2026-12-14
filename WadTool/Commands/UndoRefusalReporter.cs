#nullable enable

using Nickelony.Toolkit.Commands;
using Nickelony.Toolkit.Undo;
using Nickelony.Toolkit.Undo.Commands;
using TombLib.Workbench.Commands;
using TombLib.WPF.Services.Abstract;

namespace WadTool.Commands;

/// <summary>
/// Tells the user when an undo or a redo that the user started was refused: the Toolkit answers a refusal as data of a completed run, so no failure reporter sees it, and a step that
/// leaves the menu with nothing visible happening would look like a lost key.
/// </summary>
/// <remarks>
/// <see cref="CommandHost.CommandRunCompleted"/> is the history of the runs of the menus, buttons and keys; an agent run goes through a runner of its own and gets the refusal in its answer.
/// The history marks the wad unsaved at the refusal itself (<see cref="History.WadHistory"/>), for every runner.
/// </remarks>
public sealed class UndoRefusalReporter
{
    private readonly IMessageService _messages;
    private readonly string _caption;

    /// <summary>Initializes a new instance of the <see cref="UndoRefusalReporter"/> class and starts listening.</summary>
    /// <param name="host">The host whose runs are watched.</param>
    /// <param name="messages">Shows the reason.</param>
    /// <param name="caption">The caption of the message, usually the name of the program.</param>
    public UndoRefusalReporter(CommandHost host, IMessageService messages, string caption)
    {
        _messages = messages;
        _caption = caption;

        host.CommandRunCompleted += HandleCommandRunCompleted;
    }

    private void HandleCommandRunCompleted(object? sender, CommandRunCompletedEventArgs e)
    {
        bool isUndoOrRedo = e.Request.CommandId == UndoCommandSet.UndoCommandId || e.Request.CommandId == UndoCommandSet.RedoCommandId;

        if (e.Result.Outcome is not CommandRunOutcome.Completed || !isUndoOrRedo)
            return;

        if (e.Result.ReadValue<UndoCommandResult>() is { Outcome: UndoOutcome.Refused } result)
            _messages.ShowInformation(result.Message ?? result.Description ?? e.Request.CommandId, _caption);
    }
}
