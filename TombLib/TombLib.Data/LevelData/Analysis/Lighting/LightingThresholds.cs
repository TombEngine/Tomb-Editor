#nullable enable

namespace TombLib.LevelData.Analysis.Lighting;

/// <summary>
/// The limits that the lighting check judges a room by, and the shape of the sun light it suggests. Brightness is the luma of a baked vertex color as
/// <see cref="RoomGeometry"/> computes it: 0 is black, 1 shows a texture as it is painted, and 2 is the most the engines show.
/// </summary>
public static class LightingThresholds
{
    /// <summary>
    /// A room is too dark when the mean brightness of its floor is below this. It is below the ambient light that the editor gives a new room (0.25),
    /// which builders treat as a dim room with no light of its own; a floor darker than that on average reads as black in the game.
    /// </summary>
    public const float TooDark = 0.2f;

    /// <summary>
    /// A room is flat when the faces that face different ways at one place differ in brightness by less than this, on average over the room. It is two
    /// steps of the room vertex colors of TR3 to TR5, which store each channel in steps of 1/16 of normal brightness (<c>PackColorTo16Bit</c> in
    /// <c>LevelData/Compilers/Rooms.cs</c>), so a smaller difference barely shows.
    /// </summary>
    public const float Flat = 0.125f;

    /// <summary>
    /// The difference in brightness between faces that face different ways that a suggested sun light aims at: four steps of the room vertex colors,
    /// enough to show the shape of the geometry while the light stays subtle.
    /// </summary>
    public const float SuggestedDepth = 0.25f;

    /// <summary>
    /// The most intensity that a suggested sun light gets. A sun of intensity 1 and color 1 adds normal brightness to every face it faces, which outshines
    /// the lights of a room instead of shaping it.
    /// </summary>
    public const float MaxSuggestedSunIntensity = 1.0f;

    /// <summary>
    /// The tilt of a suggested new sun light, in degrees (-90 points straight down): steep enough that floors catch more of it than walls, so the light
    /// reads as coming from above.
    /// </summary>
    public const float SuggestedSunTilt = -50.0f;

    /// <summary>
    /// The heading of a suggested new sun light, in degrees (0 toward +z, 90 toward +x): off the axes, so the walls of the four directions each get a
    /// different share of it.
    /// </summary>
    public const float SuggestedSunHeading = 30.0f;

    /// <summary>
    /// How far above the floor the depth of a sector is probed, in world units: half a sector, about the waist of Lara. Under a lower ceiling the probe
    /// sits in the middle of the space between floor and ceiling.
    /// </summary>
    public const float ProbeHeight = 512.0f;
}
