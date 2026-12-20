#nullable enable

using System.Collections.Generic;
using System.Numerics;

namespace TombLib.LevelData.Analysis.Lighting;

/// <summary>What the lighting check finds in a room (<see cref="RoomLightCheck"/>). Brightness and depth are in the units of <see cref="LightingThresholds"/>.</summary>
/// <param name="Room">The room.</param>
/// <param name="FloorSectors">The number of sectors that draw a floor, which the brightness is measured on.</param>
/// <param name="MeanBrightness">The mean brightness of the floors, or <see langword="null"/> when no sector draws a floor.</param>
/// <param name="MinBrightness">The brightness of the darkest floor, or <see langword="null"/> when no sector draws a floor.</param>
/// <param name="MaxBrightness">The brightness of the brightest floor, or <see langword="null"/> when no sector draws a floor.</param>
/// <param name="DarkSectors">The number of floors darker than <see cref="LightingThresholds.TooDark"/>.</param>
/// <param name="MeanColor">The mean baked color of the floors, black when no sector draws a floor.</param>
/// <param name="Depth">The mean depth over the sectors that are no full wall.</param>
/// <param name="BakedLights">The number of lights that the baking of the room uses and that are on.</param>
/// <param name="DirectionalLights">The number of baked lights that are on and give depth: sun and spot lights.</param>
/// <param name="Suns">The number of sun lights of the room, whatever their switches.</param>
/// <param name="MeantToBeDark">Whether the room is meant to be dark, so it is neither too dark nor flat.</param>
/// <param name="Problems">The problems found, empty when none.</param>
/// <param name="Suggestion">The sun light that would give a flat room depth, or <see langword="null"/> when the room is not flat.</param>
public sealed record RoomLightReport(
    Room Room,
    int FloorSectors,
    float? MeanBrightness,
    float? MinBrightness,
    float? MaxBrightness,
    int DarkSectors,
    Vector3 MeanColor,
    float Depth,
    int BakedLights,
    int DirectionalLights,
    int Suns,
    bool MeantToBeDark,
    IReadOnlyList<LightingProblem> Problems,
    SunSuggestion? Suggestion);
