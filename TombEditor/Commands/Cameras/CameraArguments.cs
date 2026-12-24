#nullable enable

using System.Collections.Generic;
using System.ComponentModel;
using TombEditor.Commands.Objects;
using TombLib.LevelData;

namespace TombEditor.Commands.Cameras;

/// <summary>The arguments of <c>cameras.edit</c>.</summary>
/// <param name="Camera">The camera.</param>
/// <param name="Mode">The new mode.</param>
/// <param name="MoveTimer">The new move timer.</param>
/// <param name="GlideOut">Whether the camera glides out.</param>
public sealed record EditCameraArguments(
    [property: Description("The camera: its room, index and fingerprint from objects.list, or its script id or Lua name.")] ObjectTarget Camera,
    [property: Description("The new mode: default; locked (from TR4: the camera does not follow Lara); sniper (TR5 only). Left out, it stays.")] CameraInstanceMode? Mode = null,
    [property: Description("The new move timer, from 0 to 31: how slowly the view goes to the camera; with 0 it jumps. In TR3, TR4, TR5 and TRNG it only counts whether it is 0: the view always jumps to the place of the camera, and from one camera with a target to another one it turns to the new target at once with 0 and within half a second with any other number. Left out, it stays.")] int? MoveTimer = null,
    [property: Description("Whether the camera glides back to Lara when it ends (TRNG only). Left out, it stays.")] bool? GlideOut = null);

/// <summary>The arguments of <c>sinks.edit</c>.</summary>
/// <param name="Sink">The sink.</param>
/// <param name="Strength">The new strength.</param>
public sealed record EditSinkArguments(
    [property: Description("The sink: its room, index and fingerprint from objects.list, or its script id or Lua name.")] ObjectTarget Sink,
    [property: Description("The new strength as the sink window shows it, from 1 (weak) to 32 (strong); the level stores one less.")] int Strength);

/// <summary>A rotation of a flyby camera, in degrees.</summary>
/// <param name="Y">The turn around the vertical axis.</param>
/// <param name="X">The tilt.</param>
/// <param name="Roll">The roll.</param>
public sealed record FlybyRotation(
    [property: Description("The turn around the vertical axis, in degrees; it is wrapped to 0 to 360.")] float Y = 0.0f,
    [property: Description("The tilt, in degrees from -90 (down) to 90 (up).")] float X = 0.0f,
    [property: Description("The roll around the view direction, in degrees; it is wrapped to 0 to 360.")] float Roll = 0.0f);

/// <summary>The depth of field of a flyby camera (Tomb Engine).</summary>
/// <param name="Mode">The mode.</param>
/// <param name="Distance">The distance of the sharp plane.</param>
/// <param name="Range">The depth of the sharp area.</param>
/// <param name="Strength">The strength of the blur.</param>
public sealed record FlybyDepthOfField(
    [property: Description("The mode: none, full, front or back (which side of the sharp area blurs).")] DofMode Mode,
    [property: Description("The distance from the camera to the sharp plane, in world units, from 0.")] float Distance,
    [property: Description("The depth of the sharp area around that plane, in world units, from 0.")] float Range,
    [property: Description("The strength of the blur, from 0 to 1.")] float Strength);

/// <summary>The arguments of <c>flybys.list</c>.</summary>
/// <param name="Sequence">The sequence to list alone.</param>
/// <param name="Offset">How many sequences to skip.</param>
/// <param name="Limit">The most sequences to list.</param>
public sealed record FlybyListArguments(
    [property: Description("The sequence to list alone; left out, every sequence.")] int? Sequence = null,
    [property: Description("How many sequences to skip, from 0, for the next page.")] int Offset = 0,
    [property: Description("The most sequences to list, from 1 to 200; 50 by default.")] int Limit = AnswerPage.DefaultLimit);

/// <summary>The arguments of <c>flybys.add</c>.</summary>
/// <param name="Room">The slot of the room.</param>
/// <param name="X">The sector column.</param>
/// <param name="Z">The sector row.</param>
/// <param name="Height">The height above the floor.</param>
/// <param name="Sequence">The sequence.</param>
/// <param name="Number">The number in the sequence.</param>
/// <param name="Rotation">The rotation.</param>
/// <param name="Speed">The speed.</param>
/// <param name="Fov">The field of view.</param>
/// <param name="Timer">The timer.</param>
/// <param name="Flags">The flags.</param>
public sealed record AddFlybyArguments(
    [property: Description("The slot of the room.")] int Room,
    [property: Description("The sector column in the room, from 0; the camera is placed over the middle of the sector.")] int X,
    [property: Description("The sector row in the room, from 0.")] int Z,
    [property: Description("The sequence, from 0 to 7 in TR4, to 15 in TR5 and to 255 in the others.")] int Sequence,
    [property: Description("The height of the camera above the floor at the middle of the sector, in world units (256 are a click); 0 by default, where the editor places it.")] float Height = 0.0f,
    [property: Description("The number of the camera in its sequence, from 0 to 255; the cameras of the sequence from this number on move up by one. Left out, the camera comes last.")] int? Number = null,
    [property: Description("The rotation in degrees; left out, that of the camera before it in the sequence, as the editor copies it, or none for the first camera.")] FlybyRotation? Rotation = null,
    [property: Description("The speed toward the next camera, from 0 to about 100 as the flyby window shows it; 1 by default.")] float? Speed = null,
    [property: Description("The field of view, in degrees from 0 to 179.99; left out, that of the camera before it, or 80.")] float? Fov = null,
    [property: Description("The timer, from -32768 to 32767, which flags 7 (jump) and 8 (freeze) use; 0 by default.")] int? Timer = null,
    [property: Description("The flags as a number from 0 to 65535; each bit is a flag that flybys.list names. 0 by default.")] int? Flags = null);

/// <summary>The arguments of <c>flybys.edit</c>.</summary>
/// <param name="Camera">The flyby camera.</param>
/// <param name="Sequence">The new sequence.</param>
/// <param name="Number">The new number.</param>
/// <param name="Timer">The new timer.</param>
/// <param name="Speed">The new speed.</param>
/// <param name="Fov">The new field of view.</param>
/// <param name="Rotation">The new rotation.</param>
/// <param name="Flags">All the flags.</param>
/// <param name="SetFlags">The flags to turn on.</param>
/// <param name="ClearFlags">The flags to turn off.</param>
/// <param name="DepthOfField">The new depth of field.</param>
public sealed record EditFlybyArguments(
    [property: Description("The flyby camera: its room, index and fingerprint from flybys.list or objects.list, or its script id or Lua name.")] ObjectTarget Camera,
    [property: Description("The new sequence, from 0 to 7 in TR4, to 15 in TR5 and to 255 in the others; left out, it stays.")] int? Sequence = null,
    [property: Description("The new number in the sequence, from 0 to 255; the other cameras keep theirs, so a number that another camera has is reported. Left out, it stays.")] int? Number = null,
    [property: Description("The new timer, from -32768 to 32767; left out, it stays.")] int? Timer = null,
    [property: Description("The new speed, from 0 to about 100; left out, it stays.")] float? Speed = null,
    [property: Description("The new field of view, in degrees from 0 to 179.99; left out, it stays.")] float? Fov = null,
    [property: Description("The new rotation in degrees; left out, it stays.")] FlybyRotation? Rotation = null,
    [property: Description("All the flags as a number from 0 to 65535; left out, they stay. Not with setFlags or clearFlags.")] int? Flags = null,
    [property: Description("The bits of the flags to turn on, from 0 to 15, as flybys.list names them.")] IReadOnlyList<int>? SetFlags = null,
    [property: Description("The bits of the flags to turn off, from 0 to 15.")] IReadOnlyList<int>? ClearFlags = null,
    [property: Description("The new depth of field (Tomb Engine only); left out, it stays.")] FlybyDepthOfField? DepthOfField = null);
