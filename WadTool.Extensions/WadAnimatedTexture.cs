using System.Collections.Generic;
using System.Numerics;
using TombLib.Extensions;

namespace WadTool.Extensions;

/// <summary>
/// An animated texture of a wad, as in the animated textures window: faces with one of its frames show all of them in turn.
/// </summary>
/// <param name="Frames">The frames, from 1 to 256.</param>
/// <remarks>
/// Which speed counts depends on the kind and the engine. The others are kept and do nothing.
/// </remarks>
public sealed record WadAnimatedTexture(IReadOnlyList<WadAnimatedFrame> Frames)
{
    /// <summary>Gets the name, or an empty text for none.</summary>
    public string Name { get; init; } = string.Empty;

    /// <summary>Gets how it moves. Each engine plays only some of the kinds.</summary>
    public AnimatedTextureKind Kind { get; init; }

    /// <summary>Gets the frames for each second, above 0 and at most 120.</summary>
    public float FramesPerSecond { get; init; } = 16;

    /// <summary>Gets how far a rotating texture of TRNG moves with each step, from -64 to 64, where 0 leaves it to the script.</summary>
    public int Rotation { get; init; }

    /// <summary>Gets the direction in which a rotating texture of TombEngine moves, from -360 to 360 degrees.</summary>
    public float Direction { get; init; }

    /// <summary>Gets how often a rotating texture of TombEngine comes around in each second, from 0 to 120.</summary>
    public float CyclesPerSecond { get; init; } = 1;
}

/// <summary>
/// A frame of a <see cref="WadAnimatedTexture"/>: a part of a picture. It belongs to a face that shows the same part of the same picture.
/// </summary>
/// <param name="Picture">The picture. Give all frames that are parts of one picture the same instance.</param>
/// <param name="Corner1">The first corner in the picture, in pixels from the top left. The corners go around the part, as in <see cref="MeshTexture"/>.</param>
/// <param name="Corner2">The second corner.</param>
/// <param name="Corner3">The third corner.</param>
/// <param name="Corner4">The fourth corner.</param>
public sealed record WadAnimatedFrame(ExtensionPicture Picture, Vector2 Corner1, Vector2 Corner2, Vector2 Corner3, Vector2 Corner4)
{
    /// <summary>Gets how many times it is shown in a row, from 1 to 255.</summary>
    public int Repeat { get; init; } = 1;
}
