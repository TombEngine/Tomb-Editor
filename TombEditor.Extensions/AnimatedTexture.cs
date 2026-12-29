using System.Collections.Generic;

namespace TombEditor.Extensions;

/// <summary>
/// An animated texture of a level, as in the animated textures window: faces with one of its frames show all of them in turn.
/// </summary>
/// <remarks>
/// Which speed counts depends on the kind and the engine. The others are kept and do nothing.
/// </remarks>
/// <param name="Frames">The frames, from 1 to 256.</param>
/// <example>
/// Appends an animation of four pictures that lie side by side in a file:
/// <code>
/// AnimatedFrame[] frames = [.. Enumerable.Range(0, 4).Select(i => new AnimatedFrame(PickedTexture.FromRectangle(file, i * 64, 0, 64, 64)))];
///
/// if (level.Read() is { } content)
///     await edits.ApplyAsync(new LevelEdit("Animate the fire", [new ChangeAnimatedTextures([.. content.AnimatedTextures, new AnimatedTexture(frames) { Name = "Fire" }])]));
/// </code>
/// </example>
public sealed record AnimatedTexture(IReadOnlyList<AnimatedFrame> Frames)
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
/// A frame of an <see cref="AnimatedTexture"/>.
/// </summary>
/// <param name="Texture">The texture, of which the file and the corners count. Its file is <see langword="null"/> when the level has a texture without a file there.</param>
public sealed record AnimatedFrame(PickedTexture Texture)
{
    /// <summary>Gets how many times it is shown in a row, from 1 to 255.</summary>
    public int Repeat { get; init; } = 1;
}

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

/// <summary>
/// Changes the animated textures of the level. The list replaces the present one, so give the ones that stay too, as <see cref="LevelContent.AnimatedTextures"/> has them, with <see cref="LevelEdit.ExpectedRevision"/>. Those are not
/// checked again. An edit can add the files of new ones before (<see cref="AddLevelFile"/>).
/// </summary>
/// <param name="Textures">All animated textures that the level has afterwards.</param>
public sealed record ChangeAnimatedTextures(IReadOnlyList<AnimatedTexture> Textures) : LevelChange;
