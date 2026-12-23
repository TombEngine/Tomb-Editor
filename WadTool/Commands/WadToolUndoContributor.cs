#nullable enable

using Nickelony.Toolkit.Commands;
using Nickelony.Toolkit.KeyBindings;
using Nickelony.Toolkit.Undo;
using Nickelony.Toolkit.Undo.Commands;
using System;
using System.Collections.Generic;
using System.Linq;
using TombLib.Workbench.AgentBridge;
using TombLib.Workbench.Commands;
using TombLib.Workbench.Keys;
using TombLib.WPF.Services.Abstract;

namespace WadTool.Commands;

/// <summary>
/// Gives <c>edit.undo</c> and <c>edit.redo</c> of the Toolkit to the command host, with their keys, and makes every command run (of the menus, the keys and the agents) one undo step.
/// </summary>
/// <remarks>
/// <para>
/// The host calls <see cref="CreateCommands"/> with itself, which is where the group source is added: a group opens for every run of a command that may change the wad, on the runner of
/// the host and on the runner that the agent bridge creates with <see cref="CommandHost.CreateRunner"/>, because both open their groups through the host. The step is named by the title of
/// the command, and by the title with a label when an agent started the run (<see cref="AgentRunOrigin"/>).
/// </para>
/// <para>
/// A batch of the agent bridge (the <c>run_batch</c> tool) opens one step for all its runs through <see cref="UndoCommandSet.BeginBatch(string)"/>, which the host takes as a batch source:
/// the group of each run joins it, so the batch is one step, named by the title of the batch with the label of an agent, which the runner keeps or takes back whole. The two undo commands
/// open no group, so a batch that holds one ends before it runs.
/// </para>
/// <para>
/// Both commands are Editor commands (<see cref="KeyScope.Editor"/>): they work while the focus is in the destination tree and not in a text input (see <see cref="WadTreeFocus"/>), so a text
/// box keeps its Ctrl+Z. The main window had no undo key before: the animation editor and the mesh editor have their own, which work in their own windows. The keys are Ctrl+Z for Undo, and
/// Ctrl+Y and Ctrl+Shift+Z for Redo.
/// </para>
/// </remarks>
public sealed class WadToolUndoContributor : ICommandContributor, IKeyBindingContributor
{
    private readonly UndoCommandSet _undo;
    private readonly UndoTracker _tracker;
    private readonly ILocalizationService _text;
    private readonly UserRunActivity _activity;

    /// <summary>Initializes a new instance of the <see cref="WadToolUndoContributor"/> class.</summary>
    /// <param name="undo">The undo and redo commands over the history of the destination wad.</param>
    /// <param name="tracker">The tracker whose active history the commands follow, which names the next step in their titles.</param>
    /// <param name="text">The texts of the titles.</param>
    /// <param name="activity">Counts the runs of the user, which the agent bridge reads; it is a source of groups of the host beside the undo groups.</param>
    public WadToolUndoContributor(UndoCommandSet undo, UndoTracker tracker, ILocalizationService text, UserRunActivity activity)
    {
        _activity = activity;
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

        host.AddUndoGroupSource(BeginGroup);
        host.AddUndoGroupSource(_activity.Begin);
        host.AddBatchUndoSource(BeginBatch);
        _undo.Attach(host.Runner);

        return [.. _undo.Commands.Select(Localize)];
    }

    /// <inheritdoc />
    public IEnumerable<WorkbenchKeyBinding> CreateKeyBindings(PrimaryModifierProfile primary)
    {
        yield return WorkbenchKeyBinding.Create(UndoCommandSet.UndoCommandId, KeyScope.Editor, primary.Stroke(KeyCode.Z));
        yield return WorkbenchKeyBinding.Create(
            UndoCommandSet.RedoCommandId,
            KeyScope.Editor,
            primary.Stroke(KeyCode.Y),
            primary.Stroke(KeyCode.Z, KeyModifiers.Shift));
    }

    // The group of a run is named by the title of the command; the two undo commands open none. A run of an agent has the label in front, which the Edit menu then shows.
    private IDisposable? BeginGroup(CommandDescriptor descriptor)
    {
        if (descriptor.Id == UndoCommandSet.UndoCommandId || descriptor.Id == UndoCommandSet.RedoCommandId)
            return null;

        string title = (string.IsNullOrWhiteSpace(descriptor.Title) ? descriptor.Id : descriptor.Title).TrimEnd('.');

        return _tracker.BeginGroup(AgentRunOrigin.IsAgentRun ? _text.Format("~WadToolCommands.UndoAgentRun", title) : title);
    }

    // The step of a batch is named as the group of a run is: by its title, with the label in front when an agent runs it.
    private ICommandUndoHandle? BeginBatch(string title)
        => _undo.BeginBatch(AgentRunOrigin.IsAgentRun ? _text.Format("~WadToolCommands.UndoAgentRun", title) : title);

    // The title, the category and the title with the next step ("Undo Delete selected objects") speak the language of the program; the Toolkit makes the last one in English.
    private CommandDescriptor Localize(CommandDescriptor descriptor)
    {
        bool isUndo = descriptor.Id == UndoCommandSet.UndoCommandId;

        return descriptor
            .WithTitle(_text["~WadToolCommands." + (isUndo ? "EditUndo" : "EditRedo")])
            .WithCategory(_text["~WadToolCommands.CategoryEdit"])
            .WithDescription(_text["~WadToolCommands." + (isUndo ? "EditUndoDescription" : "EditRedoDescription")])
            .WithContextTitle(() => GetNextTitle(isUndo));
    }

    private string? GetNextTitle(bool isUndo)
    {
        var history = _tracker.ActiveHistory;
        string? next = isUndo ? history?.NextUndoDescription : history?.NextRedoDescription;

        return next is null ? null : _text.Format("~WadToolCommands." + (isUndo ? "EditUndoNext" : "EditRedoNext"), next);
    }
}
