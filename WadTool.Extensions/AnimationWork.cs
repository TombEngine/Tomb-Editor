using System;
using System.Collections.Generic;

namespace WadTool.Extensions;

/// <summary>
/// Something that <see cref="EditAnimations"/> does to animations, as the animation editor does it. Game frames that move take the commands and the links that belong to them along where the editor lets them.
/// </summary>
public abstract record AnimationWork
{
    private protected AnimationWork()
    { }
}

/// <summary>
/// Key frames of an animation, both ends included.
/// </summary>
/// <param name="First">The number of the first key frame from 0.</param>
/// <param name="Last">The number of the last one.</param>
public readonly record struct KeyFrameRange(int First, int Last);

/// <summary>
/// Puts key frames into an animation. The end moves with its pose. The commands and the links stay at their frame numbers, unless <see cref="EditAnimations.MovesFrameLinks"/> is set.
/// </summary>
/// <param name="Animation">The number of the animation.</param>
/// <param name="KeyFrame">The number that the first new key frame gets, from 0 to the number of key frames.</param>
/// <param name="Frames">The key frames, at least one, with as many bones as the moveable.</param>
public sealed record InsertFrames(int Animation, int KeyFrame, IReadOnlyList<MoveableFrame> Frames) : AnimationWork;

/// <summary>
/// Deletes key frames of an animation. The end moves with its pose. The commands and the links stay at their frame numbers, unless <see cref="EditAnimations.MovesFrameLinks"/> is set.
/// </summary>
/// <param name="Animation">The number of the animation.</param>
/// <param name="Range">The key frames.</param>
public sealed record DeleteFrames(int Animation, KeyFrameRange Range) : AnimationWork;

/// <summary>
/// Swaps left and right. The program finds the pairs of the bones by their places, which works best for models like Lara; a warning says so for others.
/// </summary>
/// <param name="Animation">The number of the animation.</param>
public sealed record MirrorFrames(int Animation) : AnimationWork
{
    /// <summary>Gets the key frames, or <see langword="null"/> for all.</summary>
    public KeyFrameRange? Range { get; init; }
}

/// <summary>
/// Turns the order of key frames around. The commands at their frames move with them.
/// </summary>
/// <param name="Animation">The number of the animation.</param>
public sealed record ReverseFrames(int Animation) : AnimationWork
{
    /// <summary>Gets the key frames, or <see langword="null"/> for all.</summary>
    public KeyFrameRange? Range { get; init; }
}

/// <summary>
/// Slows an animation down by blended key frames between the ones that it has. The commands move with their frames.
/// </summary>
/// <param name="Animation">The number of the animation.</param>
/// <param name="Factor">How many times longer it gets, from 2.</param>
public sealed record SlowDownAnimation(int Animation, int Factor) : AnimationWork;

/// <summary>
/// Gives an animation a key frame for each game frame. It looks the same and gets the frame rate 1.
/// </summary>
/// <param name="Animation">The number of the animation.</param>
public sealed record AddEveryGameFrame(int Animation) : AnimationWork;

/// <summary>
/// Puts blended key frames in place of those between two key frames.
/// </summary>
/// <param name="Animation">The number of the animation.</param>
/// <param name="First">The number of the key frame that the blend begins with.</param>
/// <param name="Last">The number of the key frame that it ends with. To close a loop, <paramref name="First"/> is the last key frame of the animation and this is 0: the new ones come to the end then.</param>
/// <param name="Count">How many come between them.</param>
public sealed record InterpolateFrames(int Animation, int First, int Last, int Count) : AnimationWork;

/// <summary>
/// Splits an animation. The second part comes to the end of the list, and the links to its frames go there.
/// </summary>
/// <param name="Animation">The number of the animation, which keeps the first part.</param>
/// <param name="KeyFrame">The number of the key frame at which it is split, which both parts have. It is not the first or the last one.</param>
public sealed record SplitAnimation(int Animation, int KeyFrame) : AnimationWork
{
    /// <summary>Gets the name of the second part, or <see langword="null"/> for the one that the editor gives.</summary>
    public string? SecondName { get; init; }
}

/// <summary>
/// Works out the boxes that things collide with from the meshes in the pose of each key frame.
/// </summary>
/// <param name="Animation">The number of the animation.</param>
public sealed record FitCollisionBoxes(int Animation) : AnimationWork
{
    /// <summary>Gets the key frames, or <see langword="null"/> for all.</summary>
    public KeyFrameRange? Range { get; init; }

    /// <summary>Gets the numbers of the bones whose meshes count, or <see langword="null"/> for all. The hair or a weapon can be left out so.</summary>
    public IReadOnlyList<int>? Bones { get; init; }
}

/// <summary>
/// Puts the key frames of a file into an animation, which keeps its name, state, speeds, state changes, commands and links, as Import frames only does. What was past a new, earlier end moves to it.
/// </summary>
/// <param name="Animation">The number of the animation.</param>
/// <param name="Source">The animation of the file (<see cref="IWadModels.ReadAnimationsAsync"/>).</param>
public sealed record ImportFrames(int Animation, FileAnimation Source) : AnimationWork;

/// <summary>
/// Repairs animations as the Animation Fixer does. <see cref="IOpenWads.FindProblemsAsync"/> finds most of what it repairs.
/// </summary>
/// <param name="Repairs">What to repair.</param>
public sealed record FixAnimations(AnimationRepairs Repairs) : AnimationWork
{
    /// <summary>Gets the numbers of the animations, or <see langword="null"/> for all.</summary>
    public IReadOnlyList<int>? Animations { get; init; }
}

/// <summary>
/// What <see cref="FixAnimations"/> repairs.
/// </summary>
[Flags]
public enum AnimationRepairs
{
    /// <summary>
    /// Nothing.
    /// </summary>
    None = 0,

    /// <summary>
    /// An end past the key frames moves to the last game frame.
    /// </summary>
    EndFrame = 1,

    /// <summary>
    /// A next animation that is missing becomes one that is there.
    /// </summary>
    NextAnimation = 2,

    /// <summary>
    /// A next frame past the end of the next animation moves to that end.
    /// </summary>
    NextFrame = 4,

    /// <summary>
    /// The frames of a state change are cut at the last game frame, and the first one does not come after the last one.
    /// </summary>
    StateChangeFrames = 8,

    /// <summary>
    /// A next animation of a state change that is missing becomes the last animation.
    /// </summary>
    StateChangeNextAnimation = 16,

    /// <summary>
    /// A next frame of a state change past the end of its animation moves to that end.
    /// </summary>
    StateChangeNextFrame = 32,

    /// <summary>
    /// All of the above.
    /// </summary>
    AllLinksAndFrames = EndFrame | NextAnimation | NextFrame | StateChangeFrames | StateChangeNextAnimation | StateChangeNextFrame,

    /// <summary>
    /// The name becomes the one of the catalog of WadTool.
    /// </summary>
    Name = 64
}
