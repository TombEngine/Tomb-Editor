#nullable enable

using System.Collections.Generic;
using TombLib.LevelData.Analysis.Spatial;

namespace TombEditor.Commands.Spatial;

/// <summary>The notes of a jump: what the engines do at its target that the reach alone does not say.</summary>
internal static class JumpNotes
{
    // An edge that rises more across a sector differs by 60 units or more across the 200 units between her hands (SLOPE_DIF, TRX game/lara/const.h); TombEngine allows 75 (TestValidLedge).
    private const float SteepestEdge = 60.0f / 200.0f * 1024.0f;

    /// <summary>Gets the notes of a jump.</summary>
    /// <param name="jump">The jump.</param>
    /// <returns>The notes, empty when there is nothing to say.</returns>
    public static IReadOnlyList<string> Of(JumpResult jump)
    {
        var notes = new List<string>();

        if (jump.Target is { } target && MovementRules.IsSlope(target))
            notes.Add("The target is a slope that Lara slides on: she slides down it at once and cannot get across its upper side.");

        if (jump is { Outcome: not JumpOutcome.Lands, Front: { } front } && MovementRules.IsSlope(front))
            notes.Add("The sector in front of the target is a slope that Lara slides on: when she comes down there she slides off, and she cannot step from its top onto the target.");

        if (jump.Outcome == JumpOutcome.NeedsGrab && JumpReach.EdgeRise(jump) >= SteepestEdge)
            notes.Add("The edge of the target rises from one side to the other by more than the engines let her grab (60 units across her width, 75 in TombEngine): make it level.");

        return notes;
    }
}
