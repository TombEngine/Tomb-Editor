using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using TombLib.Extensions;

namespace WadTool.Extensions;

/// <summary>
/// The reference level: a project of Tomb Editor whose sounds the editors of WadTool play and name. WadTool only reads it. It can be used on any thread.
/// Only WadTool implements it, and a later version can add members.
/// </summary>
/// <example>
/// The objects that the level uses and the destination wad does not have:
/// <code>
/// ReferenceLevel? level = await reference.ReadAsync();
/// OpenWad? wad = await wads.ReadAsync(WadPlace.Destination);
/// HashSet&lt;WadSlot&gt; known = [.. wad?.Objects.Select(item =&gt; item.Slot) ?? []];
/// WadSlot[] missing = [.. level?.Objects.Select(item =&gt; item.Slot).Where(slot =&gt; !known.Contains(slot)) ?? []];
/// </code>
/// </example>
public interface IReferenceLevel
{
    /// <summary>Raised on the UI thread after another level was loaded, or the level was unloaded.</summary>
    event Func<ReferenceLevelNotice, Task> Changed;

    /// <summary>
    /// Reads what the reference level uses.
    /// </summary>
    /// <param name="cancellationToken">Cancels a read that waits for the UI thread.</param>
    /// <returns>A copy, or <see langword="null"/> when no reference level is loaded.</returns>
    /// <exception cref="OperationCanceledException">The read was canceled, or WadTool has ended.</exception>
    Task<ReferenceLevel?> ReadAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Loads a project as the reference level, which WadTool loads again at its next start.
    /// </summary>
    /// <param name="file">The full path of the project.</param>
    /// <param name="cancellationToken">Cancels a call that has not begun yet.</param>
    /// <returns>What became of it. After <see cref="RefusalKind.Failed"/> the level that was loaded before still is.</returns>
    /// <exception cref="ArgumentException">The path is not a full path.</exception>
    /// <exception cref="OperationCanceledException">The call was canceled, or WadTool has ended.</exception>
    Task<WadFileOutcome> LoadAsync(string file, CancellationToken cancellationToken = default);

    /// <summary>
    /// Unloads the reference level, so the next start of WadTool loads none.
    /// </summary>
    /// <param name="cancellationToken">Cancels a call that has not begun yet.</param>
    /// <returns>What became of it. It is <see cref="OutcomeKind.Unchanged"/> when none is loaded.</returns>
    /// <exception cref="OperationCanceledException">The call was canceled, or WadTool has ended.</exception>
    Task<WadFileOutcome> UnloadAsync(CancellationToken cancellationToken = default);
}

/// <summary>
/// Tells that another reference level is loaded, or none any more.
/// </summary>
public sealed record ReferenceLevelNotice;

/// <summary>
/// What the reference level uses.
/// </summary>
public sealed record ReferenceLevel
{
    /// <summary>Gets the full path of the project.</summary>
    public required string FileName { get; init; }

    /// <summary>Gets the name of the engine that the level is for (<see cref="EngineInfo.Name"/>).</summary>
    public required string Engine { get; init; }

    /// <summary>Gets the slots of the moveables, the statics and the sprites that the rooms of the level hold, by kind and number.</summary>
    public required IReadOnlyList<ReferenceObject> Objects { get; init; }

    /// <summary>Gets the sounds of the catalogs of the level, by their numbers.</summary>
    public required IReadOnlyList<ReferenceSound> Sounds { get; init; }
}

/// <summary>
/// A slot that the reference level uses.
/// </summary>
/// <param name="Slot">The slot.</param>
/// <param name="Count">The number of objects of the slot in the rooms of the level, the flipped rooms among them.</param>
public sealed record ReferenceObject(WadSlot Slot, int Count);

/// <summary>
/// A sound of the catalogs of the reference level.
/// </summary>
/// <param name="Number">The number, by which an animation or a static that shatters plays it.</param>
/// <param name="Name">The name.</param>
public sealed record ReferenceSound(int Number, string Name)
{
    /// <summary>Gets whether the level has chosen it. The compiled level has only those.</summary>
    public bool IsIncluded { get; init; }

    /// <summary>Gets the number of its samples. The game plays one of them.</summary>
    public int SampleCount { get; init; }
}
