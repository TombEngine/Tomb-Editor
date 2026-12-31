#nullable enable

using System;
using System.Numerics;
using TombLib.LevelData;
using TombLib.LevelData.Compilers.TexturePacking.Preview;
using TombLib.LevelData.Engines;

namespace TombEditor.Rendering;

/// <summary>
/// Tells which picture an animated face shows at a time. The speed is the one that the level stores. Where the game takes the speed of a texture that scrolls from its script, a typical one stands in.
/// </summary>
internal sealed class TexturePlayback
{
    // How often a second a texture that scrolls smoothly in the game moves on here.
    private const float SmoothRate = 30.0f;

    // The whole texture passes by once a second, downward as in a waterfall.
    private const float TypicalScrollSpeed = 1.0f;

    // The scripted engine counts the way of each step in parts of the height of the texture, and has 32 speeds, of which the last one is written as 0.
    private const float ScriptedParts = 64.0f;
    private const float HighestScriptedRate = 32.0f;

    private readonly double _stepsPerTick;
    private readonly int _firstFrame;

    // The first frame that looks like each frame, since a set can repeat one.
    private readonly int[] _pictures;

    /// <summary>Sets up the playback of an animation.</summary>
    /// <param name="animation">The animation.</param>
    /// <param name="rules">The rules of the engine that plays it.</param>
    public TexturePlayback(FaceAnimation animation, TextureRules rules)
    {
        AnimatedTextureSet set = animation.Set;
        float rate;

        _firstFrame = animation.PaintedFrame;
        _pictures = [];

        if (!animation.Scrolls)
        {
            rate = set.Fps;
            _pictures = new int[animation.Frames.Count];

            for (int i = 0; i < _pictures.Length; i++)
            {
                while (animation.Frames[_pictures[i]] != animation.Frames[i])
                    _pictures[i]++;
            }
        }
        else if (rules.HasUvRotateDirection)
        {
            // The angle turns clockwise from downward to the left.
            (float sin, float cos) = MathF.SinCos((set.TenUvRotateDirection + 90.0f) * (MathF.PI / 180.0f));
            rate = SmoothRate;
            ScrollStep = Clean(new Vector2(-cos, -sin) * (set.TenUvRotateSpeed / SmoothRate));
        }
        else if (rules.HasScriptedUvRotate && set.UvRotate != 0)
        {
            rate = MathF.Round(set.Fps) is >= 1.0f and < HighestScriptedRate and var stored ? stored : HighestScriptedRate;
            ScrollStep = new Vector2(0.0f, -set.UvRotate / ScriptedParts);
        }
        else
        {
            rate = SmoothRate;
            ScrollStep = new Vector2(0.0f, -TypicalScrollSpeed / SmoothRate);
        }

        _stepsPerTick = Math.Max(rate, 0.0f) / (double)TimeSpan.TicksPerSecond;
    }

    /// <summary>Gets how far a texture that scrolls moves in each step, in parts of its width and height.</summary>
    public Vector2 ScrollStep { get; }

    /// <summary>Gets what a face shows at a time.</summary>
    /// <param name="time">The time since the animations started.</param>
    /// <returns>The frame, and the part of its width and height by which it is moved, from 0 up to 1.</returns>
    public (int Frame, Vector2 Scroll) GetPicture(TimeSpan time)
        => GetPicture(GetStep(time));

    /// <summary>Gets the time at which a face shows another picture than at a given time.</summary>
    /// <param name="time">The time since the animations started.</param>
    /// <returns>The later time, or <see langword="null"/> when the picture never changes.</returns>
    public TimeSpan? GetNextChange(TimeSpan time)
    {
        if (_stepsPerTick <= 0.0)
            return null;

        long step = GetStep(time);
        var picture = GetPicture(step);

        // The pictures come round after all frames, or in the case of scrolling after the parts of the scripted engine at the latest.
        int count = Math.Max(_pictures.Length, 2);

        for (int i = 1; i < count; i++)
        {
            if (GetPicture(step + i) != picture)
                return TimeSpan.FromTicks((long)Math.Ceiling((step + i) / _stepsPerTick));
        }

        return null;
    }

    // The little that is added makes up for a time that was cut off to a whole tick.
    private long GetStep(TimeSpan time)
        => (long)Math.Floor(time.Ticks * _stepsPerTick + 1e-5);

    private (int Frame, Vector2 Scroll) GetPicture(long step)
        => _pictures.Length > 0
            ? (_pictures[(int)((_firstFrame + step) % _pictures.Length)], Vector2.Zero)
            : (_firstFrame, new Vector2(Wrap(step * (double)ScrollStep.X), Wrap(step * (double)ScrollStep.Y)));

    private static float Wrap(double part)
    {
        float rest = (float)(part - Math.Floor(part));
        return rest < 1.0f ? rest : 0.0f;
    }

    // An angle along an axis does not move the texture along the other one.
    private static Vector2 Clean(Vector2 step)
        => new(MathF.Abs(step.X) < 1e-5f ? 0.0f : step.X, MathF.Abs(step.Y) < 1e-5f ? 0.0f : step.Y);
}
