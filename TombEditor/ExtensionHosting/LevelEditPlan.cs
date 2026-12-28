#nullable enable

using System.Collections.Generic;
using System.Numerics;
using TombEditor.Extensions;
using TombLib;
using TombLib.LevelData;
using TombLib.Utils;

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

    /// <summary>Gets the changes of sectors.</summary>
    public List<SectorChangePlan> Sectors { get; } = [];

    /// <summary>Gets the faces that turned out to be missing for their textures, once the changes were made.</summary>
    public List<MissingFace> MissingFaces { get; } = [];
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

/// <summary>A change of a sector.</summary>
/// <param name="Room">The room.</param>
/// <param name="Position">The place of the sector in the room.</param>
/// <param name="Shape">A sector with the kind, the heights and the flags that the sector gets, or <see langword="null"/> when they stay.</param>
/// <param name="Textures">The textures that faces of the sector get.</param>
internal sealed record SectorChangePlan(Room Room, VectorInt2 Position, Sector? Shape, IReadOnlyList<FaceTexturePlan> Textures);

/// <summary>A texture for a face.</summary>
/// <param name="Face">The face.</param>
/// <param name="Texture">The texture, <see cref="TextureArea.None"/> to take it away.</param>
/// <param name="IsFitted">Whether the face holds the corners as they are.</param>
internal sealed record FaceTexturePlan(LevelFace Face, TextureArea Texture, bool IsFitted);
