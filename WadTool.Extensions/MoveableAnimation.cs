using System;
using System.Collections.Generic;
using System.Numerics;

namespace WadTool.Extensions;

/// <summary>
/// An animation of a moveable, as the animation editor shows it. Other animations are named by their places in the list.
/// </summary>
/// <param name="Name">The name.</param>
/// <param name="Frames">The key frames.</param>
/// <remarks>What only TombEngine has is kept in the wads of the other engines, but does nothing there.</remarks>
public sealed record MoveableAnimation(string Name, IReadOnlyList<MoveableFrame> Frames)
{
    /// <summary>Gets the number of game frames from one key frame to the next, from 1 to 255.</summary>
    public int FrameRate { get; init; } = 1;

    /// <summary>Gets the state that the object is in.</summary>
    public int State { get; init; }

    /// <summary>Gets the last game frame, from 0 to 32767, or <see langword="null"/> for the one of the last key frame. An animation that was read has the number, which does not follow other key frames.</summary>
    public int? EndFrame { get; init; }

    /// <summary>Gets the animation that follows this one.</summary>
    public int NextAnimation { get; init; }

    /// <summary>Gets the game frame at which the next animation begins.</summary>
    public int NextFrame { get; init; }

    /// <summary>Gets the forward speed at the start.</summary>
    public float StartSpeed { get; init; }

    /// <summary>Gets the forward speed at the end.</summary>
    public float EndSpeed { get; init; }

    /// <summary>Gets the sideways speed at the start.</summary>
    public float StartSideSpeed { get; init; }

    /// <summary>Gets the sideways speed at the end.</summary>
    public float EndSideSpeed { get; init; }

    /// <summary>Gets what lets the object go to another state before the end.</summary>
    public IReadOnlyList<AnimationStateChange> StateChanges { get; init; } = [];

    /// <summary>Gets the commands, such as sounds.</summary>
    public IReadOnlyList<AnimationCommand> Commands { get; init; } = [];

    /// <summary>Gets the number of game frames in which TombEngine blends the end into the next animation.</summary>
    public int BlendFrames { get; init; }

    /// <summary>Gets how it does that.</summary>
    public BlendCurve Blending { get; init; } = BlendCurve.Linear;

    /// <summary>Gets which movements of the first bone move the object itself in TombEngine.</summary>
    public RootMotion RootMotion { get; init; }
}

/// <summary>
/// A key frame of an animation.
/// </summary>
/// <param name="Position">The place of the first bone.</param>
/// <param name="Rotations">The turns of the bones about their X, Y and Z axes, in degrees, one for each bone in the order of the list. WadTool keeps them from 0 to 360.</param>
public sealed record MoveableFrame(Vector3 Position, IReadOnlyList<Vector3> Rotations)
{
    /// <summary>
    /// Gets the box that things collide with. Its corners are kept as they are: many key frames, such as those from the original games, have the highest Y in <see cref="WadBox.Lowest"/>.
    /// </summary>
    public WadBox CollisionBox { get; init; }
}

/// <summary>
/// Lets an object go to another state while an animation runs.
/// </summary>
/// <param name="State">The state that the object wants to go to.</param>
/// <param name="FirstFrame">The first game frame of the animation in which it can.</param>
/// <param name="LastFrame">The last one.</param>
/// <param name="NextAnimation">The animation that follows then.</param>
/// <param name="NextFrame">The game frame at which that begins.</param>
/// <remarks>All numbers are from 0 to 32767.</remarks>
public sealed record AnimationStateChange(int State, int FirstFrame, int LastFrame, int NextAnimation, int NextFrame)
{
    /// <summary>
    /// Gets the game frame of the next animation that belongs to <see cref="LastFrame"/> in TombEngine, which picks one from <see cref="NextFrame"/> to this by how far the animation is. Without it, that is
    /// always <see cref="NextFrame"/>.
    /// </summary>
    public int? NextLastFrame { get; init; }

    /// <summary>Gets the number of game frames in which TombEngine blends the two animations.</summary>
    public int BlendFrames { get; init; }

    /// <summary>Gets how it does that.</summary>
    public BlendCurve Blending { get; init; } = BlendCurve.Linear;
}

/// <summary>
/// How a blend between two animations goes on, as a Bezier curve from no time and no blend at 0, 0 to its end at 1, 1.
/// </summary>
/// <param name="StartHandle">The handle that pulls the curve at the start.</param>
/// <param name="EndHandle">The handle that pulls it at the end.</param>
public sealed record BlendCurve(Vector2 StartHandle, Vector2 EndHandle)
{
    /// <summary>Gets the curve that is a line.</summary>
    public static BlendCurve Linear { get; } = new(Vector2.Zero, Vector2.One);

    /// <summary>Gets the start of the curve.</summary>
    public Vector2 Start { get; init; } = Vector2.Zero;

    /// <summary>Gets the end of the curve.</summary>
    public Vector2 End { get; init; } = Vector2.One;
}

/// <summary>
/// Movements of the first bone of an object.
/// </summary>
[Flags]
public enum RootMotion
{
    /// <summary>
    /// None.
    /// </summary>
    None = 0,

    /// <summary>
    /// The way along the X axis.
    /// </summary>
    MoveX = 1,

    /// <summary>
    /// The way along the Y axis.
    /// </summary>
    MoveY = 2,

    /// <summary>
    /// The way along the Z axis.
    /// </summary>
    MoveZ = 4,

    /// <summary>
    /// The turn about the X axis.
    /// </summary>
    TurnX = 8,

    /// <summary>
    /// The turn about the Y axis.
    /// </summary>
    TurnY = 16,

    /// <summary>
    /// The turn about the Z axis.
    /// </summary>
    TurnZ = 32
}
