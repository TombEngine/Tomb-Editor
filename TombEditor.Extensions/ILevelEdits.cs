using System.Threading;
using System.Threading.Tasks;

namespace TombEditor.Extensions;

/// <summary>
/// Changes the open level. It can be used on any thread; the user interface waits while an edit is applied.
/// </summary>
/// <remarks>
/// <para>
/// An edit is one step in the undo list and gives the level that the same work by hand would give. In a command of the extension its edits join the step of that command.
/// </para>
/// <para>
/// All changes of an edit are checked before the first one is made. When one of them is not possible, the level stays as it is and the outcome tells why. No window asks or tells the user anything.
/// </para>
/// </remarks>
public interface ILevelEdits
{
    /// <summary>
    /// Applies an edit to the level, completely or not at all.
    /// </summary>
    /// <param name="edit">The edit.</param>
    /// <param name="cancellationToken">Cancels an edit that waits for the UI thread. One that has begun is applied.</param>
    /// <returns>
    /// What became of the edit. It is refused while no level is open, a window is open over the main window, such as the one of a running build, the user drags something in the level, or undo is blocked.
    /// </returns>
    /// <exception cref="System.ArgumentException">The edit has no title.</exception>
    /// <exception cref="System.OperationCanceledException">The edit was canceled before it began.</exception>
    Task<LevelEditOutcome> ApplyAsync(LevelEdit edit, CancellationToken cancellationToken = default);
}
