#nullable enable

using System.Numerics;

namespace TombLib.LevelData.Compilers.Lighting;

/// <summary>The shade matching rules of the TombEngine compiler: float colors, blended as their average.</summary>
internal sealed class TombEngineShadeColorRules : ShadeColorRules<Vector3>
{
    private TombEngineShadeColorRules() { }

    /// <summary>Gets the rules instance.</summary>
    public static TombEngineShadeColorRules Instance { get; } = new();

    public override Vector3 Blend(Vector3 otherColor, Vector3 reference)
        => (otherColor + reference) / 2.0f;
}
