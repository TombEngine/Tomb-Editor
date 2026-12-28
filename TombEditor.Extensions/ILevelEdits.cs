using System.Threading;
using System.Threading.Tasks;

namespace TombEditor.Extensions;

/// <summary>
/// Changes the open level. It can be used on any thread; the user interface waits while an edit is applied.
/// Only Tomb Editor implements it, and a later version can add members.
/// </summary>
/// <remarks>
/// <para>
/// An edit is one step in the undo list, which the user can undo at once, and gives the level that the same work by hand would give.
/// </para>
/// <para>
/// The edits of one run of a command are one step together, with the title of the command, as long as nothing else comes between them. While the command waits, the user can go on working:
/// after a step of the user, an undo, a redo or a save, the next edit of the run starts another step with the same title. A run that changes nothing leaves no step.
/// </para>
/// <para>
/// The edits of one stroke of a tool are one step as well, with the title of the tool. <see cref="LevelTool"/> tells what ends the step and what takes it back.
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
    /// What became of the edit. It is refused while no level is open, a window is open over the main window, such as the one of a running build, the user drags something in the level, or undo is blocked,
    /// and always in the work before a build (<see cref="ILevelBuilds.AddStep"/>).
    /// </returns>
    /// <exception cref="System.ArgumentException">The edit has no title.</exception>
    /// <exception cref="System.OperationCanceledException">The edit was canceled before it began.</exception>
    Task<LevelEditOutcome> ApplyAsync(LevelEdit edit, CancellationToken cancellationToken = default);
}
