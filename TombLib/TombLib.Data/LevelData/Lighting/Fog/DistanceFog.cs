#nullable enable

using System.Numerics;

namespace TombLib.LevelData.Lighting.Fog;

/// <summary>The fog that a level fades into with the distance.</summary>
/// <param name="Color">The color, where 1.0 is full.</param>
/// <param name="Start">Where the fog begins, in sectors from the camera. Can be negative, so that the nearest face has fog already.</param>
/// <param name="End">Where the fog is complete, in sectors from the camera.</param>
public readonly record struct DistanceFog(Vector3 Color, float Start, float End);
