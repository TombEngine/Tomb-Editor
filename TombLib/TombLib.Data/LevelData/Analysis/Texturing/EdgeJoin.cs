#nullable enable

namespace TombLib.LevelData.Analysis.Texturing;

/// <summary>
/// How well two rows of pixels join where two pictures meet: the color jump across the join compared with the color steps next to it inside each picture. A join is seamless when the
/// jump is no larger than the texture changes anyway from one pixel to the next, so the eye does not see an edge.
/// </summary>
/// <param name="Difference">The mean color difference between the facing pixels of the two edges, from 0 to 255 (the mean of the red, green and blue differences).</param>
/// <param name="Typical">The mean color difference between the edge pixels and the pixels one step inside, in both pictures: how much the texture changes from pixel to pixel there.</param>
public readonly record struct EdgeJoin(double Difference, double Typical)
{
    /// <summary>How many times the typical step the jump across a seamless join may be.</summary>
    public const double SeamRatio = 1.5;

    /// <summary>The jump, in color levels, that a seamless join may have on top of the typical step, for the noise of compressed and dithered textures.</summary>
    public const double SeamTolerance = 6.0;

    /// <summary>Gets the largest difference that still counts as seamless.</summary>
    public double Limit
        => SeamRatio * Typical + SeamTolerance;

    /// <summary>Gets whether the join is seamless.</summary>
    public bool Seamless
        => Difference <= Limit;
}
