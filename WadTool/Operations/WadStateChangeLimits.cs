#nullable enable

using System;

namespace WadTool.Operations;

/// <summary>
/// The largest values of the cells of a state change (one dispatch) that the state changes editor accepts when the option to clamp the state change values is on: the limits both the editor
/// and the state change commands use. Without the option every cell goes up to <see cref="Maximum"/>.
/// </summary>
internal static class WadStateChangeLimits
{
    /// <summary>The largest value of any cell.</summary>
    public const int Maximum = short.MaxValue;

    /// <summary>Gets the largest low frame (the first game frame of the current animation where the state change can happen).</summary>
    /// <param name="highFrame">The high frame of the dispatch.</param>
    /// <param name="framesOf">The number of game frames of an animation by its index, or <c>-1</c> for an index past the list.</param>
    /// <returns>The high frame; with a high frame of zero the number of game frames of the animation 0, as the editor always did.</returns>
    public static int LowFrame(int highFrame, Func<int, int> framesOf)
        => highFrame == 0 ? framesOf(0) : highFrame;

    /// <summary>Gets the largest high frame (the last game frame of the current animation where the state change can happen).</summary>
    /// <param name="currentFrames">The number of game frames of the animation that has the state change.</param>
    /// <returns>The limit.</returns>
    public static int HighFrame(int currentFrames)
        => currentFrames;

    /// <summary>Gets the largest next animation.</summary>
    /// <param name="animationCount">The number of animations of the moveable.</param>
    /// <returns>The index of the last animation.</returns>
    public static int NextAnimation(int animationCount)
        => animationCount - 1;

    /// <summary>Gets the largest next low frame (the first game frame of the next animation where it may start).</summary>
    /// <param name="nextHighFrame">The next high frame of the dispatch.</param>
    /// <param name="nextAnimation">The next animation.</param>
    /// <param name="framesOf">The number of game frames of an animation by its index, or <c>-1</c> for an index past the list.</param>
    /// <returns>The next high frame, or the number of game frames of the next animation when it is zero.</returns>
    public static int NextLowFrame(int nextHighFrame, int nextAnimation, Func<int, int> framesOf)
        => nextHighFrame == 0 ? framesOf(nextAnimation) : nextHighFrame;

    /// <summary>Gets the largest next high frame (the last game frame of the next animation where it may start).</summary>
    /// <param name="nextAnimation">The next animation.</param>
    /// <param name="framesOf">The number of game frames of an animation by its index, or <c>-1</c> for an index past the list.</param>
    /// <returns>The number of game frames of the next animation.</returns>
    public static int NextHighFrame(int nextAnimation, Func<int, int> framesOf)
        => framesOf(nextAnimation);
}
