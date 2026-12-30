#nullable enable

using System.Numerics;

namespace TombLib.LevelData;

/// <summary>The drops of a waterfall emitter where they start.</summary>
/// <param name="Width">The width of the row in which they start, with the emitter in the middle.</param>
/// <param name="Across">The direction of the row, one unit long.</param>
/// <param name="Velocity">The speed to the sides with which every drop starts, in units per tick.</param>
/// <param name="HasLargeDrops">Whether the drops are the large ones of a wide waterfall.</param>
public readonly record struct EmitterWaterfall(float Width, Vector3 Across, Vector3 Velocity, bool HasLargeDrops);
