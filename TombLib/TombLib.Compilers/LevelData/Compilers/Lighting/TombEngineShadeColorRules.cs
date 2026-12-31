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

    /// <remarks>The compiler writes a color at half its value (<see cref="TombEngine.LevelCompilerTombEngine.NormalizeColorRange"/>).</remarks>
    public override Vector3 ToLight(Vector3 color)
        => color * 2.0f;

    public override Vector3 FromLight(Vector3 light)
        => light / 2.0f;
}
