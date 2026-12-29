using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using TombLib.LevelData;
using TombLib.LevelData.Lighting.Fog;

namespace TombEditor.Rendering;

/// <summary>The fog as the shaders read it. Keep in sync with <c>Fog.hlsli</c>.</summary>
[StructLayout(LayoutKind.Sequential, Pack = 1)]
internal struct SceneFogBlock
{
    public Vector3 Eye;
    public int BulbCount;
    public Vector3 Color;
    public int DistanceFormula;
    public float Start;
    public float End;
    public int BulbFormula;
    public FogFaceKind FaceKind;
    // Last, so that a picture without fog can leave them out.
    public BulbTable Bulbs;

    [InlineArray(SceneFog.MaxBulbs)]
    internal struct BulbTable
    {
        private FogBulb _first;
    }

    /// <summary>Gives the block of a fog.</summary>
    /// <param name="fog">The fog.</param>
    /// <param name="eye">The place of the camera.</param>
    public static SceneFogBlock From(SceneFog fog, Vector3 eye)
    {
        var block = new SceneFogBlock
        {
            Eye = eye,
            BulbCount = fog.Bulbs.Length,
            BulbFormula = (int)fog.Rules.BulbFormula
        };

        fog.Bulbs.CopyTo(block.Bulbs);

        if (fog.Distance is { } distance)
        {
            block.DistanceFormula = (int)fog.Rules.DistanceFormula;
            block.Color = distance.Color;
            block.Start = distance.Start * Level.SectorSizeUnit;
            block.End = distance.End * Level.SectorSizeUnit;
        }

        return block;
    }
}
