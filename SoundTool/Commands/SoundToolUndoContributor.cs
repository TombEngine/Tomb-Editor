#nullable enable

using Nickelony.Toolkit.Commands;
using Nickelony.Toolkit.KeyBindings;
using Nickelony.Toolkit.Undo;
using Nickelony.Toolkit.Undo.Commands;
using System;
using System.Collections.Generic;
using System.Linq;
using TombLib.Workbench.Commands;
using TombLib.Workbench.Keys;
using TombLib.WPF.Services.Abstract;

namespace SoundTool.Commands;

/// <summary>
/// Gives <c>edit.undo</c> and <c>edit.redo</c> of the Toolkit to the command host, with their keys, and makes every command run (of the menus, the keys and the agents) one undo step.
/// </summary>
/// <remarks>
/// <para>
/// The host calls <see cref="CreateCommands"/> with itself, which is where the group source is added: <see cref="UndoCommandSet.BeginGroup"/> opens a group for every run of a command
/// that changes state, on the runner of the host and on the runner that the agent bridge creates with <see cref="CommandHost.CreateRunner"/>, because both open their groups through the host.
/// <see cref="UndoCommandSet.Attach"/> tells the runner of the host to read the titles and the availability of the two commands again when the history changes.
/// </para>
/// <para>
/// A batch of the agent bridge (the <c>run_batch</c> tool) opens one step for all its runs through <see cref="UndoCommandSet.BeginBatch(string)"/>, which the host takes as a batch source:
/// the group of each run joins it, so the batch is one step, which the runner keeps or takes back whole. The two undo commands open no group, so a batch that holds one ends before it runs.
/// </para>
/// <para>
/// Both commands are Editor commands (<see cref="KeyScope.Editor"/>): while a text input has the focus (see <see cref="SoundEditingFocus"/>) the key belongs to the text box, which has an undo of its own.
/// The keys are Ctrl+Z for Undo, and Ctrl+Y and Ctrl+Shift+Z for Redo.
/// </para>
/// </remarks>
public sealed class SoundToolUndoContributor : ICommandContributor, IKeyBindingContributor
{
    private readonly UndoCommandSet _undo;
    private readonly UndoTracker _tracker;
    private readonly ILocalizationService _text;

    /// <summary>
    /// Initializes a new instance of the <see cref="SoundToolUndoContributor"/> class.
    /// </summary>
    /// <param name="undo">The undo and redo commands over the history of the catalog.</param>
    /// <param name="tracker">The tracker whose active history the commands follow, which names the next step in their titles.</param>
    /// <param name="text">The texts of the titles.</param>
    public SoundToolUndoContributor(UndoCommandSet undo, UndoTracker tracker, ILocalizationService text)
    {
        _undo = undo;
        _tracker = tracker;
        _text = text;
    }

    /// <inheritdoc />
    public string Contributor => "undo";

    /// <inheritdoc />
    /// <exception cref="InvalidOperationException">The notifier is not the command host, which owns the runners that the undo groups open on.</exception>
    public IEnumerable<CommandDescriptor> CreateCommands(ICommandStateNotifier state)
    {
        if (state is not CommandHost host)
            throw new InvalidOperationException("The undo commands are registered by the command host, which opens the undo groups of the runs.");

        host.AddUndoGroupSource(_undo.BeginGroup);
        host.AddBatchUndoSource(_undo.BeginBatch);
        _undo.Attach(host.Runner);

        return [.. _undo.Commands.Select(Localize)];
    }

    /// <inheritdoc />
    public IEnumerable<WorkbenchKeyBinding> CreateKeyBindings(PrimaryModifierProfile primary)
    {
        yield return WorkbenchKeyBinding.Create(UndoCommandSet.UndoCommandId, KeyScope.Editor, primary.Stroke(KeyCode.Z));
        yield return WorkbenchKeyBinding.Create(UndoCommandSet.RedoCommandId, KeyScope.Editor, primary.Stroke(KeyCode.Y), primary.Stroke(KeyCode.Z, KeyModifiers.Shift));
    }

    // The title, the category and the title with the next step ("Undo Edit volume") speak the language of the program; the Toolkit makes the last one in English.
    private CommandDescriptor Localize(CommandDescriptor descriptor)
    {
        bool isUndo = descriptor.Id == UndoCommandSet.UndoCommandId;

        return descriptor
            .WithTitle(_text["~SoundTool.Commands." + (isUndo ? "EditUndo" : "EditRedo")])
            .WithCategory(_text["~SoundTool.Commands.CategoryEdit"])
            .WithContextTitle(() => GetNextTitle(isUndo));
    }

    private string? GetNextTitle(bool isUndo)
    {
        var history = _tracker.ActiveHistory;
        string? next = isUndo ? history?.NextUndoDescription : history?.NextRedoDescription;

        return next is null ? null : _text.Format("~SoundTool.Commands." + (isUndo ? "EditUndoNext" : "EditRedoNext"), next);
    }
}
