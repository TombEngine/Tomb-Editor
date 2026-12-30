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
/// The chosen sounds with samples that the level does not find:
/// <code>
/// int[] chosen = [.. wads?.Sounds.Where(sound => sound.IsIncluded).Select(sound => sound.Number) ?? []];
/// LevelSample[] lost = [.. (await levelWads.FindSamplesAsync(chosen, cancellationToken))?.Where(sample => sample.File is null) ?? []];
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

    /// <summary>
    /// Looks for the samples of sounds in the folders for samples of the level and in the folders below them. The editor stays usable meanwhile. TR2 and TR3 levels take their samples from <c>MAIN.SFX</c>, so theirs have no files.
    /// </summary>
    /// <param name="sounds">The numbers of the sounds, or <see langword="null"/> for all of <see cref="LevelWads.Sounds"/>. One that no catalog has is left out.</param>
    /// <param name="cancellationToken">Cancels the search.</param>
    /// <returns>The samples by the numbers of their sounds, or <see langword="null"/> when no level is open.</returns>
    /// <exception cref="OperationCanceledException">The search was canceled, or the editor has ended.</exception>
    Task<IReadOnlyList<LevelSample>?> FindSamplesAsync(IReadOnlyCollection<int>? sounds = null, CancellationToken cancellationToken = default);
}

/// <summary>
/// What the wads and the sound catalogs of a level hold.
/// </summary>
public sealed record LevelWads
{
    /// <summary>Gets the objects: the moveables, then the static meshes, then the sprite sequences, each by their numbers. When several wads have a slot, the first wad of the level counts, as in the game.</summary>
    public required IReadOnlyList<LevelWadObject> Objects { get; init; }

    /// <summary>
    /// Gets the sounds by their numbers. When several catalogs have a sound, the first catalog of the level counts. One that the user has chosen and that no catalog has is also here, with the name that the engine gives it
    /// and without a <see cref="LevelSound.Catalog"/>.
    /// </summary>
    public required IReadOnlyList<LevelSound> Sounds { get; init; }
}

/// <summary>
/// An object of a wad of a level. A count that the kind of the object does not have is 0.
/// </summary>
/// <param name="Slot">The slot.</param>
/// <param name="Name">The name of the slot in the engine of the level, such as <c>LARA</c>. Two slots can have the same name.</param>
/// <param name="File">The full path of the wad whose object counts, the first one of <see cref="Files"/>.</param>
public sealed record LevelWadObject(WadSlot Slot, string Name, string File)
{
    /// <summary>Gets the full paths of all wads of the level that have the slot, in their order. The level does not use the objects of those after the first one.</summary>
    public IReadOnlyList<string> Files { get; init; } = [File];

    /// <summary>
    /// Gets what the object is for, by the catalogs of the engine: for a moveable, for example <c>Enemy</c>, <c>Trap</c>, <c>KeyItem</c>, <c>Door</c> or <c>Other</c>; for a static mesh the category that the catalog gives it, if any.
    /// It is an empty text for none.
    /// </summary>
    public string Category { get; init; } = string.Empty;

    /// <summary>Gets whether a static mesh shatters in the game when it is shot.</summary>
    public bool Shatters { get; init; }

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
/// A sound of a level.
/// </summary>
/// <param name="Number">The number, by which a sound source plays it.</param>
/// <param name="Name">The name.</param>
public sealed record LevelSound(int Number, string Name)
{
    /// <summary>Gets whether the user has chosen it for the level. The compiled level has only those.</summary>
    public bool IsIncluded { get; init; }

    /// <summary>Gets the number of its samples. The game plays one of them. <see cref="ILevelWads.FindSamplesAsync"/> names them.</summary>
    public int SampleCount { get; init; }

    /// <summary>Gets the full path of the catalog that it comes from, or <see langword="null"/> when no catalog has it. Then all the numbers are 0.</summary>
    public string? Catalog { get; init; }

    /// <summary>Gets the volume in percent.</summary>
    public int Volume { get; init; }

    /// <summary>Gets how far it is heard, in sectors.</summary>
    public int RangeInSectors { get; init; }

    /// <summary>Gets how often it is played when something plays it, in percent.</summary>
    public int Chance { get; init; }
}

/// <summary>
/// A sample of a sound.
/// </summary>
/// <param name="Sound">The number of the sound.</param>
/// <param name="Name">The name of the file in the catalog.</param>
public sealed record LevelSample(int Sound, string Name)
{
    /// <summary>Gets the full path of the file that the level uses for it, or <see langword="null"/> when none of its folders has one.</summary>
    public string? File { get; init; }
}
