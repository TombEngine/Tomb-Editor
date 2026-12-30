namespace TombLib.Extensions;

/// <summary>
/// How an animated texture moves.
/// </summary>
public enum AnimatedTextureKind
{
    /// <summary>One frame after the other.</summary>
    Frames,

    /// <summary>The frames of TRNG that a trigger chooses.</summary>
    ChosenFrames,

    /// <summary>The texture moves through itself.</summary>
    Rotate,

    /// <summary>The rotation of TRNG for rivers.</summary>
    RiverRotate,

    /// <summary>The rotation of TRNG by half of the texture.</summary>
    HalfRotate,

    /// <summary>A video of TombEngine.</summary>
    Video
}
