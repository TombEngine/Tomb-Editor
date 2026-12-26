#nullable enable

using System;
using System.Collections.Generic;
using TombLib.Utils;

namespace TombEditor;

/// <summary>What happened to a step of the history of the open level (<see cref="LegacyUndoBridge.StepChanged"/>).</summary>
public enum LegacyStepChange
{
    /// <summary>The step was recorded as the newest step of the undo list.</summary>
    Recorded,

    /// <summary>The step was undone and moved to the redo list.</summary>
    Undone,

    /// <summary>The step was redone and moved back to the undo list.</summary>
    Redone,

    /// <summary>The step left the history: the history was cleared, the step was older than the undo depth, a newer step ended the redo list that held it, or the level no longer fit it.</summary>
    Removed
}

/// <summary>Tells what happened to one step of the history of the open level.</summary>
public sealed class LegacyStepEventArgs : EventArgs
{
    /// <summary>Initializes a new instance of the <see cref="LegacyStepEventArgs"/> class.</summary>
    /// <param name="step">The object that stands for the step.</param>
    /// <param name="change">What happened to the step.</param>
    /// <param name="description">The name of the step.</param>
    /// <param name="author">Who made the step.</param>
    /// <param name="commandId">The id of the command whose run made the step, or <see langword="null"/>.</param>
    /// <param name="instances">The instances that the step holds now.</param>
    /// <param name="actor">Who caused the change.</param>
    public LegacyStepEventArgs(object step, LegacyStepChange change, string description, string? author, string? commandId, IReadOnlyList<IReadOnlyList<UndoRedoInstance>> instances, string actor)
    {
        Step = step;
        Change = change;
        Description = description;
        Author = author;
        CommandId = commandId;
        Instances = instances;
        Actor = actor;
    }

    /// <summary>Gets the object that stands for the step: the same object for every change of one step, as long as the step is in the history.</summary>
    public object Step { get; }

    /// <summary>Gets what happened to the step.</summary>
    public LegacyStepChange Change { get; }

    /// <summary>Gets the name of the step, as the Edit menu shows it.</summary>
    public string Description { get; }

    /// <summary>Gets who made the step: the user or an agent (<see cref="TombLib.Workbench.AgentBridge.AgentRunOrigin"/>).</summary>
    public string? Author { get; }

    /// <summary>Gets the id of the command whose run made the step, or <see langword="null"/> for a step that no command run made (a gesture, a dialog, a panel).</summary>
    public string? CommandId { get; }

    /// <summary>
    /// Gets the instances that the step holds now, oldest push first: the instances of the undo when the step is on the undo list (as when it is recorded), the instances of the redo when it
    /// is on the redo list.
    /// </summary>
    public IReadOnlyList<IReadOnlyList<UndoRedoInstance>> Instances { get; }

    /// <summary>Gets who caused the change: the author of the run in whose flow it happened (<see cref="TombLib.Workbench.AgentBridge.AgentRunOrigin.UndoAuthor"/>).</summary>
    public string Actor { get; }
}
