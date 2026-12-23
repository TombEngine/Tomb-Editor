#nullable enable

using System.Collections.Generic;
using System.ComponentModel;
using TombLib.LevelData;

namespace TombEditor.Commands.LevelInfo;

/// <summary>What sets off a volume event set.</summary>
public enum VolumeActivator
{
    /// <summary>Lara.</summary>
    Player,

    /// <summary>The creatures.</summary>
    Npcs,

    /// <summary>The other moveables.</summary>
    OtherMoveables,

    /// <summary>The static meshes.</summary>
    Statics,

    /// <summary>The flyby cameras.</summary>
    Flybys,

    /// <summary>The physical objects.</summary>
    PhysicalObjects
}

/// <summary>An event of an event set that does something.</summary>
/// <param name="Type">When the event runs.</param>
/// <param name="Mode">How the event is written.</param>
/// <param name="Function">The Lua function of a level script event.</param>
/// <param name="Argument">The argument of that function.</param>
/// <param name="Nodes">The number of node chains of a node editor event.</param>
/// <param name="CallCounter">How many times the event can run.</param>
/// <param name="Enabled">Whether the event is on.</param>
public sealed record EventInfo(
    [property: Description("When the event runs: onVolumeEnter, onVolumeInside, onVolumeLeave for a volume event set; onLoop, onLoadGame, onSaveGame, onLevelStart, onLevelEnd, onUseItem, onFreeze, onPickup, onVehicleEnter or onVehicleLeave for a global event set.")] EventType Type,
    [property: Description("How the event is written: levelScript (it calls a Lua function of the level script) or nodeEditor (it runs a graph of nodes).")] EventSetMode Mode,
    [property: Description("The Lua function that a levelScript event calls, or null for a nodeEditor event.")] string? Function,
    [property: Description("The argument that a levelScript event passes to its function, or null.")] string? Argument,
    [property: Description("The number of node chains of a nodeEditor event; 0 for a levelScript event.")] int Nodes,
    [property: Description("How many times the event can run; 0 means no limit.")] int CallCounter,
    [property: Description("Whether the event is on.")] bool Enabled);

/// <summary>An event set of the level.</summary>
/// <param name="Index">The index of the set in its list.</param>
/// <param name="Name">The name of the set.</param>
/// <param name="Folder">The folder of the set.</param>
/// <param name="Activators">What sets off a volume event set.</param>
/// <param name="Events">The events that do something.</param>
/// <param name="Volumes">The number of volumes that run the set.</param>
public sealed record EventSetInfo(
    [property: Description("The index of the set in its list, from 0 (a volume names its set by this index in volumes.list).")] int Index,
    [property: Description("The name of the set; a trigger of the kind volumeEvent or globalEvent names its set by it.")] string Name,
    [property: Description("The folder of the set in the event set editor; empty for none.")] string Folder,
    [property: Description("What sets off a volume event set; null for a global event set.")] IReadOnlyList<VolumeActivator>? Activators,
    [property: Description("The events of the set that do something; an event with no function and no nodes is left out.")] IReadOnlyList<EventInfo> Events,
    [property: Description("The number of volumes that run the set; 0 for a global event set.")] int Volumes);

/// <summary>What <c>eventSets.list</c> answers.</summary>
/// <param name="VolumeEventSets">The volume event sets.</param>
/// <param name="GlobalEventSets">The global event sets.</param>
/// <param name="Fingerprint">The fingerprint of the values of this answer.</param>
public sealed record EventSetListResult(
    [property: Description("The event sets that volumes run (Tomb Engine), in the order of their indexes.")] IReadOnlyList<EventSetInfo> VolumeEventSets,
    [property: Description("The event sets that the game runs at level events (Tomb Engine), in the order of their indexes.")] IReadOnlyList<EventSetInfo> GlobalEventSets,
    [property: Description("The fingerprint of the values of this answer; it changes when any of them changes.")] string Fingerprint);
