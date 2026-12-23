#nullable enable

namespace TombLib.LevelData.Analysis.Lighting;

/// <summary>A problem that the lighting check finds in a room (<see cref="RoomLightCheck"/>).</summary>
public enum LightingProblem
{
    /// <summary>The mean brightness of the floor is below <see cref="LightingThresholds.TooDark"/>.</summary>
    TooDark,

    /// <summary>Faces get about the same light whatever way they face: the mean depth is below <see cref="LightingThresholds.Flat"/>.</summary>
    Flat
}
