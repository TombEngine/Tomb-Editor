#nullable enable

using System.ComponentModel;
using TombLib.Workbench.AgentBridge;

namespace TombEditor.Commands.AgentSession;

/// <summary>The arguments of <c>edit.session-summary</c>.</summary>
/// <param name="State">Only the steps in this state, or <see langword="null"/> for every step.</param>
/// <param name="Room">Only the steps that changed the room in this slot, or <see langword="null"/> for every step.</param>
/// <param name="Offset">The number of matching steps to skip, for the next page.</param>
/// <param name="Limit">The most steps to answer.</param>
public sealed record AgentSummaryArguments(
    [property: Description("Only the steps in this state: applied (their changes are in the level) or undone (taken back by an undo); without it every step.")] AgentStepState? State = null,
    [property: Description("Only the steps that changed the room in this slot (the slot it had when the step was made); without it every step.")] int? Room = null,
    [property: Description("The number of matching steps to skip, to read the next page: the offset of the answer plus the steps it listed.")] int Offset = 0,
    [property: Description("The most steps to answer, from 1 to 200; 50 by default.")] int Limit = AnswerPage.DefaultLimit);
