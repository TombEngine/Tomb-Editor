using System;
using TombLib.LevelData;

namespace TombLib.Extensions.GameData;

/// <summary>
/// The kinds of animated textures that extensions name, and those of the levels and wads.
/// </summary>
public static class AnimatedTextureKinds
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

    /// <summary>Gets the kind that extensions see.</summary>
    /// <param name="type">The kind that a level or a wad has.</param>
    /// <returns>The kind.</returns>
    public static AnimatedTextureKind GetKind(AnimatedTextureAnimationType type)
        => Array.Find(s_kinds, entry => entry.Type == type).Kind;

    /// <summary>Gets the kind as a level or a wad has it.</summary>
    /// <param name="kind">The kind that an extension names.</param>
    /// <returns>The kind, or <see langword="null"/> when there is no such one.</returns>
    public static AnimatedTextureAnimationType? FindType(AnimatedTextureKind kind)
        => Array.FindIndex(s_kinds, entry => entry.Kind == kind) is var index and >= 0 ? s_kinds[index].Type : null;
}
