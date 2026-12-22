#nullable enable

using System.Collections.Generic;
using System.ComponentModel;

namespace TombEditor.Commands;

/// <summary>The arguments of <c>edit.undo-own</c>.</summary>
/// <param name="Steps">How many of the newest steps of the agent to undo, newest first.</param>
public sealed record AgentUndoArguments(
    [property: Description("How many of your newest undo steps to take back, newest first: from 1 to 100, 1 when left out. The undo stops early at the first step that you did not make.")] int Steps = 1);

/// <summary>The answer of <c>edit.undo-own</c>.</summary>
/// <param name="Undone">The names of the steps that were undone, newest first.</param>
/// <param name="StoppedBecause">Why fewer steps than asked were undone, or <see langword="null"/> when every step was undone.</param>
/// <param name="AgentStepsLeft">How many steps of the agent are on top of the undo list now.</param>
/// <param name="NextUndo">The name of the step that an undo would take back now, or <see langword="null"/> when the undo list is empty.</param>
/// <param name="NextUndoIsAgentStep">Whether that step is a step of the agent.</param>
public sealed record AgentUndoResult(
    [property: Description("The names of the steps that were undone, newest first. A step of an agent is named \"Agent: \" and the title of its command, or of its batch for a run_batch.")] IReadOnlyList<string> Undone,
    [property: Description("Why fewer steps than asked were undone (the next step is the user's, or the undo list is empty, or the editor refused), or null when every step that was asked for was undone.")] string? StoppedBecause,
    [property: Description("How many of your steps are on top of the undo list now, so many more can still be undone with edit.undo-own.")] int AgentStepsLeft,
    [property: Description("The name of the step that an undo would take back now, or null when the undo list is empty.")] string? NextUndo,
    [property: Description("Whether the step that an undo would take back now is one of your steps. When it is false, the newest step is the user's and edit.undo-own refuses.")] bool NextUndoIsAgentStep);
