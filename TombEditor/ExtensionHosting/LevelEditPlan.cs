#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using TombEditor.Extensions;
using TombLib;
using TombLib.IO;
using TombLib.LevelData;
using TombLib.LevelData.AddedFaces;
using TombLib.Utils;

namespace TombEditor.ExtensionHosting;

/// <summary>
/// The changes of an edit that passed the checks, with the objects and the rooms that they are for.
/// </summary>
internal sealed class LevelEditPlan
{
    /// <summary>Gets the numbers that the extension made for the new rooms and objects.</summary>
    public IReadOnlyDictionary<object, long> NewNumbers { get; init; } = new Dictionary<object, long>();

    /// <summary>Gets the objects, the portals and the triggers to add, by the index of their change.</summary>
    public SortedDictionary<int, ObjectInstance> Added { get; } = [];

    /// <summary>Gets the rooms to add, by the index of their change.</summary>
    public SortedDictionary<int, Room> AddedRooms { get; } = [];

    /// <summary>Gets what happens to rooms and portals.</summary>
    public RoomEditPlan Structure { get; } = new();

    /// <summary>Gets the objects to delete.</summary>
    public List<ObjectInstance> Deletions { get; } = [];

    /// <summary>Gets the changes of objects.</summary>
    public List<ObjectChangePlan> Changes { get; } = [];

    /// <summary>Gets the objects to add.</summary>
    public List<ObjectAdditionPlan> Additions { get; } = [];

    /// <summary>Gets what happens to ghost blocks, but for the ones to delete.</summary>
    public GhostBlockEditPlan GhostBlocks { get; } = new();

    /// <summary>Gets what happens to triggers.</summary>
    public TriggerEditPlan Triggers { get; } = new();

    /// <summary>Gets the changes of rooms.</summary>
    public List<RoomChangePlan> Rooms { get; } = [];

    /// <summary>Gets the changes of sectors.</summary>
    public List<SectorChangePlan> Sectors { get; } = [];

    /// <summary>Gets the changes of added faces.</summary>
    public List<AddedFacesPlan> AddedFaces { get; } = [];

    /// <summary>Gets or sets what the extensions keep in the level after the edit, or <see langword="null"/> when that stays.</summary>
    public ExtensionParts? ExtensionParts { get; set; }

    /// <summary>Gets or sets the event sets that the level gets, or <see langword="null"/> when they stay.</summary>
    public EventSetsPlan? EventSets { get; set; }

    /// <summary>Gets or sets the settings that the level gets, or <see langword="null"/> when they stay. They are a copy that no other change of the edit sees.</summary>
    public LevelSettings? Settings { get; set; }

    /// <summary>Gets or sets the piece of a level to place, or <see langword="null"/>. An edit with one has no other change.</summary>
    public PiecePlan? Piece { get; set; }

    /// <summary>Gets or sets what turns, merges or splits rooms, or <see langword="null"/>. An edit with such a change has no other one.</summary>
    public RoomWorkPlan? RoomWork { get; set; }

    /// <summary>Gets what the user is told once the changes were made.</summary>
    public List<EditNotice> Notices { get; } = [];

    /// <summary>Gets the faces that turned out to be missing for their textures or for added faces, once the changes were made.</summary>
    public List<MissingFace> MissingFaces { get; } = [];

    /// <summary>Gets the objects that came with the copies of rooms, once the changes were made.</summary>
    public List<CopiedObject> Copied { get; } = [];

    /// <summary>Gets the objects, triggers and portals that went without a change of their own, once the changes were made.</summary>
    public List<ObjectId> AlsoDeleted { get; } = [];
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
/// <param name="IsLocked">Whether the room is locked, or <see langword="null"/> when that stays.</param>
/// <param name="FlipMap">The number of the flipmap of the room and its flip room, or <see langword="null"/> when it stays.</param>
/// <param name="Settings">The settings to write, or <see langword="null"/> when they stay.</param>
internal sealed record RoomChangePlan(Room Room, string? Name, List<string>? Tags, bool? IsLocked, short? FlipMap, RoomSettings? Settings)
{
    /// <summary>Gets a value indicating whether the room stays as it is.</summary>
    public bool IsEmpty => this is { Name: null, Tags: null, IsLocked: null, FlipMap: null, Settings: null };
}

/// <summary>A change of a sector.</summary>
/// <param name="Room">The room.</param>
/// <param name="Position">The place of the sector in the room.</param>
/// <param name="Shape">A sector with the kind, the heights and the flags that the sector gets, or <see langword="null"/> when they stay.</param>
/// <param name="Textures">The textures that faces of the sector get.</param>
internal sealed record SectorChangePlan(Room Room, VectorInt2 Position, Sector? Shape, IReadOnlyList<FaceTexturePlan> Textures);

/// <summary>A change of the added faces of a sector.</summary>
/// <param name="Room">The room.</param>
/// <param name="Position">The place of the sector in the room.</param>
/// <param name="Face">The face, as the extension names it.</param>
/// <param name="Extension">The id of the extension, whose groups alone change.</param>
/// <param name="Set">The name of the groups.</param>
/// <param name="Targets">The faces that the name means. A new group belongs to the only one.</param>
/// <param name="Group">The group that the sector gets, or <see langword="null"/> to remove those of the faces.</param>
internal sealed record AddedFacesPlan(Room Room, VectorInt2 Position, LevelFace Face, string Extension, string Set, IReadOnlyList<AddedFaceTarget> Targets, AddedFaceGroup? Group)
{
    /// <summary>Tells whether the change is for a group.</summary>
    /// <param name="group">The group.</param>
    /// <returns><see langword="true"/> when the extension added it to one of the faces under the name.</returns>
    public bool IsMeant(AddedFaceGroup group)
        => string.Equals(group.ExtensionId, Extension, StringComparison.OrdinalIgnoreCase) && group.Name == Set && Targets.Contains(group.Target);
}

/// <summary>A texture for a face.</summary>
/// <param name="Face">The face.</param>
/// <param name="Texture">The texture, <see cref="TextureArea.None"/> to take it away.</param>
/// <param name="IsFitted">Whether the face holds the corners as they are.</param>
internal sealed record FaceTexturePlan(LevelFace Face, TextureArea Texture, bool IsFitted);
