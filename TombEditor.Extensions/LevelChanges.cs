using System;
using System.Collections.Generic;

namespace TombEditor.Extensions;

/// <summary>
/// What may have changed in the open level since a revision (<see cref="IOpenLevel.GetChangesSinceAsync"/>). What is not named here is as it was. What is named can also be as it was, for example after an undo or in a room next to one that changed.
/// <see cref="LevelContent.HasUnsavedChanges"/> does not count.
/// </summary>
public sealed record LevelChanges
{
    /// <summary>Gets the revision that the changes lead to, to ask from there the next time.</summary>
    public required long Revision { get; init; }

    /// <summary>Gets the parts of the level that changed.</summary>
    public required LevelParts Parts { get; init; }

    /// <summary>Gets the rooms that changed, came or went. A room counts for its settings, textures and sectors with the added faces, triggers and portals on them, not for the other objects in it.</summary>
    public required IReadOnlySet<RoomId> Rooms { get; init; }

    /// <summary>Gets the objects that changed, came or went, also those that came or went with a room or were moved by it. <see cref="LevelObject.Description"/> does not count, because it has names from elsewhere.</summary>
    public required IReadOnlySet<ObjectId> Objects { get; init; }
}

/// <summary>
/// Parts of a level. A later version can add some.
/// </summary>
[Flags]
public enum LevelParts
{
    /// <summary>Nothing.</summary>
    None = 0,

    /// <summary>Rooms came or went, or have other numbers, here or in the compiled level (<see cref="LevelContent.CompiledRooms"/>).</summary>
    RoomList = 1,

    /// <summary>The heights and the floors, ceilings and walls of sectors, the faces that extensions added, and with them the size of a room and the textures of the faces that came or went.</summary>
    RoomGeometry = 2,

    /// <summary>The flags of sectors, such as monkey swings and climbable walls.</summary>
    SectorFlags = 4,

    /// <summary>The textures on the faces.</summary>
    FaceTextures = 8,

    /// <summary>The names, places and settings of rooms.</summary>
    RoomSettings = 16,

    /// <summary>Objects, triggers and portals.</summary>
    Objects = 32,

    /// <summary>The wads, textures, models and other files that the level uses, or what is in them, with the bumps and the sounds of the textures.</summary>
    Files = 64,

    /// <summary>The animated textures.</summary>
    AnimatedTextures = 128,

    /// <summary>The event sets.</summary>
    EventSets = 256,

    /// <summary>The settings of the level, the engine among them, or something that has no part of its own, such as the data that extensions keep in the level (<see cref="IOwnLevelData"/>).</summary>
    Settings = 512
}
