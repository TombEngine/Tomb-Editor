using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using TombLib.Extensions;

namespace TombEditor.Extensions;

/// <summary>
/// Reads what the wads and the sound catalogs of the open level hold. It can be used on any thread.
/// Only Tomb Editor implements it, and a later version can add members.
/// </summary>
/// <remarks>
/// <see cref="IOpenLevel.Changed"/> also tells of other wads and other sounds. The names of all slots of an engine, whether a wad has them or not, are in <see cref="IEngineCatalog.GetSlots"/>.
/// </remarks>
/// <example>
/// The moveables that the level places and no wad has:
/// <code>
/// LevelContent? level = await openLevel.ReadAsync(cancellationToken);
/// LevelWads? wads = await levelWads.ReadAsync(cancellationToken);
/// HashSet&lt;WadSlot> known = [.. wads?.Objects.Select(item => item.Slot) ?? []];
/// LevelObject[] missing = [.. level?.Objects.Where(item => item.Slot is { } slot &amp;&amp; !known.Contains(slot)) ?? []];
/// </code>
/// </example>
public interface ILevelWads
{
    /// <summary>Lists the objects and the sounds, without the models (<see cref="ReadModelAsync"/>).</summary>
    /// <param name="cancellationToken">Cancels a read that waits for the UI thread.</param>
    /// <returns>The list, or <see langword="null"/> when no level is open.</returns>
    /// <exception cref="OperationCanceledException">The read was canceled, or the editor has ended.</exception>
    Task<LevelWads?> ReadAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Reads what one object looks like. The editor stays usable meanwhile. Read only the objects that are needed: the pictures of a wad take a lot of memory.
    /// </summary>
    /// <param name="slot">The slot.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The model, or <see langword="null"/> when no wad of the open level has the slot.</returns>
    /// <exception cref="OperationCanceledException">The read was canceled, or the editor has ended.</exception>
    Task<WadModel?> ReadModelAsync(WadSlot slot, CancellationToken cancellationToken = default);
}

/// <summary>
/// What the wads and the sound catalogs of a level hold.
/// </summary>
public sealed record LevelWads
{
    /// <summary>Gets the objects: the moveables, then the static meshes, then the sprite sequences, each by their numbers. When several wads have a slot, the first wad of the level counts, as in the game.</summary>
    public required IReadOnlyList<LevelWadObject> Objects { get; init; }

    /// <summary>Gets the sounds by their numbers.</summary>
    public required IReadOnlyList<LevelSound> Sounds { get; init; }
}

/// <summary>
/// An object of a wad of a level. A count that the kind of the object does not have is 0.
/// </summary>
/// <param name="Slot">The slot.</param>
/// <param name="Name">The name of the slot in the engine of the level, such as <c>LARA</c>. Two slots can have the same name.</param>
/// <param name="File">The full path of the wad.</param>
public sealed record LevelWadObject(WadSlot Slot, string Name, string File)
{
    /// <summary>Gets the number of meshes. A moveable has one for each bone.</summary>
    public int MeshCount { get; init; }

    /// <summary>Gets the number of triangles and quads of all meshes.</summary>
    public int PolygonCount { get; init; }

    /// <summary>Gets the number of pictures of a sprite sequence.</summary>
    public int SpriteCount { get; init; }

    /// <summary>Gets the animations of a moveable. The place in the list is the number of the animation.</summary>
    public IReadOnlyList<WadAnimationInfo> Animations { get; init; } = [];

    /// <summary>Gets the Lua properties that an object of the slot can have (<see cref="ObjectChange.LuaProperties"/>).</summary>
    public IReadOnlyList<LuaPropertyInfo> LuaProperties { get; init; } = [];
}

/// <summary>
/// An animation of a moveable.
/// </summary>
/// <param name="Name">The name that the wad gives it.</param>
/// <param name="FrameCount">The number of frames that the game plays, 30 in a second.</param>
/// <param name="State">The number of the state that the object is in meanwhile.</param>
public sealed record WadAnimationInfo(string Name, int FrameCount, int State);

/// <summary>
/// A Lua property that the objects of a slot can have.
/// </summary>
/// <param name="Name">The name that the scripts use.</param>
/// <param name="Title">The name for people.</param>
/// <param name="Type">The type: <c>Bool</c>, <c>Int</c>, <c>Float</c>, <c>String</c>, <c>Vec2</c>, <c>Vec3</c>, <c>Rotation</c>, <c>Color</c>, <c>Time</c> or <c>Enum</c>, whose values are the places in <see cref="Choices"/>.</param>
/// <param name="Default">The value of an object that has none of its own, as Lua writes it.</param>
public sealed record LuaPropertyInfo(string Name, string Title, string Type, string Default)
{
    /// <summary>Gets the names of the values of an <c>Enum</c>.</summary>
    public IReadOnlyList<string> Choices { get; init; } = [];
}

/// <summary>
/// A sound of the catalogs of a level.
/// </summary>
/// <param name="Number">The number, by which a sound source plays it.</param>
/// <param name="Name">The name.</param>
public sealed record LevelSound(int Number, string Name)
{
    /// <summary>Gets whether the user has chosen it for the level. The compiled level has only those.</summary>
    public bool IsIncluded { get; init; }

    /// <summary>Gets the number of its samples. The game plays one of them.</summary>
    public int SampleCount { get; init; }
}
