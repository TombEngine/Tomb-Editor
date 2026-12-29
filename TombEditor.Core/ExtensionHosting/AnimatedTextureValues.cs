#nullable enable

using System;
using System.Linq;
using TombEditor.Extensions;
using TombLib.LevelData;

namespace TombEditor.ExtensionHosting;

/// <summary>
/// Turns the animated textures of a level into those that extensions see, and back.
/// </summary>
public static class AnimatedTextureValues
{
    private static readonly (AnimatedTextureKind Kind, AnimatedTextureAnimationType Type)[] s_kinds =
    [
        (AnimatedTextureKind.Frames, AnimatedTextureAnimationType.Frames),
        (AnimatedTextureKind.ChosenFrames, AnimatedTextureAnimationType.PFrames),
        (AnimatedTextureKind.Rotate, AnimatedTextureAnimationType.UVRotate),
        (AnimatedTextureKind.RiverRotate, AnimatedTextureAnimationType.RiverRotate),
        (AnimatedTextureKind.HalfRotate, AnimatedTextureAnimationType.HalfRotate),
        (AnimatedTextureKind.Video, AnimatedTextureAnimationType.Video)
    ];

    /// <summary>Reads an animated texture.</summary>
    /// <param name="set">The set of the level.</param>
    /// <param name="settings">The settings of the level.</param>
    /// <returns>The copy.</returns>
    public static AnimatedTexture Read(AnimatedTextureSet set, LevelSettings settings) => new([.. set.Frames.Select(frame => Read(frame, settings))])
    {
        Name = set.Name ?? string.Empty,
        Kind = Array.Find(s_kinds, entry => entry.Type == set.AnimationType).Kind,
        FramesPerSecond = set.Fps,
        Rotation = set.UvRotate,
        Direction = set.TenUvRotateDirection,
        CyclesPerSecond = set.TenUvRotateSpeed
    };

    /// <summary>Tells whether two animated textures are the same, with the same frames.</summary>
    /// <param name="first">The first one.</param>
    /// <param name="second">The second one.</param>
    /// <returns><see langword="true"/> when nothing differs.</returns>
    public static bool AreSame(AnimatedTexture first, AnimatedTexture second)
        => first with { Frames = [] } == second with { Frames = [] } && first.Frames.SequenceEqual(second.Frames);

    /// <summary>Gets the kind as a level has it.</summary>
    /// <param name="kind">The kind that an extension names.</param>
    /// <returns>The kind, or <see langword="null"/> when there is no such one.</returns>
    public static AnimatedTextureAnimationType? FindType(AnimatedTextureKind kind)
        => s_kinds.Any(entry => entry.Kind == kind) ? Array.Find(s_kinds, entry => entry.Kind == kind).Type : null;

    /// <summary>Gets the corners of a frame.</summary>
    /// <param name="frame">The frame that an extension gives.</param>
    /// <param name="texture">Its texture in the level.</param>
    /// <returns>The frame of the level.</returns>
    public static AnimatedTextureFrame Create(AnimatedFrame frame, LevelTexture texture) => new()
    {
        Texture = texture,
        TexCoord0 = frame.Texture.Corner1,
        TexCoord1 = frame.Texture.Corner2,
        TexCoord2 = frame.Texture.Corner3,
        TexCoord3 = frame.Texture.Corner4,
        Repeat = frame.Repeat
    };

    private static AnimatedFrame Read(AnimatedTextureFrame frame, LevelSettings settings)
    {
        // A texture without a file is no picture that somebody can pick.
        var texture = new PickedTexture(frame.Texture is LevelTexture file ? settings.MakeAbsolute(file.Path) : null)
        {
            Corner1 = frame.TexCoord0,
            Corner2 = frame.TexCoord1,
            Corner3 = frame.TexCoord2,
            Corner4 = frame.TexCoord3
        };

        return new AnimatedFrame(texture) { Repeat = frame.Repeat };
    }
}
