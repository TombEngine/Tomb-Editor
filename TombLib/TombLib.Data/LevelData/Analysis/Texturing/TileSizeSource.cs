#nullable enable

namespace TombLib.LevelData.Analysis.Texturing;

/// <summary>Where the tile size of a texture analysis comes from.</summary>
public enum TileSizeSource
{
    /// <summary>The size was asked for.</summary>
    Given,

    /// <summary>The size was found in the picture: the lines between the tiles change color much more than the inside of the tiles does.</summary>
    Detected,

    /// <summary>No grid was found and the texture is square, so the whole texture is taken as one tile.</summary>
    WholeImage,

    /// <summary>No grid was found, so the classic tile of 64 pixels is assumed (or the shorter edge of a smaller texture).</summary>
    Assumed
}
