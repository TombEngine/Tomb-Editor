#nullable enable

using TombLib.LevelData.SectorEnums;

namespace TombLib.LevelData.Engines;

/// <summary>What the sectors of an engine can have, and how its collision holds them.</summary>
public sealed record SectorRules
{
    /// <summary>Gets a value indicating whether walls can be made climbable.</summary>
    public required bool HasClimbing { get; init; }

    /// <summary>Gets a value indicating whether a ceiling can be a monkey swing.</summary>
    public required bool HasMonkeySwing { get; init; }

    /// <summary>Gets a value indicating whether a sector has the flag <see cref="SectorFlags.Beetle"/>, which steers the minecart in TR3 and marks a checkpoint of the mechanical beetle from TR4 on.</summary>
    public required bool HasBeetle { get; init; }

    /// <summary>Gets a value indicating whether a sector has the flag <see cref="SectorFlags.TriggerTriggerer"/>, which steers the minecart in TR3 and marks a trigger triggerer from TR4 on.</summary>
    public required bool HasTriggerTriggerer { get; init; }

    /// <summary>Gets a value indicating whether the flags <see cref="SectorFlags.Beetle"/> and <see cref="SectorFlags.TriggerTriggerer"/> steer the minecart: one turns it right, the other left, and both stop it.</summary>
    public required bool HasMineCart { get; init; }

    /// <summary>Gets a value indicating whether the flag <see cref="SectorFlags.Beetle"/> is for the mechanical beetle and <see cref="SectorFlags.TriggerTriggerer"/> makes a trigger wait for its triggerer.</summary>
    public required bool HasMechanicalBeetle { get; init; }

    /// <summary>Gets a value indicating whether the floor data can hold a floor or a ceiling as two triangles. An engine without them gets one slope for the whole surface.</summary>
    public required bool HasTriangles { get; init; }

    /// <summary>
    /// Gets a value indicating whether the collision holds a diagonal step whose two halves are a different height apart at the two ends of the diagonal. An engine without it knows one step
    /// for both ends, or one slope for the whole surface.
    /// </summary>
    public required bool HasUnevenDiagonalSteps { get; init; }

    /// <summary>
    /// Gets a value indicating whether the collision holds a diagonal step whose two halves cross: one half is the higher one at one end of the diagonal and the other half at the other end. An
    /// engine without it lets Lara stand and walk at the wrong height, or through the step, where the halves cross.
    /// </summary>
    public required bool HasCrossingDiagonalSteps { get; init; }

    /// <summary>
    /// Gets a value indicating whether the engine can miss that a floor is a diagonal step when its two halves cross exactly in the middle of the diagonal. The heights are right: only what the
    /// engine does at a diagonal step, beside standing on it, is left out there. Such an engine compares the heights of the halves in the middle of the sector alone.
    /// </summary>
    public required bool MissesStepsThatCrossInTheMiddle { get; init; }

    /// <summary>
    /// Gets a value indicating whether a point exactly on the diagonal X = Z of a floor lies in the triangle at the higher X. The other engines take the one at the lower X, as every engine does on the
    /// other diagonal. It counts for objects, because a new one is put in the middle of its sector.
    /// </summary>
    public required bool HasDiagonalXEqualsZAtHighX { get; init; }

    /// <summary>Gets the rule by which Lara slides on a slope, and in which direction (<see cref="SectorStructs.SectorSurface.IsSlide(double, double, Sector.SlopeCalculationMode)"/>, <see cref="Analysis.SlideDirections"/>).</summary>
    public required Sector.SlopeCalculationMode SlideRule { get; init; }

    /// <summary>Gets a value indicating whether Lara slides in quicksand too, once she has sunk to the floor. TRX and TombEngine leave the quicksand out.</summary>
    public required bool HasSlidesInQuicksand { get; init; }

    /// <summary>
    /// Gets the unit, in world units, that the heights of floors and ceilings are whole multiples of in the collision: a click where the floor data holds heights in clicks (the level compiler
    /// rounds every height to one), and 1 where any height counts.
    /// </summary>
    public required int HeightGrain { get; init; }

    /// <summary>Gets a value indicating whether a height can be finer than a click (<see cref="HeightGrain"/>), so that the editor always offers the smaller steps.</summary>
    public bool HasFineHeights
        => HeightGrain < Level.FullClickHeight;
}
