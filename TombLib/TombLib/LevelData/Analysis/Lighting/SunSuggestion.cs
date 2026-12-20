#nullable enable

using System.Numerics;

namespace TombLib.LevelData.Analysis.Lighting;

/// <summary>A sun light that would give a flat room depth: the settings of a new sun, or of the sun that the room has (<see cref="RoomLightCheck"/>).</summary>
/// <param name="Sun">The sun light of the room that the settings are for, or <see langword="null"/> when the room needs a new one.</param>
/// <param name="Color">The color, each component from 0 to 2 where 1 is normal brightness.</param>
/// <param name="Intensity">The intensity.</param>
/// <param name="Heading">The heading the light shines toward, in degrees: 0 toward +z, 90 toward +x.</param>
/// <param name="Tilt">The tilt of the light, in degrees from -90 (straight down) to 90 (straight up).</param>
/// <param name="ObstructedByGeometry">Whether the room geometry blocks the light when it is baked.</param>
/// <param name="ExpectedDepth">The mean depth that the room would have with the light, measured as the check measures it.</param>
public sealed record SunSuggestion(LightInstance? Sun, Vector3 Color, float Intensity, float Heading, float Tilt, bool ObstructedByGeometry, float ExpectedDepth);
