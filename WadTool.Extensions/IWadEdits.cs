using System.Threading;
using System.Threading.Tasks;

namespace WadTool.Extensions;

/// <summary>
/// Changes the destination wad. It can be used on any thread; the user interface waits while an edit is applied.
/// Only WadTool implements it, and a later version can add members.
/// </summary>
/// <remarks>
/// <para>
/// An edit is one step in the undo list and gives the wad that the same work by hand would give. The wad is not saved: that is up to the user, or to a command of WadTool
/// (<see cref="TombLib.Extensions.IProgramCommands"/>).
/// </para>
/// <para>
/// The edits of one run of a command are one step together, with the title of the command, as long as nothing else comes between them. While the command waits, the user can go on working:
/// after a step of the user, an undo, a redo or a save, the next edit of the run starts another step with the same title. A run that changes nothing leaves no step.
/// </para>
/// <para>
/// When one of the changes is not possible, the wad stays as it is and the outcome tells why. No window asks or tells the user anything.
/// </para>
/// </remarks>
public interface IWadEdits
{
    /// <summary>
    /// Applies an edit to the destination wad, completely or not at all.
    /// </summary>
    /// <param name="edit">The edit.</param>
    /// <param name="cancellationToken">Cancels an edit that waits for the UI thread. One that has begun is applied.</param>
    /// <returns>What became of the edit. It is refused while no destination wad is open or a window is open over the main window.</returns>
    /// <exception cref="System.ArgumentException">The edit has no title.</exception>
    /// <exception cref="System.OperationCanceledException">The edit was canceled before it began.</exception>
    Task<WadEditOutcome> ApplyAsync(WadEdit edit, CancellationToken cancellationToken = default);
}
