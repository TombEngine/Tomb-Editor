using System.Collections.Generic;

namespace TombEditor.Extensions;

/// <summary>
/// What a level holds at the moment it was read. It does not follow later changes.
/// </summary>
public sealed record LevelContent
{
    /// <summary>Gets the full path of the level file, or <see langword="null"/> when the level was never saved, such as a new or an imported one.</summary>
    public string? FileName { get; init; }

    /// <summary>Gets the name of the engine that the level is for, such as <c>TR4</c> or <c>TombEngine</c>.</summary>
    public required string Engine { get; init; }

    /// <summary>Gets whether the level has changes that were not saved.</summary>
    public bool HasUnsavedChanges { get; init; }

    /// <summary>Gets the revision that was read, to compare with <see cref="IOpenLevel.Revision"/>.</summary>
    public long Revision { get; init; }

    /// <summary>Gets what the editor found when it read the level from its file or imported it, or <see langword="null"/> for a new level.</summary>
    public LevelLoadReport? LoadReport { get; init; }

    /// <summary>Gets the settings of the level.</summary>
    public LevelSetup Setup { get; init; } = new();

    /// <summary>Gets the rooms, in the order of their numbers.</summary>
    public required IReadOnlyList<LevelRoom> Rooms { get; init; }

    /// <summary>
    /// Gets the rooms in the order in which a build writes them now. The place of a room in this list, counted from 0, is the number that the room has in the compiled level, in the game and in its logs. It differs from
    /// <see cref="LevelRoom.Number"/> as soon as a number before it is free, or when the build puts the rooms with portals in floors and ceilings first.
    /// </summary>
    public IReadOnlyList<RoomId> CompiledRooms { get; init; } = [];

    /// <summary>Gets the objects of all rooms, triggers and portals among them.</summary>
    public required IReadOnlyList<LevelObject> Objects { get; init; }

    /// <summary>Gets the files that the level uses.</summary>
    public required IReadOnlyList<LevelFile> Files { get; init; }

    /// <summary>Gets the animated textures.</summary>
    public IReadOnlyList<AnimatedTexture> AnimatedTextures { get; init; } = [];
}

