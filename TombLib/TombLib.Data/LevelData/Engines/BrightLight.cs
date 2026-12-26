#nullable enable

namespace TombLib.LevelData.Engines;

/// <summary>What a game does with a texture whose light is above 1.0, which is the light that shows the texture as it is.</summary>
public enum BrightLight
{
    /// <summary>The colors of the texture get brighter, so a black texel stays black.</summary>
    BrightensTexture,

    /// <summary>The texture stays as it is, and a quarter of the light above 1.0 is added to it, so a dark texture gets milky.</summary>
    AddsQuarter
}
