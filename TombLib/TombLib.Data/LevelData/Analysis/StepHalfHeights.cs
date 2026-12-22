#nullable enable

using System.ComponentModel;
using TombLib.LevelData.SectorStructs;

namespace TombLib.LevelData.Analysis;

/// <summary>
/// The heights of a detached step half of a diagonally split floor or ceiling at its two diagonal corners (<see cref="SectorSurface.GetStepDiagonal"/>).
/// The step half's third corner is the apex, a stored corner of the surface. Whoever holds the value says whether the heights are relative to the room or
/// world heights.
/// </summary>
/// <param name="AtLowXEnd">The height at the diagonal corner of the lower X.</param>
/// <param name="AtHighXEnd">The height at the diagonal corner of the higher X.</param>
public readonly record struct StepHalfHeights(
    [property: Description("The height of the step half at its diagonal corner of the lower x, in units (256 per click).")] int AtLowXEnd,
    [property: Description("The height of the step half at its diagonal corner of the higher x, in units.")] int AtHighXEnd)
{
    /// <summary>Gets the heights of the step half of a surface when it is detached.</summary>
    /// <param name="surface">The floor or the ceiling.</param>
    /// <returns>The heights relative to the room, or <see langword="null"/> when the step half is not detached (it is then flat at the apex) or the surface has no diagonal split.</returns>
    public static StepHalfHeights? Of(SectorSurface surface)
    {
        if (!surface.StepHalfDetached)
            return null;

        (int atLowXEnd, int atHighXEnd) = surface.GetStepDiagonal();
        return new StepHalfHeights(atLowXEnd, atHighXEnd);
    }

    /// <summary>Gets the heights moved up or down by the same distance, for example from the frame of the room into world heights.</summary>
    /// <param name="delta">The distance to add, in world units.</param>
    /// <returns>The moved heights.</returns>
    public StepHalfHeights Offset(int delta)
        => new(AtLowXEnd + delta, AtHighXEnd + delta);
}
