using System.Collections.Generic;
using TombLib.Extensions;

namespace WadTool.Extensions;

/// <summary>
/// Something in an object of a wad that the game does not take as it is (<see cref="IOpenWads.FindProblemsAsync"/>).
/// </summary>
/// <param name="Slot">The object.</param>
/// <param name="Kind">
/// What is wrong, as a fixed name that an extension can go by: <c>UnknownSlot</c>, <c>NoKeyFrames</c>, <c>EndFramePastFrames</c>, <c>NextAnimationMissing</c>, <c>NextFramePastEnd</c>,
/// <c>StateChangeNextAnimationMissing</c>, <c>StateChangeNextFramePastEnd</c>, <c>StateChangeFramesPastAnimation</c>, <c>StateChangeLowFrameAfterHighFrame</c>, <c>KeyFrameBoneCount</c>,
/// <c>FrameTooLarge</c>, <c>CommandNotInGame</c>, <c>MeshWithoutNormals</c>, <c>MeshWithoutVertexColors</c>, <c>ShineOnVertexColors</c>, <c>FaceTextureTooLarge</c>, <c>SpriteTooLarge</c> or
/// <c>ReachTooFar</c>. A later version can have more of them.
/// </param>
/// <param name="Message">What is wrong in an English sentence, with the values and what happens to them when a level is built.</param>
public sealed record ObjectProblem(WadSlot Slot, string Kind, string Message)
{
    /// <summary>
    /// Gets whether the game gets something else than the wad has, or no level can be built with it. Otherwise it does no harm, but is most likely not what was meant.
    /// </summary>
    public bool IsError { get; init; }

    /// <summary>Gets the number of the animation from 0, or <see langword="null"/> when it is not in one.</summary>
    public int? Animation { get; init; }

    /// <summary>Gets the number of the state change in <see cref="MoveableAnimation.StateChanges"/> from 0, or <see langword="null"/>.</summary>
    public int? StateChange { get; init; }

    /// <summary>Gets the number of the command in <see cref="MoveableAnimation.Commands"/> from 0, or <see langword="null"/>.</summary>
    public int? Command { get; init; }

    /// <summary>Gets the number of the bone from 0 whose mesh has the problem, or <see langword="null"/>.</summary>
    public int? Bone { get; init; }

    /// <summary>Gets the number of the sprite from 0, or <see langword="null"/>.</summary>
    public int? Sprite { get; init; }

    /// <summary>Gets the numbers of the key frames from 0 that have the problem.</summary>
    public IReadOnlyList<int> KeyFrames { get; init; } = [];

    /// <summary>Gets the numbers of the faces of the mesh from 0 that have the problem.</summary>
    public IReadOnlyList<int> Faces { get; init; } = [];
}
