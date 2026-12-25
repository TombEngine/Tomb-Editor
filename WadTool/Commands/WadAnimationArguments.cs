#nullable enable

using System.Collections.Generic;
using System.ComponentModel;

namespace WadTool.Commands;

/// <summary>An animation of a moveable, as the animation commands name it.</summary>
/// <param name="Id">The moveable.</param>
/// <param name="Index">The index of the animation.</param>
/// <param name="Area">The wad of the moveable.</param>
public sealed record AnimationSourceArgument(
    [property: Description("The moveable that has the animation.")] WadObjectIdArgument Id,
    [property: Description("The index of the animation, as animations.list gave it.")] int Index,
    [property: Description("The wad that holds the moveable: destination (the default) or source.")] string? Area = null);

/// <summary>The arguments of <c>animation.add</c>.</summary>
/// <param name="Id">The moveable of the destination wad.</param>
/// <param name="Name">The name of the new animation.</param>
/// <param name="CopyFrom">The animation to copy, or <see langword="null"/> for a new animation of one key frame in the rest pose.</param>
/// <param name="Fingerprint">The fingerprint of the animation list of the moveable.</param>
public sealed record AddAnimationArguments(
    [property: Description("The moveable of the destination wad that gets the animation; it is added at the end of its list.")] WadObjectIdArgument Id,
    [property: Description("The name of the new animation; without it the name of the copied animation, or New Animation and its index.")] string? Name = null,
    [property: Description("An animation to copy, of this moveable or of another one with the same number of bones, in either wad; without it the new animation has one key frame in the rest pose.")] AnimationSourceArgument? CopyFrom = null,
    [property: Description("The fingerprint that animations.list answered for the moveable. With it the command is refused when the animations changed since.")] string? Fingerprint = null);

/// <summary>The arguments of <c>animation.delete</c>.</summary>
/// <param name="Id">The moveable of the destination wad.</param>
/// <param name="Index">The index of the animation.</param>
/// <param name="Fingerprint">The fingerprint of the animation list of the moveable.</param>
public sealed record DeleteAnimationArguments(
    [property: Description("The moveable of the destination wad.")] WadObjectIdArgument Id,
    [property: Description("The index of the animation to delete. The animations after it move down by one, and the next animations and the state changes that point past it follow.")] int Index,
    [property: Description("The fingerprint that animations.list answered for the moveable. With it the command is refused when the animations changed since, because the index may name another animation.")] string? Fingerprint = null);

/// <summary>The arguments of <c>animation.setProperties</c>.</summary>
/// <param name="Id">The moveable of the destination wad.</param>
/// <param name="Index">The index of the animation.</param>
/// <param name="Fingerprint">The fingerprint of the animation list of the moveable.</param>
/// <param name="Name">The new name, or <see langword="null"/> to keep it.</param>
/// <param name="FrameRate">The new frame rate, or <see langword="null"/> to keep it.</param>
/// <param name="EndFrame">The new end frame, or <see langword="null"/> to keep it.</param>
/// <param name="StateId">The new state, or <see langword="null"/> to keep it.</param>
/// <param name="NextAnimation">The new next animation, or <see langword="null"/> to keep it.</param>
/// <param name="NextFrame">The new next frame, or <see langword="null"/> to keep it.</param>
/// <param name="StartVelocity">The new start velocity, or <see langword="null"/> to keep it.</param>
/// <param name="EndVelocity">The new end velocity, or <see langword="null"/> to keep it.</param>
/// <param name="StartLateralVelocity">The new start lateral velocity, or <see langword="null"/> to keep it.</param>
/// <param name="EndLateralVelocity">The new end lateral velocity, or <see langword="null"/> to keep it.</param>
/// <param name="BlendFrameCount">The new number of blend frames, or <see langword="null"/> to keep it.</param>
public sealed record SetAnimationPropertiesArguments(
    [property: Description("The moveable of the destination wad.")] WadObjectIdArgument Id,
    [property: Description("The index of the animation.")] int Index,
    [property: Description("The fingerprint that animations.list answered for the moveable. With it the command is refused when the animations changed since, because the index may name another animation.")] string? Fingerprint = null,
    [property: Description("The new name; it must not be empty.")] string? Name = null,
    [property: Description("The new frame rate: the number of game frames per key frame, from 1 to 255. The end frame is scaled with it, as the animation editor does, unless endFrame is given too.")] int? FrameRate = null,
    [property: Description("The new end frame: the number of the last game frame of the animation, from 0 to 32767.")] int? EndFrame = null,
    [property: Description("The new state id: the state of the object that the animation belongs to, from 0 to 65535; stateName of animations.list names the states.")] int? StateId = null,
    [property: Description("The index of the animation that follows this one when it ends.")] int? NextAnimation = null,
    [property: Description("The game frame of the next animation where it starts, from 0 to 65535.")] int? NextFrame = null,
    [property: Description("The forward velocity (along the facing direction) at the start, in world units per game frame.")] float? StartVelocity = null,
    [property: Description("The forward velocity (along the facing direction) at the end, in world units per game frame.")] float? EndVelocity = null,
    [property: Description("The lateral (sideways) velocity at the start, in world units per game frame.")] float? StartLateralVelocity = null,
    [property: Description("The lateral (sideways) velocity at the end, in world units per game frame.")] float? EndLateralVelocity = null,
    [property: Description("The number of game frames over which the animation blends into the next one (TombEngine), from 0 to 65535.")] int? BlendFrameCount = null);

/// <summary>An animation, as <c>animations.list</c> and the animation commands answer it.</summary>
/// <param name="Index">The index of the animation.</param>
/// <param name="Name">The name.</param>
/// <param name="FrameRate">The game frames per key frame.</param>
/// <param name="KeyFrames">The number of key frames.</param>
/// <param name="Frames">The number of game frames.</param>
/// <param name="EndFrame">The last game frame.</param>
/// <param name="StateId">The state.</param>
/// <param name="StateName">The name of the state.</param>
/// <param name="NextAnimation">The animation that follows.</param>
/// <param name="NextFrame">The frame of the next animation where it starts.</param>
/// <param name="StartVelocity">The forward velocity (along the facing direction) at the start.</param>
/// <param name="EndVelocity">The forward velocity (along the facing direction) at the end.</param>
/// <param name="StartLateralVelocity">The lateral (sideways) velocity at the start.</param>
/// <param name="EndLateralVelocity">The lateral (sideways) velocity at the end.</param>
/// <param name="BlendFrameCount">The number of blend frames.</param>
/// <param name="StateChanges">The number of state changes.</param>
/// <param name="Commands">The number of animation commands.</param>
public sealed record AnimationSummary(
    [property: Description("The index of the animation, which the animation commands take.")] int Index,
    [property: Description("The name of the animation.")] string Name,
    [property: Description("The number of game frames per key frame.")] int FrameRate,
    [property: Description("The number of key frames, which animation.getFrames answers.")] int KeyFrames,
    [property: Description("The number of game frames that the key frames span: (keyFrames - 1) * frameRate + 1, or 0 without key frames.")] int Frames,
    [property: Description("The number of the last game frame of the animation.")] int EndFrame,
    [property: Description("The state id of the animation.")] int StateId,
    [property: Description("The name of the state in the catalog of the game version of the wad.")] string StateName,
    [property: Description("The index of the animation that follows this one when it ends.")] int NextAnimation,
    [property: Description("The game frame of the next animation where it starts.")] int NextFrame,
    [property: Description("The forward velocity (along the facing direction) at the start, in world units per game frame.")] float StartVelocity,
    [property: Description("The forward velocity (along the facing direction) at the end, in world units per game frame.")] float EndVelocity,
    [property: Description("The lateral (sideways) velocity at the start, in world units per game frame.")] float StartLateralVelocity,
    [property: Description("The lateral (sideways) velocity at the end, in world units per game frame.")] float EndLateralVelocity,
    [property: Description("The number of game frames over which the animation blends into the next one (TombEngine).")] int BlendFrameCount,
    [property: Description("The number of state changes, which animation.get answers.")] int StateChanges,
    [property: Description("The number of animation commands (sounds, effects, jumps), which animation.get answers.")] int Commands);

/// <summary>What <c>animations.list</c> answers.</summary>
/// <param name="Area">The wad of the moveable.</param>
/// <param name="Id">The moveable.</param>
/// <param name="Fingerprint">The fingerprint of the list.</param>
/// <param name="Animations">The animations, in the order of their indices.</param>
public sealed record AnimationList(
    [property: Description("The wad of the moveable: destination or source.")] string Area,
    [property: Description("The moveable.")] WadObjectIdArgument Id,
    [property: Description("The fingerprint of the list, which the animation commands take to check that the indices still name the same animations.")] string Fingerprint,
    [property: Description("The animations, in the order of their indices.")] IReadOnlyList<AnimationSummary> Animations);

/// <summary>What <c>animation.add</c> and <c>animation.setProperties</c> answer.</summary>
/// <param name="Animation">The animation after the change.</param>
/// <param name="Fingerprint">The fingerprint of the animation list after the change.</param>
/// <param name="Count">The number of animations of the moveable.</param>
public sealed record AnimationEditResult(
    [property: Description("The animation after the change.")] AnimationSummary Animation,
    [property: Description("The fingerprint of the animation list of the moveable after the change, for the next command.")] string Fingerprint,
    [property: Description("The number of animations of the moveable after the change.")] int Count) : WadEditAnswer;

/// <summary>What <c>animation.delete</c> answers.</summary>
/// <param name="Fingerprint">The fingerprint of the animation list after the change.</param>
/// <param name="Count">The number of animations of the moveable.</param>
/// <param name="Orphaned">The animations whose next animation or state change pointed at the deleted animation.</param>
public sealed record DeleteAnimationResult(
    [property: Description("The fingerprint of the animation list of the moveable after the change, for the next command.")] string Fingerprint,
    [property: Description("The number of animations of the moveable after the change.")] int Count,
    [property: Description("The indices (after the change) of the animations whose next animation or a state change pointed at the deleted animation; they now point at the animation that took its index, and may need a fix.")] IReadOnlyList<int> Orphaned) : WadEditAnswer;
