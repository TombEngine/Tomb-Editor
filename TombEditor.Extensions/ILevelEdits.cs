using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using TombLib.Extensions;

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
/// The step is one of the extension that has the command, also what an object that another extension shares changes in the run.
/// A command of Tomb Editor that the run runs (<see cref="IProgramCommands"/>) is a part of the step as well. Outside of a run it leaves a step under its own title, which is also one of the extension.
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

    /// <summary>
    /// Tells what would become of an edit now, without changing anything.
    /// </summary>
    /// <param name="edit">The edit.</param>
    /// <param name="cancellationToken">Cancels a check that waits for the UI thread.</param>
    /// <returns>
    /// The kind of the outcome, and the refusal with its reason, that <see cref="ApplyAsync"/> would give. The lists of what an edit adds, copies,
    /// deletes or does not find are known only once it is made, so they are empty.
    /// </returns>
    /// <exception cref="ArgumentException">The edit has no title.</exception>
    /// <exception cref="OperationCanceledException">The check was canceled before it began.</exception>
    Task<LevelEditOutcome> CheckAsync(LevelEdit edit, CancellationToken cancellationToken = default);

    /// <summary>
    /// Runs work whose edits are one step in the undo list together, as the edits of a command are.
    /// </summary>
    /// <param name="title">The title of the step.</param>
    /// <param name="work">The work. It can wait for something, and the user can go on meanwhile.</param>
    /// <returns>A task that ends as the work does.</returns>
    /// <remarks>
    /// <para>
    /// Nothing is held back: the level has each edit at once. After a step of the user, an undo, a redo or a save, the next edit starts another step with the same title. When the work fails, the
    /// edits that it has made stay as a step, and <see cref="UndoOwnAsync"/> can take that back.
    /// </para>
    /// <para>
    /// The group belongs to the level that is open when it begins. When another one is open later, its edits are refused with <see cref="RefusalKind.NothingOpen"/>.
    /// </para>
    /// <para>
    /// Inside a command, a stroke of a tool or another group, the work belongs to that and to its step. The commands of Tomb Editor that the work runs are a part of the step too, and only in a stroke a step of their own.
    /// </para>
    /// </remarks>
    /// <example>
    /// <code>
    /// await edits.RunGroupAsync("Import the list", async () =&gt;
    /// {
    ///     foreach (LevelEdit edit in ReadEdits())
    ///         await edits.ApplyAsync(edit);
    /// });
    /// </code>
    /// Commands of the editor can be a part of it, here two that work on the selected rooms:
    /// <code>
    /// await edits.RunGroupAsync("Tidy up", async () =&gt;
    /// {
    ///     await commands.RunAsync("RemoveAddedFaces");
    ///     await commands.RunAsync("AverageFloor");
    /// });
    /// </code>
    /// </example>
    /// <exception cref="ArgumentException">There is no title.</exception>
    Task RunGroupAsync(string title, Func<Task> work);

    /// <summary>
    /// Reads the undo list, which tells the steps of the extension from all others.
    /// </summary>
    /// <param name="cancellationToken">Cancels a read that waits for the UI thread.</param>
    /// <returns>The steps that can be undone, newest first.</returns>
    /// <exception cref="OperationCanceledException">The read was canceled.</exception>
    Task<IReadOnlyList<UndoStep>> ReadUndoStepsAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Undoes the newest step when it is one of the extension (<see cref="UndoStep.IsOwn"/>). A step of the user, of Tomb Editor or of another extension is never undone by this. The user can redo the step.
    /// </summary>
    /// <param name="expectedRevision">The revision of the level at which the undo is meant, or <see langword="null"/> for any.</param>
    /// <param name="cancellationToken">Cancels an undo that waits for the UI thread.</param>
    /// <returns>What became of it. It is refused when the newest step is not one of the extension, and whenever an edit would be.</returns>
    /// <exception cref="OperationCanceledException">The undo was canceled before it began.</exception>
    Task<LevelEditOutcome> UndoOwnAsync(long? expectedRevision = null, CancellationToken cancellationToken = default);
}
