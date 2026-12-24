#nullable enable

using System.Collections.Generic;
using TombLib.Wad;

namespace TombLib.LevelData.Analysis.WadValidation;

/// <summary>How much a problem of a wad matters.</summary>
public enum WadProblemSeverity
{
    /// <summary>The game gets something other than the wad holds: a level compiler drops, resets or cuts it, or fails on it.</summary>
    Error,

    /// <summary>The game gets what the wad most likely means, because a level compiler fixes it up, or the data does no harm but is probably not what was meant.</summary>
    Warning
}

/// <summary>What is wrong, one value per check of <see cref="WadValidator"/>.</summary>
public enum WadProblemKind
{
    /// <summary>The catalog of the game version does not list the slot of a moveable or a sprite sequence.</summary>
    UnknownSlot,

    /// <summary>An animation has no key frames.</summary>
    NoKeyFrames,

    /// <summary>The end frame of an animation is past its last game frame.</summary>
    EndFramePastFrames,

    /// <summary>The next animation of an animation is not an animation of the moveable.</summary>
    NextAnimationMissing,

    /// <summary>The next frame of an animation is past the end frame of its next animation.</summary>
    NextFramePastEnd,

    /// <summary>The next animation of a state change is not an animation of the moveable.</summary>
    StateChangeNextAnimationMissing,

    /// <summary>The next low frame of a state change is past the end frame of its next animation.</summary>
    StateChangeNextFramePastEnd,

    /// <summary>The high frame of a state change is past the game frames of its animation.</summary>
    StateChangeFramesPastAnimation,

    /// <summary>The low frame of a state change is after its high frame.</summary>
    StateChangeLowFrameAfterHighFrame,

    /// <summary>Key frames of an animation rotate another number of bones than the moveable has.</summary>
    KeyFrameBoneCount,

    /// <summary>The key frames of an animation are longer than the classic level formats can store.</summary>
    FrameTooLarge,

    /// <summary>An animation command is one that the game version does not have.</summary>
    CommandNotInGame,

    /// <summary>A mesh lit by its normals has no normals for its vertices.</summary>
    MeshWithoutNormals,

    /// <summary>A mesh lit by its vertex colors has no color for each vertex.</summary>
    MeshWithoutVertexColors,

    /// <summary>Faces of a mesh lit by its vertex colors are shiny, which the classic games cannot show.</summary>
    ShineOnVertexColors,

    /// <summary>The textures of faces of a mesh span more than a texture page of the classic games.</summary>
    FaceTextureTooLarge,

    /// <summary>The image of a sprite is larger than the level compiler packs.</summary>
    SpriteTooLarge,

    /// <summary>A mesh or a box reaches further from the origin of its object than the level file holds (<see cref="ObjectReach"/>).</summary>
    ReachTooFar
}

/// <summary>
/// A problem of an object of a wad that <see cref="WadValidator"/> found: what is wrong, how much it matters, and where it is. The places that do not apply are
/// <see langword="null"/> or empty.
/// </summary>
/// <param name="Severity">How much the problem matters.</param>
/// <param name="Kind">What is wrong.</param>
/// <param name="Object">The object of the wad that has the problem.</param>
/// <param name="Message">What is wrong in words, with the values involved and what the level compilers do about it.</param>
public sealed record WadProblem(WadProblemSeverity Severity, WadProblemKind Kind, IWadObjectId Object, string Message)
{
    /// <summary>Gets the index of the animation of a moveable, or <see langword="null"/>.</summary>
    public int? Animation { get; init; }

    /// <summary>Gets the index of the state change in the animation, counting the state changes of every state in their order, or <see langword="null"/>.</summary>
    public int? StateChange { get; init; }

    /// <summary>Gets the index of the animation command in the animation, or <see langword="null"/>.</summary>
    public int? Command { get; init; }

    /// <summary>Gets the index of the bone whose mesh has the problem, or <see langword="null"/> for the mesh of a static or a problem of no mesh.</summary>
    public int? Bone { get; init; }

    /// <summary>Gets the index of the sprite of a sprite sequence, or <see langword="null"/>.</summary>
    public int? Sprite { get; init; }

    /// <summary>Gets the indices of the key frames that have the problem; empty when it is not one of key frames.</summary>
    public IReadOnlyList<int> KeyFrames { get; init; } = [];

    /// <summary>Gets the indices of the faces of the mesh that have the problem; empty when it is not one of faces.</summary>
    public IReadOnlyList<int> Faces { get; init; } = [];
}
