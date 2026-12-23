#nullable enable

using TombLib.Wad;

namespace TombLib.LevelData.Analysis.WadValidation;

/// <summary>
/// The rules of the links and frame ranges of the animations of a moveable that the Animation Fixer of WadTool repairs and <see cref="WadValidator"/> reports: an end frame past the
/// frames of the key frames, a next animation that the moveable does not have, a next frame past the end of the next animation, and the same for each state change.
/// </summary>
/// <remarks>
/// Frames here are game frames: an animation of <c>n</c> key frames at a frame rate of <c>r</c> has <c>r * (n - 1) + 1</c> of them (<see cref="WadAnimation.GetRealNumberOfFrames"/>),
/// counted from 0.
/// </remarks>
public static class WadAnimationRules
{
    /// <summary>Gets whether the end frame of an animation is past its last game frame; the level compilers cut the animation at its last frame.</summary>
    /// <param name="animation">The animation.</param>
    /// <returns><see langword="true"/> when the end frame is not below the number of game frames.</returns>
    public static bool IsEndFramePastFrames(WadAnimation animation)
        => animation.EndFrame >= animation.GetRealNumberOfFrames();

    /// <summary>Gets whether the next animation of an animation is not one of the moveable.</summary>
    /// <param name="animation">The animation.</param>
    /// <param name="animationCount">The number of animations of the moveable.</param>
    /// <returns><see langword="true"/> when the index is past the animations.</returns>
    public static bool IsNextAnimationMissing(WadAnimation animation, int animationCount)
        => animation.NextAnimation >= animationCount;

    /// <summary>Gets whether the next frame of an animation is past the end frame of its next animation.</summary>
    /// <param name="animation">The animation.</param>
    /// <param name="next">The next animation of <paramref name="animation"/>.</param>
    /// <returns><see langword="true"/> when the next frame is after the end frame.</returns>
    public static bool IsNextFramePastEnd(WadAnimation animation, WadAnimation next)
        => animation.NextFrame > next.EndFrame;

    /// <summary>Gets whether the high frame of a state change is past the game frames of the animation that has it.</summary>
    /// <param name="dispatch">The state change.</param>
    /// <param name="animation">The animation that has the state change.</param>
    /// <returns><see langword="true"/> when the high frame is above the number of game frames.</returns>
    public static bool IsHighFramePastFrames(WadAnimDispatch dispatch, WadAnimation animation)
        => dispatch.OutFrame > animation.GetRealNumberOfFrames();

    /// <summary>Gets whether the low frame of a state change is after its high frame.</summary>
    /// <param name="dispatch">The state change.</param>
    /// <returns><see langword="true"/> when the low frame is the larger.</returns>
    public static bool IsLowFrameAfterHighFrame(WadAnimDispatch dispatch)
        => dispatch.InFrame > dispatch.OutFrame;

    /// <summary>Gets whether the next animation of a state change is not one of the moveable.</summary>
    /// <param name="dispatch">The state change.</param>
    /// <param name="animationCount">The number of animations of the moveable.</param>
    /// <returns><see langword="true"/> when the index is past the animations.</returns>
    public static bool IsNextAnimationMissing(WadAnimDispatch dispatch, int animationCount)
        => dispatch.NextAnimation >= animationCount;

    /// <summary>Gets whether the next low frame of a state change is past the end frame of its next animation.</summary>
    /// <param name="dispatch">The state change.</param>
    /// <param name="next">The next animation of <paramref name="dispatch"/>.</param>
    /// <returns><see langword="true"/> when the next low frame is after the end frame.</returns>
    public static bool IsNextFramePastEnd(WadAnimDispatch dispatch, WadAnimation next)
        => dispatch.NextLowFrame > next.EndFrame;
}
