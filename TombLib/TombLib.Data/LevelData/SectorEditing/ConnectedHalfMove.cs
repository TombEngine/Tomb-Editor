#nullable enable

namespace TombLib.LevelData.SectorEditing;

/// <summary>What a raise of the whole floor or ceiling of a selection does with one diagonally split sector (<see cref="ConnectedHalvesPlan"/>).</summary>
public enum ConnectedHalfMove : byte
{
    /// <summary>The sector moves as a raise of that sector alone moves it: the main half, by the rules of the diagonal step.</summary>
    PerSector,

    /// <summary>Only the step half moves: its apex and, while it is detached, its own heights at the two diagonal corners. The main half stays.</summary>
    StepHalf,

    /// <summary>Both halves move by the same amount, so the step between them is kept.</summary>
    WholeSurface
}
