#nullable enable

using System.Collections.Generic;
using System.Numerics;
using TombEditor.Extensions;
using TombLib.LevelData;

namespace TombEditor.ExtensionHosting;

/// <summary>
/// The changes of an edit that passed the checks, with the objects and the rooms that they are for.
/// </summary>
internal sealed class LevelEditPlan
{
    /// <summary>Gets the objects to delete.</summary>
    public List<PositionBasedObjectInstance> Deletions { get; } = [];

    /// <summary>Gets the changes of objects.</summary>
    public List<ObjectChangePlan> Changes { get; } = [];

    /// <summary>Gets the objects to add.</summary>
    public List<ObjectAdditionPlan> Additions { get; } = [];

    /// <summary>Gets the changes of rooms.</summary>
    public List<RoomChangePlan> Rooms { get; } = [];
}

/// <summary>A change of an object.</summary>
/// <param name="Instance">The object.</param>
/// <param name="Values">The values that differ from the ones of the object.</param>
/// <param name="Room">The room that the object goes to, or <see langword="null"/> for the one that it is in.</param>
/// <param name="Position">The place in the level, or <see langword="null"/> for the one that it has.</param>
internal sealed record ObjectChangePlan(PositionBasedObjectInstance Instance, ObjectChange Values, Room? Room, Vector3? Position);

/// <summary>An object to add.</summary>
/// <param name="Instance">The object, which is in no room yet.</param>
/// <param name="Values">The values that differ from the ones of the object.</param>
/// <param name="Room">The room.</param>
/// <param name="Position">The place in the level.</param>
internal sealed record ObjectAdditionPlan(PositionBasedObjectInstance Instance, ObjectChange Values, Room Room, Vector3 Position);

/// <summary>A change of a room.</summary>
/// <param name="Room">The room.</param>
/// <param name="Name">The name, or <see langword="null"/> when it stays.</param>
/// <param name="Tags">The tags as a room stores them, or <see langword="null"/> when they stay.</param>
internal sealed record RoomChangePlan(Room Room, string? Name, List<string>? Tags);
