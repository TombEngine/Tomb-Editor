using System.Linq;
using System.Numerics;
using TombLib;
using TombLib.LevelData;

namespace TombEditor.Rendering.Emitters;

/// <summary>How far the drops of one waterfall emitter fall.</summary>
/// <param name="Waterfall">The drops where they start.</param>
/// <param name="Center">The middle of the row in which they start, in the level.</param>
/// <param name="Depths">The way down in each part of the row, from one end to the other. It is negative where the row is in a wall, and 0 where the game shows only mist at the start.</param>
/// <param name="Bounds">The space in the level that the drops and the mist can be in.</param>
internal sealed record WaterfallFall(EmitterWaterfall Waterfall, Vector3 Center, float[] Depths, BoundingBox Bounds)
{
    /// <summary>Gets the largest depth, which is negative when the whole row is in a wall.</summary>
    public float Deepest { get; } = Depths.Max();
}
