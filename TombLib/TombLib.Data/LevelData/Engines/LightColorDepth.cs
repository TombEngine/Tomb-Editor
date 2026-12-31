#nullable enable

namespace TombLib.LevelData.Engines;

/// <summary>How much of a color of the light an engine keeps.</summary>
public enum LightColorDepth
{
    /// <summary>The brightness only.</summary>
    Gray,

    /// <summary>Five bits for each of red, green and blue.</summary>
    Bits15,

    /// <summary>The whole color.</summary>
    Full
}
