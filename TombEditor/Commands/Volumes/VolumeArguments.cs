#nullable enable

using System.Collections.Generic;
using System.ComponentModel;
using TombEditor.Commands.LevelInfo;
using TombEditor.Commands.Objects;
using TombLib.LevelData;

namespace TombEditor.Commands.Volumes;

/// <summary>The two lists of event sets.</summary>
public enum EventSetKind
{
    /// <summary>The event sets that volumes run.</summary>
    Volume,

    /// <summary>The event sets that the game runs at level events.</summary>
    Global
}

/// <summary>An event set, by its index or its name.</summary>
/// <param name="Index">The index of the set in its list.</param>
/// <param name="Name">The name of the set.</param>
public sealed record EventSetReference(
    [property: Description("The index of the set in its list, as eventSets.list gives it.")] int? Index = null,
    [property: Description("The name of the set, instead of the index.")] string? Name = null);

/// <summary>A rotation of a box volume, in degrees.</summary>
/// <param name="Y">The turn around the vertical axis.</param>
/// <param name="X">The tilt.</param>
/// <param name="Roll">The roll.</param>
public sealed record VolumeRotation(
    [property: Description("The turn around the vertical axis, in degrees.")] float Y = 0.0f,
    [property: Description("The tilt, in degrees.")] float X = 0.0f,
    [property: Description("The roll, in degrees.")] float Roll = 0.0f);

/// <summary>The arguments of <c>volumes.add</c>.</summary>
/// <param name="Room">The slot of the room.</param>
/// <param name="X">The sector column.</param>
/// <param name="Z">The sector row.</param>
/// <param name="Shape">The shape.</param>
/// <param name="Size">The size of a box.</param>
/// <param name="Diameter">The diameter of a sphere.</param>
/// <param name="Height">The height of the middle above the floor.</param>
/// <param name="Rotation">The rotation of a box.</param>
/// <param name="EventSet">The volume event set that the volume runs.</param>
/// <param name="Enabled">Whether the volume is on.</param>
/// <param name="DetectInAdjacentRooms">Whether the volume detects objects in the rooms next to it.</param>
public sealed record AddVolumeArguments(
    [property: Description("The slot of the room.")] int Room,
    [property: Description("The sector column in the room, from 0; the volume is centered on the middle of the sector.")] int X,
    [property: Description("The sector row in the room, from 0.")] int Z,
    [property: Description("The shape: box or sphere.")] VolumeShape Shape,
    [property: Description("The size of a box along its own axes, in world units, each from 32 to 65535 (1024 are a sector, 256 a click); left out, one sector each way. Not for a sphere.")] ObjectSize? Size = null,
    [property: Description("The diameter of a sphere, in world units, from 128 to 16384; left out, 1024. Not for a box.")] float? Diameter = null,
    [property: Description("The height of the middle of the volume above the floor at the middle of the sector, in world units; left out, the volume sits on the floor (half its height).")] float? Height = null,
    [property: Description("The rotation of a box in degrees; left out, none. Not for a sphere.")] VolumeRotation? Rotation = null,
    [property: Description("The volume event set that the volume runs, by index or name from eventSets.list; left out, none (the volume does nothing until it gets one).")] EventSetReference? EventSet = null,
    [property: Description("Whether the volume is on. True by default.")] bool Enabled = true,
    [property: Description("Whether the volume also detects objects in the rooms next to its room. False by default.")] bool DetectInAdjacentRooms = false);

/// <summary>The arguments of <c>volumes.edit</c>.</summary>
/// <param name="Volume">The volume.</param>
/// <param name="Size">The new size of a box.</param>
/// <param name="Diameter">The new diameter of a sphere.</param>
/// <param name="Rotation">The new rotation of a box.</param>
/// <param name="EventSet">The new event set.</param>
/// <param name="ClearEventSet">Whether the volume loses its event set.</param>
/// <param name="Enabled">Whether the volume is on.</param>
/// <param name="DetectInAdjacentRooms">Whether the volume detects objects in the rooms next to it.</param>
public sealed record EditVolumeArguments(
    [property: Description("The volume: its room, index and fingerprint from volumes.list or objects.list, or its Lua name.")] ObjectTarget Volume,
    [property: Description("The new size of a box along its own axes, in world units, each from 32 to 65535; left out, it stays.")] ObjectSize? Size = null,
    [property: Description("The new diameter of a sphere, in world units, from 128 to 16384; left out, it stays.")] float? Diameter = null,
    [property: Description("The new rotation of a box in degrees; left out, it stays.")] VolumeRotation? Rotation = null,
    [property: Description("The volume event set that the volume runs, by index or name from eventSets.list; left out, it stays.")] EventSetReference? EventSet = null,
    [property: Description("Whether the volume loses its event set; it then does nothing.")] bool ClearEventSet = false,
    [property: Description("Whether the volume is on; left out, it stays.")] bool? Enabled = null,
    [property: Description("Whether the volume also detects objects in the rooms next to its room; left out, it stays.")] bool? DetectInAdjacentRooms = null);

/// <summary>An event of an event set that calls a function of the level script.</summary>
/// <param name="Type">When the event runs.</param>
/// <param name="Function">The Lua function.</param>
/// <param name="Argument">The argument of the function.</param>
/// <param name="CallCounter">How many times the event can run.</param>
/// <param name="Enabled">Whether the event is on.</param>
public sealed record EventScript(
    [property: Description("When the event runs: onVolumeEnter, onVolumeInside or onVolumeLeave in a volume event set; onLoop, onLoadGame, onSaveGame, onLevelStart, onLevelEnd, onUseItem, onFreeze, onPickup, onVehicleEnter or onVehicleLeave in a global event set.")] EventType Type,
    [property: Description("The name of the function of LevelFuncs in the Lua script of the level that the event calls; an empty name clears the event.")] string Function,
    [property: Description("The argument that the event passes to the function, as Lua source text; empty for none.")] string Argument = "",
    [property: Description("How many times the event can run, from 0; 0 means no limit.")] int CallCounter = 0,
    [property: Description("Whether the event is on.")] bool Enabled = true);

/// <summary>The arguments of <c>eventSets.add</c>.</summary>
/// <param name="Kind">The list of the set.</param>
/// <param name="Name">The name.</param>
/// <param name="Folder">The folder in the event set editor.</param>
/// <param name="Activators">What sets off a volume event set.</param>
/// <param name="Events">The events that call level script functions.</param>
public sealed record AddEventSetArguments(
    [property: Description("The list of the set: volume (run by volumes) or global (run by the game at level events).")] EventSetKind Kind,
    [property: Description("The name of the set, unique in its list; triggers of the kind volumeEvent or globalEvent name the set by it.")] string Name,
    [property: Description("The folder of the set in the event set editor; empty for none.")] string Folder = "",
    [property: Description("What sets off a volume event set: player, npcs, otherMoveables, statics, flybys or physicalObjects; left out, the player. Not for a global set.")] IReadOnlyList<VolumeActivator>? Activators = null,
    [property: Description("The events that call a function of the level script; the other events of the set do nothing.")] IReadOnlyList<EventScript>? Events = null);

/// <summary>The arguments of <c>eventSets.edit</c>.</summary>
/// <param name="Kind">The list of the set.</param>
/// <param name="Set">The set.</param>
/// <param name="Name">The new name.</param>
/// <param name="Folder">The new folder.</param>
/// <param name="Activators">The new activators.</param>
/// <param name="Events">The events to set.</param>
/// <param name="ReplaceNodes">Whether an event made in the node editor may be replaced.</param>
public sealed record EditEventSetArguments(
    [property: Description("The list of the set: volume or global.")] EventSetKind Kind,
    [property: Description("The set, by index or name from eventSets.list.")] EventSetReference Set,
    [property: Description("The new name, unique in its list; left out, it stays. Node chains that name the set follow the new name; triggers that name it do not (the answer lists them).")] string? Name = null,
    [property: Description("The new folder; left out, it stays.")] string? Folder = null,
    [property: Description("The new activators of a volume event set; left out, they stay.")] IReadOnlyList<VolumeActivator>? Activators = null,
    [property: Description("The events to set; the events that are left out stay as they are.")] IReadOnlyList<EventScript>? Events = null,
    [property: Description("Whether an event that runs node chains made in the node editor may be replaced by a script function; false by default, which refuses.")] bool ReplaceNodes = false);

/// <summary>The arguments of <c>eventSets.remove</c>.</summary>
/// <param name="Kind">The list of the set.</param>
/// <param name="Set">The set.</param>
public sealed record RemoveEventSetArguments(
    [property: Description("The list of the set: volume or global.")] EventSetKind Kind,
    [property: Description("The set, by index or name from eventSets.list.")] EventSetReference Set);
