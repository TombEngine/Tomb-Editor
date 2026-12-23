#nullable enable

using System.Collections.Generic;
using System.ComponentModel;
using TombEditor.Commands.Objects;
using TombLib.LevelData;

namespace TombEditor.Commands.Cameras;

/// <summary>What <c>cameras.edit</c> answers.</summary>
/// <param name="Camera">The camera with its address.</param>
/// <param name="Fingerprint">The fingerprint of the object list of its room.</param>
/// <param name="Values">The values of the camera.</param>
/// <param name="Modes">The modes of the game version.</param>
/// <param name="Changed">The names of what changed.</param>
/// <param name="Notes">What the game version does not use.</param>
public sealed record CameraResult(
    [property: Description("The camera as objects.list shows it: its room, index, position, script id and Lua name.")] ObjectSummary Camera,
    [property: Description("The fingerprint of the object list of its room, for the next command.")] string Fingerprint,
    [property: Description("The mode, the move timer and the glide out of the camera after the change.")] CameraDetails Values,
    [property: Description("The modes that a camera can have in the game version of the level.")] IReadOnlyList<CameraInstanceMode> Modes,
    [property: Description("The names of what changed (mode, moveTimer, glideOut); empty when the camera already had the values given, and then no undo step was made.")] IReadOnlyList<string> Changed,
    [property: Description("What the game version does not use of the values of the camera.")] IReadOnlyList<string> Notes);

/// <summary>What <c>sinks.edit</c> answers.</summary>
/// <param name="Sink">The sink with its address.</param>
/// <param name="Fingerprint">The fingerprint of the object list of its room.</param>
/// <param name="Strength">The strength.</param>
/// <param name="Changed">Whether the strength changed.</param>
public sealed record SinkResult(
    [property: Description("The sink as objects.list shows it.")] ObjectSummary Sink,
    [property: Description("The fingerprint of the object list of its room, for the next command.")] string Fingerprint,
    [property: Description("The strength as the sink window shows it, from 1 to 32 (objects.get shows the stored value, one less).")] int Strength,
    [property: Description("Whether the strength changed; false when the sink already had it, and then no undo step was made.")] bool Changed);

/// <summary>A flag of a flyby camera.</summary>
/// <param name="Bit">The bit.</param>
/// <param name="Meaning">What the flag does.</param>
public sealed record FlybyFlag(
    [property: Description("The bit of the flag, from 0 to 15.")] int Bit,
    [property: Description("What the flag does in the game version, in the words of the flyby window.")] string Meaning);

/// <summary>The values of a flyby camera.</summary>
/// <param name="Sequence">The sequence.</param>
/// <param name="Number">The number.</param>
/// <param name="Timer">The timer.</param>
/// <param name="Flags">The flags.</param>
/// <param name="FlagsOn">The flags that are on.</param>
/// <param name="Speed">The speed.</param>
/// <param name="Fov">The field of view.</param>
/// <param name="Rotation">The rotation.</param>
/// <param name="DepthOfField">The depth of field.</param>
public sealed record FlybyValues(
    [property: Description("The sequence, from 0 to 255.")] int Sequence,
    [property: Description("The number in the sequence, from 0 to 255.")] int Number,
    [property: Description("The timer, which flags 7 (jump) and 8 (freeze) use.")] int Timer,
    [property: Description("The flags as a number.")] int Flags,
    [property: Description("The bits of the flags that are on.")] IReadOnlyList<int> FlagsOn,
    [property: Description("The speed toward the next camera, from 0 to about 100.")] float Speed,
    [property: Description("The field of view, in degrees.")] float Fov,
    [property: Description("The rotation in degrees.")] ObjectRotation Rotation,
    [property: Description("The depth of field in Tomb Engine; null in other game versions, which have none.")] FlybyDepthOfField? DepthOfField);

/// <summary>A flyby camera with its address.</summary>
/// <param name="Object">The summary of the camera.</param>
/// <param name="Fingerprint">The fingerprint of the object list of its room.</param>
/// <param name="Flyby">The values.</param>
public sealed record FlybyCameraEntry(
    [property: Description("The camera as objects.list shows it: its room, index, position, script id and Lua name.")] ObjectSummary Object,
    [property: Description("The fingerprint of the object list of its room, for the next command.")] string Fingerprint,
    [property: Description("The values of the flyby camera.")] FlybyValues Flyby);

/// <summary>A flyby sequence.</summary>
/// <param name="Sequence">The number of the sequence.</param>
/// <param name="Cameras">The cameras.</param>
/// <param name="DuplicateNumbers">The numbers that several cameras have.</param>
/// <param name="MissingNumbers">The numbers that no camera has.</param>
/// <param name="Triggers">The triggers that start the sequence.</param>
public sealed record FlybySequenceInfo(
    [property: Description("The number of the sequence.")] int Sequence,
    [property: Description("The cameras of the sequence in the order of their numbers, which is the order in which the game plays them.")] IReadOnlyList<FlybyCameraEntry> Cameras,
    [property: Description("The numbers that more than one camera of the sequence has; the game plays only one of them, and the compiler warns.")] IReadOnlyList<int> DuplicateNumbers,
    [property: Description("The numbers from 0 to the highest number that no camera has.")] IReadOnlyList<int> MissingNumbers,
    [property: Description("The triggers of the target type flyByCamera that start the sequence, with their addresses.")] IReadOnlyList<TriggerEntry> Triggers);

/// <summary>What <c>flybys.list</c> answers.</summary>
/// <param name="Engine">The game version.</param>
/// <param name="Available">Whether the level has flyby sequences.</param>
/// <param name="Flags">The meanings of the flags.</param>
/// <param name="Sequences">The sequences of the page.</param>
/// <param name="Total">The number of sequences.</param>
/// <param name="Offset">The offset of the page.</param>
/// <param name="Remaining">The number of sequences after the page.</param>
/// <param name="Fingerprint">The fingerprint of the values of this answer.</param>
public sealed record FlybyListResult(
    [property: Description("The game version of the level.")] TRVersion.Game Engine,
    [property: Description("Whether the game plays flyby sequences: from TR4, and in TRX unless the level converts its flyby cameras to cinematic frames.")] bool Available,
    [property: Description("The 16 flags of a flyby camera with what each does in the game version.")] IReadOnlyList<FlybyFlag> Flags,
    [property: Description("The sequences of the page, in the order of their numbers.")] IReadOnlyList<FlybySequenceInfo> Sequences,
    [property: Description("The number of sequences.")] int Total,
    [property: Description("The number of sequences skipped before the page.")] int Offset,
    [property: Description("The number of sequences after the page; pass offset plus the number of sequences of the page for the next one.")] int Remaining,
    [property: Description("The fingerprint of the values of this answer; it changes when any of them changes.")] string Fingerprint);

/// <summary>What <c>flybys.add</c> and <c>flybys.edit</c> answer.</summary>
/// <param name="Camera">The flyby camera.</param>
/// <param name="Changed">The names of what changed.</param>
/// <param name="Renumbered">The number of other cameras that moved up by one.</param>
/// <param name="Notes">What is wrong with the sequence.</param>
public sealed record FlybyResult(
    [property: Description("The flyby camera after the change, with its address.")] FlybyCameraEntry Camera,
    [property: Description("The names of what changed (sequence, number, timer, speed, fov, rotation, flags, depthOfField); empty when the camera already had the values given, and then no undo step was made.")] IReadOnlyList<string> Changed,
    [property: Description("The number of other cameras of the sequence whose number moved up by one to make room for a new camera; 0 for an edit.")] int Renumbered,
    [property: Description("What is wrong with the sequence of the camera after the change, such as a number that two cameras have, and what the game version does not use.")] IReadOnlyList<string> Notes);
