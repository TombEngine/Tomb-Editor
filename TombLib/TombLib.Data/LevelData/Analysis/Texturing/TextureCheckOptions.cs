#nullable enable

namespace TombLib.LevelData.Analysis.Texturing;

/// <summary>What the texture consistency check looks for, and its limits.</summary>
/// <param name="Stretched">Whether to look for stretched faces.</param>
/// <param name="Scale">Whether to look for faces that show their texture at another scale than most faces with it.</param>
/// <param name="Turned">Whether to look for textures that break at an edge and run on when turned or mirrored.</param>
/// <param name="Misaligned">Whether to look for textures that break at an edge and run on when shifted.</param>
/// <param name="StretchRatio">How many times denser one direction of a face must show its texture than the other to count as stretched; at least 1.1.</param>
/// <param name="ScaleRatio">How many times larger or smaller than the middle value of its texture a face must show it to count; at least 1.1.</param>
public sealed record TextureCheckOptions(
    bool Stretched = true,
    bool Scale = true,
    bool Turned = true,
    bool Misaligned = true,
    double StretchRatio = 1.5,
    double ScaleRatio = 2.0)
{
    /// <summary>The fewest faces with one texture that give it a middle scale to compare with.</summary>
    public const int MinFacesForScale = 4;
}
