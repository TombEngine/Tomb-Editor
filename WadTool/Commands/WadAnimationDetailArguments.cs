#nullable enable

using System.Collections.Generic;
using System.ComponentModel;

namespace WadTool.Commands;

/// <summary>The curve of the blend of a state change into the next animation (TombEngine): a cubic Bezier curve from (0, 0) to (1, 1), shaped by two handles.</summary>
/// <param name="StartHandleX">The time of the first handle.</param>
/// <param name="StartHandleY">The weight of the first handle.</param>
/// <param name="EndHandleX">The time of the second handle.</param>
/// <param name="EndHandleY">The weight of the second handle.</param>
public sealed record BlendCurveValue(
    [property: Description("The time of the first handle, from 0 (the start of the blend) to 1 (its end).")] float StartHandleX,
    [property: Description("The weight of the next animation at the first handle, from 0 to 1.")] float StartHandleY,
    [property: Description("The time of the second handle, from 0 (the start of the blend) to 1 (its end).")] float EndHandleX,
    [property: Description("The weight of the next animation at the second handle, from 0 to 1.")] float EndHandleY);

/// <summary>One state change of <c>animation.setStateChanges</c>: a state and one dispatch of it, as one row of the state changes editor.</summary>
/// <param name="StateId">The state.</param>
/// <param name="LowFrame">The first game frame where the change can happen.</param>
/// <param name="HighFrame">The last game frame where the change can happen.</param>
/// <param name="NextAnimation">The animation that follows.</param>
/// <param name="NextLowFrame">The first game frame of the next animation.</param>
/// <param name="NextHighFrame">The last game frame of the next animation (TombEngine).</param>
/// <param name="BlendFrames">The game frames of the blend (TombEngine).</param>
/// <param name="BlendCurve">The curve of the blend (TombEngine).</param>
public sealed record StateChangeArgument(
    [property: Description("The state id that the object must be asked to go to for the change to happen, from 0 to 32767; stateName of animation.get names the states.")] int StateId,
    [property: Description("The first game frame of this animation where the change can happen, from 0.")] int LowFrame,
    [property: Description("The last game frame of this animation where the change can happen, from 0. With the option to clamp state change values on (the default) it is at most the number of game frames of this animation, and lowFrame is at most highFrame.")] int HighFrame,
    [property: Description("The index of the animation that the object goes to.")] int NextAnimation,
    [property: Description("The game frame of the next animation where it starts, from 0; with the clamp option at most nextHighFrame (or, when that is 0, the number of game frames of the next animation).")] int NextLowFrame,
    [property: Description("TombEngine only: the last game frame of the next animation where it may start, so the start follows the frame of the change; without it nextLowFrame. With the clamp option at most the number of game frames of the next animation.")] int? NextHighFrame = null,
    [property: Description("TombEngine only: the number of game frames over which this animation blends into the next one, from 0 to 32767; without it 0.")] int? BlendFrames = null,
    [property: Description("TombEngine only: the curve of the blend; without it the straight (linear) curve.")] BlendCurveValue? BlendCurve = null);

/// <summary>The arguments of <c>animation.setStateChanges</c>.</summary>
/// <param name="Id">The moveable of the destination wad.</param>
/// <param name="Index">The index of the animation.</param>
/// <param name="StateChanges">The state changes that replace those of the animation.</param>
/// <param name="Fingerprint">The fingerprint of the animation list of the moveable.</param>
public sealed record SetStateChangesArguments(
    [property: Description("The moveable of the destination wad.")] WadObjectIdArgument Id,
    [property: Description("The index of the animation.")] int Index,
    [property: Description("All state changes of the animation, one per dispatch, as the rows of the state changes editor; they replace the ones it has. The rows of one state become the dispatches of one state change, in the order of the rows. An empty list removes all state changes.")] IReadOnlyList<StateChangeArgument> StateChanges,
    [property: Description("The fingerprint that animations.list or animation.get answered for the moveable. With it the command is refused when the animations changed since, because the index may name another animation.")] string? Fingerprint = null);

/// <summary>One animation command of <c>animation.setCommands</c>.</summary>
/// <param name="Type">The type.</param>
/// <param name="Frame">The game frame of a sound, an effect or the end of interpolation.</param>
/// <param name="X">The X offset of a position reference.</param>
/// <param name="Y">The Y offset of a position reference.</param>
/// <param name="Z">The Z offset of a position reference.</param>
/// <param name="Horizontal">The horizontal velocity of a jump.</param>
/// <param name="Vertical">The vertical velocity of a jump.</param>
/// <param name="SoundId">The sound.</param>
/// <param name="Effect">The effect.</param>
/// <param name="Condition">Where a sound plays, or on which foot an effect plays.</param>
public sealed record AnimCommandArgument(
    [property: Description("The type of the command: setPosition, setJumpDistance, emptyHands, killEntity, playSound, flipEffect, or disableInterpolation (TombEngine only). A field that the type does not take is refused; a number it takes that is left out is 0.")] string Type,
    [property: Description("playSound, flipEffect and disableInterpolation: the game frame of the animation where it happens, from 0 to 32767.")] int? Frame = null,
    [property: Description("setPosition: the offset along X of the position reference, in world units, from -32768 to 32767.")] int? X = null,
    [property: Description("setPosition: the offset along Y (down is positive), in world units, from -32768 to 32767.")] int? Y = null,
    [property: Description("setPosition: the offset along Z (forward), in world units, from -32768 to 32767.")] int? Z = null,
    [property: Description("setJumpDistance: the first value of the jump reference, which the editor labels horizontal velocity, in world units per game frame, from -32768 to 32767.")] int? Horizontal = null,
    [property: Description("setJumpDistance: the second value of the jump reference, which the editor labels vertical velocity, in world units per game frame, from -32768 to 32767.")] int? Vertical = null,
    [property: Description("playSound: the sound id in the sound catalog, from 0 to 32767.")] int? SoundId = null,
    [property: Description("flipEffect: the number of the effect, from -32768 to 32767.")] int? Effect = null,
    [property: Description("playSound: where the sound plays: always (the default), land or water, and in TombEngine also quicksand or underwater. flipEffect: always (the default), leftFoot or rightFoot; TombEngine has no foot condition.")] string? Condition = null);

/// <summary>The arguments of <c>animation.setCommands</c>.</summary>
/// <param name="Id">The moveable of the destination wad.</param>
/// <param name="Index">The index of the animation.</param>
/// <param name="Commands">The commands that replace those of the animation.</param>
/// <param name="Fingerprint">The fingerprint of the animation list of the moveable.</param>
public sealed record SetAnimCommandsArguments(
    [property: Description("The moveable of the destination wad.")] WadObjectIdArgument Id,
    [property: Description("The index of the animation.")] int Index,
    [property: Description("All commands of the animation (sounds, effects, position and jump references), in their order; they replace the ones it has. An empty list removes all commands.")] IReadOnlyList<AnimCommandArgument> Commands,
    [property: Description("The fingerprint that animations.list or animation.get answered for the moveable. With it the command is refused when the animations changed since, because the index may name another animation.")] string? Fingerprint = null);

/// <summary>A state change, as <c>animation.get</c> answers it.</summary>
/// <param name="StateId">The state.</param>
/// <param name="StateName">The name of the state.</param>
/// <param name="LowFrame">The first game frame where the change can happen.</param>
/// <param name="HighFrame">The last game frame where the change can happen.</param>
/// <param name="NextAnimation">The animation that follows.</param>
/// <param name="NextLowFrame">The first game frame of the next animation.</param>
/// <param name="NextHighFrame">The last game frame of the next animation (TombEngine).</param>
/// <param name="BlendFrames">The game frames of the blend (TombEngine).</param>
/// <param name="BlendCurve">The curve of the blend (TombEngine).</param>
public sealed record StateChangeInfo(
    [property: Description("The state id that the object must be asked to go to for the change to happen.")] int StateId,
    [property: Description("The name of the state in the catalog of the game version of the wad.")] string StateName,
    [property: Description("The first game frame of this animation where the change can happen.")] int LowFrame,
    [property: Description("The last game frame of this animation where the change can happen.")] int HighFrame,
    [property: Description("The index of the animation that the object goes to.")] int NextAnimation,
    [property: Description("The game frame of the next animation where it starts.")] int NextLowFrame,
    [property: Description("TombEngine only (null otherwise): the last game frame of the next animation where it may start.")] int? NextHighFrame,
    [property: Description("TombEngine only (null otherwise): the number of game frames over which this animation blends into the next one.")] int? BlendFrames,
    [property: Description("TombEngine only (null otherwise): the curve of the blend.")] BlendCurveValue? BlendCurve);

/// <summary>An animation command, as <c>animation.get</c> answers it.</summary>
/// <param name="Index">The position of the command.</param>
/// <param name="Type">The type.</param>
/// <param name="Description">The command as the editor shows it.</param>
/// <param name="Frame">The game frame.</param>
/// <param name="X">The X offset.</param>
/// <param name="Y">The Y offset.</param>
/// <param name="Z">The Z offset.</param>
/// <param name="Horizontal">The horizontal velocity.</param>
/// <param name="Vertical">The vertical velocity.</param>
/// <param name="SoundId">The sound.</param>
/// <param name="Effect">The effect.</param>
/// <param name="Condition">The condition.</param>
public sealed record AnimCommandInfo(
    [property: Description("The position of the command in the list of the animation, from 0.")] int Index,
    [property: Description("The type of the command: setPosition, setJumpDistance, emptyHands, killEntity, playSound, flipEffect or disableInterpolation.")] string Type,
    [property: Description("The command as the animation commands editor lists it.")] string Description,
    [property: Description("playSound, flipEffect and disableInterpolation: the game frame of the animation where it happens; null for the other types.")] int? Frame,
    [property: Description("setPosition: the offset along X, in world units; null for the other types.")] int? X,
    [property: Description("setPosition: the offset along Y (down is positive), in world units; null for the other types.")] int? Y,
    [property: Description("setPosition: the offset along Z (forward), in world units; null for the other types.")] int? Z,
    [property: Description("setJumpDistance: the first value of the jump reference (horizontal velocity in the editor), in world units per game frame; null for the other types.")] int? Horizontal,
    [property: Description("setJumpDistance: the second value of the jump reference (vertical velocity in the editor), in world units per game frame; null for the other types.")] int? Vertical,
    [property: Description("playSound: the sound id; null for the other types.")] int? SoundId,
    [property: Description("flipEffect: the number of the effect; null for the other types.")] int? Effect,
    [property: Description("playSound: always, land, water, quicksand or underwater. flipEffect: always, leftFoot or rightFoot. Null for the other types.")] string? Condition);

/// <summary>What <c>animation.get</c>, <c>animation.setStateChanges</c> and <c>animation.setCommands</c> answer.</summary>
/// <param name="Area">The wad of the moveable.</param>
/// <param name="Id">The moveable.</param>
/// <param name="Fingerprint">The fingerprint of the animation list.</param>
/// <param name="Animation">The parameters of the animation.</param>
/// <param name="StateChanges">The state changes.</param>
/// <param name="Commands">The animation commands.</param>
/// <param name="Warnings">The sounds of the commands that the reference level does not have.</param>
public sealed record AnimationDetails(
    [property: Description("The wad of the moveable: destination or source.")] string Area,
    [property: Description("The moveable.")] WadObjectIdArgument Id,
    [property: Description("The fingerprint of the animation list of the moveable, for the next command.")] string Fingerprint,
    [property: Description("The parameters of the animation, as animations.list answers them.")] AnimationSummary Animation,
    [property: Description("The state changes, one per dispatch, in the order of the state changes editor; animation.setStateChanges takes them in this shape.")] IReadOnlyList<StateChangeInfo> StateChanges,
    [property: Description("The animation commands, in their order; animation.setCommands takes them in this shape.")] IReadOnlyList<AnimCommandInfo> Commands,
    [property: Description("What to check: the playSound commands whose sound no sound catalog of the reference level holds. Empty when there are none, and always without a reference level (reference.open).")] IReadOnlyList<string> Warnings) : WadEditAnswer;
