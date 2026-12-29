using System;
using System.Threading;
using System.Threading.Tasks;

namespace SoundTool.Extensions;

/// <summary>
/// Tells about the sound catalog that is open in SoundTool, and reads it. It can be used on any thread.
/// Only SoundTool implements it, and a later version can add members.
/// </summary>
/// <remarks>
/// The events are raised on the UI thread, shortly after what they tell (<see cref="TombLib.Extensions.IProgram"/> says how handlers work). Several changes in a row can be one notice, but typing a name still gives many of them: read the catalog when its content is
/// needed, not at each notice. <see cref="ISoundEdits"/> changes the sounds. A change of the file itself shows only when the user opens it again.
/// </remarks>
public interface IOpenCatalog
{
    /// <summary>Raised after a catalog was opened, also a new one.</summary>
    event Func<CatalogNotice, Task> Opened;

    /// <summary>Raised after the sounds changed, whatever changed them, undo and redo among it. Opening a catalog raises only <see cref="Opened"/>.</summary>
    event Func<CatalogNotice, Task> Changed;

    /// <summary>Raised after the catalog was saved.</summary>
    event Func<CatalogNotice, Task> Saved;

    /// <summary>Gets the full path of the XML file that the catalog is saved to, or <see langword="null"/> while it has none, such as a new catalog or one that was read from another kind of file.</summary>
    string? FileName { get; }

    /// <summary>Gets a number that grows with each change of the sounds and with each catalog that is opened. As long as it is the same as <see cref="SoundCatalog.Revision"/>, that content is up to date.</summary>
    long Revision { get; }

    /// <summary>
    /// Reads the open catalog as the user sees it, with the changes that are not saved yet.
    /// </summary>
    /// <remarks>
    /// A command that a key starts while the user types a number reads that number, which becomes a change of the user. A read outside of a command, such as after a notice, leaves the typing alone.
    /// </remarks>
    /// <param name="cancellationToken">Cancels a read that waits for the UI thread.</param>
    /// <returns>A copy of what the catalog holds then. It is empty when the user has not opened one.</returns>
    /// <exception cref="OperationCanceledException">The read was canceled, or SoundTool has ended.</exception>
    Task<SoundCatalog> ReadAsync(CancellationToken cancellationToken = default);
}

/// <summary>
/// Tells that something happened to the open catalog.
/// </summary>
/// <param name="Revision">The revision of the catalog now (<see cref="IOpenCatalog.Revision"/>).</param>
public sealed record CatalogNotice(long Revision)
{
    /// <summary>
    /// Gets whether edits of the extension that hears this made all of the change (<see cref="ISoundEdits"/>). An extension that edits the catalog when it changes leaves out such a notice, or it would answer
    /// itself for ever. It is <see langword="false"/> when the user or another extension changed something too, and for a catalog that was opened or saved.
    /// </summary>
    public bool IsOwn { get; init; }
}
