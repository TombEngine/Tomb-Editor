#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using TombLib.LevelData.Engines;

namespace TombLib.LevelData.Texturing;

/// <summary>
/// The values that an animated texture set can have, as the animated texture window limits them, for the edits that go around the window. A value that does not fit throws an
/// <see cref="ArgumentException"/> that says what does.
/// </summary>
public static class AnimatedTextureLimits
{
    /// <summary>The most frames of a set.</summary>
    public const int MaxFrames = 256;

    /// <summary>The most times that a frame is repeated.</summary>
    public const int MaxRepeat = 255;

    /// <summary>Checks the number of the frames of a set.</summary>
    /// <param name="count">The number.</param>
    /// <exception cref="ArgumentException">There is no frame, or there are too many.</exception>
    public static void RequireFrameCount(int count)
    {
        if (count is < 1 or > MaxFrames)
            throw new ArgumentException($"Give from 1 to {MaxFrames} frames; there are {count}.");
    }

    /// <summary>Checks how many times a frame is shown in a row.</summary>
    /// <param name="repeat">The number of times.</param>
    /// <exception cref="ArgumentException">The number is out of its range.</exception>
    public static void RequireRepeat(int repeat)
    {
        if (repeat is < 1 or > MaxRepeat)
            throw new ArgumentException($"The repeat {repeat} of a frame is not from 1 to {MaxRepeat}.");
    }

    /// <summary>Explains why an engine does not play a kind of set.</summary>
    /// <param name="version">The game version.</param>
    /// <param name="type">The kind.</param>
    /// <returns>The kinds that the engine plays, in words, or <see langword="null"/> when it plays this one.</returns>
    public static string? DescribeUnsupported(TRVersion.Game version, AnimatedTextureAnimationType type)
    {
        IReadOnlyList<AnimatedTextureAnimationType> supported = EngineSpec.OfOrUnknown(version).Textures.AnimatedTextureKinds;

        return supported.Contains(type) ? null : $"does not play animated sets of the kind {type}; it plays {string.Join(", ", supported)}.";
    }

    /// <summary>Writes the speeds of a set that are given; the others stay.</summary>
    /// <param name="set">The set.</param>
    /// <param name="fps">The speed of a frame animation, above 0 and at most 120 frames per second.</param>
    /// <param name="uvRotate">The speed of the UV rotation in the legacy engines, from -64 to 64.</param>
    /// <param name="tenDirection">The direction of the UV rotation in Tomb Engine, from -360 to 360 degrees.</param>
    /// <param name="tenSpeed">The speed of the UV rotation in Tomb Engine, from 0 to 120.</param>
    /// <exception cref="ArgumentException">A value is out of its range.</exception>
    public static void SetSpeeds(AnimatedTextureSet set, float? fps, int? uvRotate, float? tenDirection, float? tenSpeed)
    {
        if (fps is { } framesPerSecond)
        {
            if (framesPerSecond is <= 0.0f or > 120.0f || float.IsNaN(framesPerSecond))
                throw new ArgumentException($"The speed {framesPerSecond} is not above 0 and at most 120 frames per second.");

            set.Fps = framesPerSecond;
        }

        if (uvRotate is { } rotate)
        {
            if (rotate is < -64 or > 64)
                throw new ArgumentException($"The UV rotation speed {rotate} is not from -64 to 64.");

            set.UvRotate = rotate;
        }

        if (tenDirection is { } direction)
        {
            if (direction is < -360.0f or > 360.0f || float.IsNaN(direction))
                throw new ArgumentException($"The UV rotation direction {direction} is not from -360 to 360 degrees.");

            set.TenUvRotateDirection = direction;
        }

        if (tenSpeed is { } speed)
        {
            if (speed is < 0.0f or > 120.0f || float.IsNaN(speed))
                throw new ArgumentException($"The UV rotation speed {speed} is not from 0 to 120.");

            set.TenUvRotateSpeed = speed;
        }
    }
}
