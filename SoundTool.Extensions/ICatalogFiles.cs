using System;
using System.Threading;
using System.Threading.Tasks;
using TombLib.Extensions;

namespace SoundTool.Extensions;

/// <summary>
/// Opens and saves the sound catalog of the main window by its path, without a file window. It can be used on any thread.
/// Only SoundTool implements it, and a later version can add members.
/// </summary>
/// <remarks>
/// <para>
/// It does what the menu File does. Before the catalog is replaced, SoundTool asks the user about unsaved changes as always, so work on many catalogs saves each one before it opens the next.
/// </para>
/// <para>
/// Nothing of this can be undone, and a catalog that is opened starts without undo steps. What went wrong is in the outcome: show <see cref="Outcome.Reason"/> to the user.
/// </para>
/// </remarks>
/// <example>
/// Turns every text catalog of a folder into one of today:
/// <code>
/// foreach (string file in Directory.GetFiles(folder, "*.txt"))
/// {
///     SoundFileOutcome outcome = await files.OpenAsync(file);
///
///     if (outcome.Kind != OutcomeKind.Refused)
///         outcome = await files.SaveAsync(Path.ChangeExtension(file, "xml"));
///
///     if (outcome.Kind == OutcomeKind.Refused)
///         problems.Add($"{file}: {outcome.Reason}");
/// }
/// </code>
/// </example>
public interface ICatalogFiles
{
    /// <summary>
    /// Opens a catalog. The one that is open is closed.
    /// </summary>
    /// <param name="file">The full path of an XML catalog, of a text catalog of an older editor (<c>.txt</c>) or of a compiled sound file (<c>.sfx</c>) that has its sample list (<c>.sam</c>) beside it.</param>
    /// <param name="cancellationToken">Cancels a call that has not begun yet.</param>
    /// <returns>What became of it. <see cref="RefusalKind.Declined"/> means that the user kept the catalog that was open, and <see cref="RefusalKind.Failed"/> that the file could not be read, which also leaves it open.</returns>
    /// <exception cref="ArgumentException">The path is not a full path.</exception>
    /// <exception cref="OperationCanceledException">The call was canceled, or SoundTool has ended.</exception>
    Task<SoundFileOutcome> OpenAsync(string file, CancellationToken cancellationToken = default);

    /// <summary>
    /// Begins a new empty catalog. The one that is open is closed, so this also closes a catalog.
    /// </summary>
    /// <param name="cancellationToken">Cancels a call that has not begun yet.</param>
    /// <returns>What became of it. <see cref="RefusalKind.Declined"/> means that the user kept the catalog that was open.</returns>
    /// <exception cref="OperationCanceledException">The call was canceled, or SoundTool has ended.</exception>
    Task<SoundFileOutcome> CreateAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Saves the catalog.
    /// </summary>
    /// <param name="file">The full path of an XML file to save it as, which is replaced when it exists, or <see langword="null"/> for the file that the catalog has (<see cref="IOpenCatalog.FileName"/>).</param>
    /// <param name="expectedRevision">The revision that the catalog must have (<see cref="IOpenCatalog.Revision"/>), or <see langword="null"/>. It keeps an extension from saving another catalog that the user opened meanwhile.</param>
    /// <param name="cancellationToken">Cancels a call that has not begun yet.</param>
    /// <returns>What became of it. It is <see cref="OutcomeKind.Unchanged"/> when no other file was given and the catalog has nothing to save. <see cref="RefusalKind.NotPossible"/> means that the catalog has no file yet and none was given.</returns>
    /// <exception cref="ArgumentException">The path is not a full path that ends with <c>.xml</c>.</exception>
    /// <exception cref="OperationCanceledException">The call was canceled, or SoundTool has ended.</exception>
    Task<SoundFileOutcome> SaveAsync(string? file = null, long? expectedRevision = null, CancellationToken cancellationToken = default);
}

/// <summary>
/// What became of a work with the file of a catalog or of the reference project.
/// </summary>
/// <param name="Kind">How it ended.</param>
public sealed record SoundFileOutcome(OutcomeKind Kind) : Outcome(Kind);
