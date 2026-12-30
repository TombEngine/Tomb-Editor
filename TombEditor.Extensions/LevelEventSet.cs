using System;
using System.Collections.Generic;
using System.Numerics;

namespace TombEditor.Extensions;

/// <summary>
/// An event set of a TombEngine level, as in the event set editor: what happens when something enters a volume, or in the whole level.
/// </summary>
/// <param name="Kind">Whether volumes run it or the level.</param>
/// <param name="Name">The name, which no other set of the kind has. Volumes (<see cref="VolumeSettings.EventSet"/>) and nodes name the set by it.</param>
public sealed record LevelEventSet(EventSetKind Kind, string Name)
{
    /// <summary>Gets the folder in the list of the editor, such as <c>Doors/Cellar</c>, or an empty text for none.</summary>
    public string Folder { get; init; } = string.Empty;

    /// <summary>Gets what sets off a volume with the set. A global set has nothing here.</summary>
    public EventActivators Activators { get; init; } = EventActivators.Player;

    /// <summary>Gets the events. In a change, one that is not given does nothing in the game afterwards.</summary>
    public IReadOnlyList<LevelEvent> Events { get; init; } = [];
}

/// <summary>
/// What runs an event set.
/// </summary>
public enum EventSetKind
{
    /// <summary>The volumes that name it.</summary>
    Volume,

    /// <summary>The level.</summary>
    Global
}

/// <summary>
/// What sets off a volume.
/// </summary>
[Flags]
public enum EventActivators
{
    /// <summary>Nothing.</summary>
    None = 0,

    /// <summary>Lara.</summary>
    Player = 1,

    /// <summary>Creatures.</summary>
    Creatures = 2,

    /// <summary>The other moveables.</summary>
    OtherMoveables = 4,

    /// <summary>Static meshes.</summary>
    Statics = 8,

    /// <summary>Flyby cameras.</summary>
    FlybyCameras = 16
}

/// <summary>
/// What an event set does at one event.
/// </summary>
/// <param name="Type">The event: <c>OnVolumeEnter</c>, <c>OnVolumeInside</c> or <c>OnVolumeLeave</c> in a set for volumes, and such as <c>OnLoop</c> or <c>OnLevelStart</c> in a global one.</param>
public sealed record LevelEvent(string Type)
{
    /// <summary>Gets whether it runs <see cref="Function"/> and not <see cref="Nodes"/>. The other one is kept.</summary>
    public bool UsesFunction { get; init; }

    /// <summary>Gets the name of the function of the level script, without <c>LevelFuncs.</c> before it.</summary>
    public string Function { get; init; } = string.Empty;

    /// <summary>Gets what the function gets, as Lua writes it.</summary>
    public string Argument { get; init; } = string.Empty;

    /// <summary>Gets the first node of each chain. The game runs the chains from the top of the canvas to the bottom.</summary>
    public IReadOnlyList<EventNode> Nodes { get; init; } = [];

    /// <summary>Gets how many times it happens, up to 99999, or 0 for no limit.</summary>
    public int CallCount { get; init; }

    /// <summary>Gets whether it is on when the level starts.</summary>
    public bool IsEnabled { get; init; } = true;
}

/// <summary>
/// A node of an event, with the ones that follow it.
/// </summary>
/// <param name="Function">The name of the function (<see cref="NodeFunctionInfo.Name"/>), or an empty text for none.</param>
public sealed record EventNode(string Function)
{
    /// <summary>Gets whether it is a condition. Then <see cref="Next"/> runs when it is met and <see cref="Else"/> when it is not.</summary>
    public bool IsCondition { get; init; }

    /// <summary>Gets the values of its arguments. In a change, those that are not given get the default of the function.</summary>
    public IReadOnlyList<EventNodeValue> Values { get; init; } = [];

    /// <summary>Gets the node after it, or <see langword="null"/>.</summary>
    public EventNode? Next { get; init; }

    /// <summary>Gets the node that runs when a condition is not met, or <see langword="null"/>.</summary>
    public EventNode? Else { get; init; }

    /// <summary>Gets the name above it.</summary>
    public string Title { get; init; } = string.Empty;

    /// <summary>Gets the place of its upper left corner on the canvas, from 0 to 256 with Y upwards. In a change, <see langword="null"/> puts it below the node before it, or below the chain before its own.</summary>
    public Vector2? Position { get; init; }

    /// <summary>Gets its width in pixels, from 128 to 1024, or <see langword="null"/> in a change for that of a new node.</summary>
    public int? Width { get; init; }

    /// <summary>Gets its color, each part from 0 to 1, or <see langword="null"/> in a change for that of a new node.</summary>
    public Vector3? Color { get; init; }

    /// <summary>Gets whether it is locked in the editor.</summary>
    public bool IsLocked { get; init; }
}

/// <summary>
/// The value of an argument of an <see cref="EventNode"/>.
/// </summary>
/// <param name="Name">The name of the argument (<see cref="NodeArgumentInfo.Name"/>).</param>
/// <param name="Value">The value as Lua writes it, such as <c>12</c>, <c>"door_1"</c> with its quotes or <c>TEN.Color(255,0,0)</c>. The editor does not check it.</param>
public sealed record EventNodeValue(string Name, string Value);

/// <summary>
/// Adds an event set at the end of its folder. The volumes of the same edit can name it already.
/// </summary>
/// <param name="Set">The event set.</param>
/// <example>
/// A volume that switches a lamp off when Lara enters it:
/// <code>
/// EventNode node = new("DisableMoveable") { Values = [new("moveableName", "\"lamp_1\"")] };
///
/// await edits.ApplyAsync(new LevelEdit("Add a light trap",
/// [
///     new AddEventSet(new LevelEventSet(EventSetKind.Volume, "Lamp off") { Events = [new LevelEvent("OnVolumeEnter") { Nodes = [node], CallCount = 1 }] }),
///     new AddObject(LevelObjectKind.Volume, room, position) { Settings = new VolumeSettings { EventSet = "Lamp off" } }
/// ]));
/// </code>
/// </example>
public sealed record AddEventSet(LevelEventSet Set) : LevelChange;

/// <summary>
/// Replaces an event set. Read it (<see cref="ILevelEventSets.ReadAsync"/>), change the copy and give the whole one back, with <see cref="LevelEdit.ExpectedRevision"/>. Events that stay as they were are not checked again.
/// Under a new name, the volumes keep the set, and the nodes of the other sets of the kind that name it follow.
/// </summary>
/// <param name="Name">The name that it has now.</param>
/// <param name="Set">What it is afterwards, of the same kind.</param>
public sealed record ChangeEventSet(string Name, LevelEventSet Set) : LevelChange;

/// <summary>
/// Deletes an event set. The volumes that ran it have none afterwards.
/// </summary>
/// <param name="Kind">The kind.</param>
/// <param name="Name">The name.</param>
public sealed record DeleteEventSet(EventSetKind Kind, string Name) : LevelChange;
