using System.Threading;
using System.Threading.Tasks;

namespace SoundTool.Extensions;

/// <summary>
/// Changes the sounds of the open catalog. It can be used on any thread; the user interface waits while an edit is applied.
/// Only SoundTool implements it, and a later version can add members.
/// </summary>
/// <remarks>
/// <para>
/// An edit is one step in the undo list and gives the catalog that the same work by hand would give. It is not saved: that is up to the user, or to the command <c>file.save</c>
/// (<see cref="TombLib.Extensions.IProgramCommands"/>).
/// </para>
/// <para>
/// The edits of one run of a command are one step together, with the title of the command, as long as nothing else comes between them. After a step of the user, an undo, a redo or a save, the
/// next edit of the run starts another step with the same title.
/// </para>
/// <para>
/// All changes of an edit are checked before the first one is made. When one of them is not possible, the catalog stays as it is and the outcome tells why. No window asks or tells the user anything.
/// </para>
/// </remarks>
public interface ISoundEdits
{
    /// <summary>
    /// Applies an edit to the catalog, completely or not at all.
    /// </summary>
    /// <param name="edit">The edit.</param>
    /// <param name="cancellationToken">Cancels an edit that waits for the UI thread. One that has begun is applied.</param>
    /// <returns>What became of the edit. It is refused while a window is open over the main window.</returns>
    /// <exception cref="System.ArgumentException">The edit has no title.</exception>
    /// <exception cref="System.OperationCanceledException">The edit was canceled before it began.</exception>
    Task<SoundEditOutcome> ApplyAsync(SoundEdit edit, CancellationToken cancellationToken = default);
}
