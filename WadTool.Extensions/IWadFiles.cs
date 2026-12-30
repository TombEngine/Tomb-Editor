using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using TombLib.Extensions;

namespace WadTool.Extensions;

/// <summary>
/// Opens, saves and closes the wads of the main window by their paths, without a file window. It can be used on any thread.
/// Only WadTool implements it, and a later version can add members.
/// </summary>
/// <remarks>
/// <para>
/// It does what the menu File does. Before the destination wad is replaced or closed, WadTool asks the user about unsaved changes as always, so work on many wads saves each one before it opens the next.
/// An older wad can ask for files that it misses while it opens.
/// </para>
/// <para>
/// Nothing of this can be undone, and a wad that is opened starts without undo steps. What went wrong is in the outcome: show <see cref="Outcome.Reason"/> to the user.
/// </para>
/// </remarks>
/// <example>
/// Saves every wad of a folder of older games in the format of today:
/// <code>
/// foreach (string file in Directory.GetFiles(folder, "*.wad"))
/// {
///     WadFileOutcome outcome = await files.OpenAsync(WadPlace.Destination, file);
///
///     if (outcome.Kind != OutcomeKind.Refused)
///         outcome = await files.SaveAsync(Path.ChangeExtension(file, "wad2"));
///
///     if (outcome.Kind == OutcomeKind.Refused)
///         problems.Add($"{file}: {outcome.Reason}");
/// }
/// </code>
/// </example>
public interface IWadFiles
{
    /// <summary>
    /// Opens a wad in a place. The one that is open there is closed.
    /// </summary>
    /// <param name="place">The place.</param>
    /// <param name="file">The full path of a wad2, of a wad of an older game or of a compiled level.</param>
    /// <param name="cancellationToken">Cancels a call that has not begun yet.</param>
    /// <returns>What became of it. <see cref="RefusalKind.Declined"/> means that the user kept the wad that was open or answered no to a question, and <see cref="RefusalKind.Failed"/> that the file could not be read.</returns>
    /// <exception cref="ArgumentException">The path is not a full path.</exception>
    /// <exception cref="OperationCanceledException">The call was canceled, or WadTool has ended.</exception>
    /// <remarks>When the file could not be read whole, the wad is open and <see cref="OpenWad.HasLostData"/> tells it.</remarks>
    Task<WadFileOutcome> OpenAsync(WadPlace place, string file, CancellationToken cancellationToken = default);

    /// <summary>
    /// Makes a new empty destination wad. The one that is open is closed.
    /// </summary>
    /// <param name="engine">The name of the engine (<see cref="EngineInfo.Name"/>): <c>TR1</c> to <c>TR5</c> or <c>TombEngine</c>.</param>
    /// <param name="cancellationToken">Cancels a call that has not begun yet.</param>
    /// <returns>What became of it. <see cref="RefusalKind.Declined"/> means that the user kept the wad that was open.</returns>
    /// <exception cref="ArgumentException">WadTool makes no wads for such an engine.</exception>
    /// <exception cref="OperationCanceledException">The call was canceled, or WadTool has ended.</exception>
    Task<WadFileOutcome> CreateAsync(string engine, CancellationToken cancellationToken = default);

    /// <summary>
    /// Saves the destination wad.
    /// </summary>
    /// <param name="file">The full path of a wad2 to save it as, which is replaced when it exists, or <see langword="null"/> for the file that the wad has.</param>
    /// <param name="expectedRevision">The revision that the wad must have (<see cref="IOpenWads.GetRevision"/>), or <see langword="null"/>. It keeps an extension from saving another wad that the user opened meanwhile.</param>
    /// <param name="cancellationToken">Cancels a call that has not begun yet.</param>
    /// <returns>
    /// What became of it. It is <see cref="OutcomeKind.Unchanged"/> when no other file was given and the wad has nothing to save. <see cref="RefusalKind.Declined"/> means that another program has written to
    /// the file of the wad and the user did not want to replace that, and <see cref="RefusalKind.NotPossible"/> that the wad has no file yet and none was given.
    /// </returns>
    /// <exception cref="ArgumentException">The path is not a full path that ends with <c>.wad2</c>.</exception>
    /// <exception cref="OperationCanceledException">The call was canceled, or WadTool has ended.</exception>
    Task<WadFileOutcome> SaveAsync(string? file = null, long? expectedRevision = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// Converts the destination wad to one for TombEngine, saves that and opens it instead. The file of the older wad stays as it is.
    /// </summary>
    /// <param name="file">The full path of a wad2 to save it as, which is replaced when it exists. It cannot be the file of the older wad.</param>
    /// <param name="acceptsLosses">Whether to convert the wad also when the new one cannot hold all of it.</param>
    /// <param name="expectedRevision">The revision that the wad must have, or <see langword="null"/>.</param>
    /// <param name="cancellationToken">Cancels a call that has not begun yet.</param>
    /// <returns>
    /// What became of it, with <see cref="WadFileOutcome.Losses"/>. <see cref="RefusalKind.NotPossible"/> means that something would be lost and that was not accepted, that the wad is one for TombEngine
    /// already, or that <paramref name="file"/> leads to the file of the older wad, and <see cref="RefusalKind.Declined"/> that the user kept the wad with its unsaved changes.
    /// </returns>
    /// <exception cref="ArgumentException">The path is not a full path that ends with <c>.wad2</c>.</exception>
    /// <exception cref="OperationCanceledException">The call was canceled, or WadTool has ended.</exception>
    /// <remarks>Each object gets the slot that belongs to it in TombEngine, and Lara is replaced by the one that comes with WadTool. <see cref="CopyObjects"/> converts single objects.</remarks>
    Task<WadFileOutcome> ConvertToTombEngineAsync(string file, bool acceptsLosses = false, long? expectedRevision = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// Closes the wad in a place.
    /// </summary>
    /// <param name="place">The place.</param>
    /// <param name="expectedRevision">The revision that the wad must have, or <see langword="null"/>.</param>
    /// <param name="cancellationToken">Cancels a call that has not begun yet.</param>
    /// <returns>What became of it. It is <see cref="OutcomeKind.Unchanged"/> when none is open there. <see cref="RefusalKind.Declined"/> means that the user kept the wad.</returns>
    /// <exception cref="OperationCanceledException">The call was canceled, or WadTool has ended.</exception>
    Task<WadFileOutcome> CloseAsync(WadPlace place, long? expectedRevision = null, CancellationToken cancellationToken = default);
}

/// <summary>
/// What became of a work with the file of a wad or of the reference level.
/// </summary>
/// <param name="Kind">How it ended.</param>
public sealed record WadFileOutcome(OutcomeKind Kind) : Outcome(Kind)
{
    /// <summary>Gets what a conversion has lost, or would lose if it was accepted, or <see langword="null"/> when that is nothing.</summary>
    public ConversionLosses? Losses { get; init; }
}

/// <summary>
/// What a wad for TombEngine cannot hold of an older one (<see cref="IWadFiles.ConvertToTombEngineAsync"/>).
/// </summary>
public sealed record ConversionLosses
{
    /// <summary>Gets the slots of the older wad for which TombEngine has none.</summary>
    public required IReadOnlyList<WadSlot> WithoutSlot { get; init; }

    /// <summary>Gets the slots of the older wad whose object is gone because another one takes the same slot in TombEngine.</summary>
    public required IReadOnlyList<WadSlot> Overwritten { get; init; }

    /// <summary>Gets the number of animated textures.</summary>
    public required int AnimatedTextures { get; init; }

    /// <summary>Gets whether the older wad has notes, which are lost too.</summary>
    public required bool Notes { get; init; }
}
