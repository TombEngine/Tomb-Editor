#nullable enable

using System;
using System.Numerics;

namespace TombLib.Wad;

/// <summary>How the game moves an object over the frames of an animation from its start and end velocities.</summary>
public static class AnimationVelocity
{
    /// <summary>
    /// Gets the velocity at a frame of an animation: the start velocity at the first frame, the end velocity at the last
    /// frame, and a straight line between them.
    /// </summary>
    /// <remarks>
    /// This matches TombEngine's <c>AnimData::GetFixedMotion</c> in <c>Game/Animation/Animation.cpp</c>, which takes
    /// <c>alpha = frameNumber / max(EndFrameNumber, 1)</c> and reads the fixed motion curve at it. The TombEngine level
    /// compiler writes that curve with its handles on its end points, which makes it a straight line, and the curve holds
    /// its end values outside the range from 0 to 1. Because the last frame gets the full end velocity, a looping
    /// animation whose end velocity is the opposite of its start velocity moves the object by nothing over one loop.
    /// </remarks>
    /// <param name="start">The start velocity, in world units per game frame.</param>
    /// <param name="end">The end velocity, in world units per game frame.</param>
    /// <param name="frame">The frame, in game frames from the first frame of the animation (0).</param>
    /// <param name="frameCount">The number of game frames the animation plays: its last frame plus one.</param>
    /// <returns>The velocity at <paramref name="frame"/>, in world units per game frame.</returns>
    public static Vector3 AtFrame(Vector3 start, Vector3 end, int frame, int frameCount)
    {
        float lastFrame = Math.Max(frameCount - 1, 1);
        float alpha = Math.Clamp(frame / lastFrame, 0.0f, 1.0f);
        return Vector3.Lerp(start, end, alpha);
    }
}
