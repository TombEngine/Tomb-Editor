using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using TombLib.Extensions;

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
/// The step is one of the extension that has the command, also what an object that another extension shares changes in the run.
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

    /// <summary>
    /// Tells what would become of an edit now, without changing anything.
    /// </summary>
    /// <param name="edit">The edit.</param>
    /// <param name="cancellationToken">Cancels a check that waits for the UI thread.</param>
    /// <returns>
    /// The kind of the outcome, and the refusal with its reason, that <see cref="ApplyAsync"/> would give. A number that the user is still typing does not count yet.
    /// </returns>
    /// <exception cref="ArgumentException">The edit has no title.</exception>
    /// <exception cref="OperationCanceledException">The check was canceled before it began.</exception>
    Task<SoundEditOutcome> CheckAsync(SoundEdit edit, CancellationToken cancellationToken = default);

    /// <summary>
    /// Runs work whose edits are one step in the undo list together, as the edits of a command are.
    /// </summary>
    /// <param name="title">The title of the step.</param>
    /// <param name="work">The work. It can wait for something, and the user can go on meanwhile.</param>
    /// <returns>A task that ends as the work does.</returns>
    /// <remarks>
    /// <para>
    /// Nothing is held back: the catalog has each edit at once. After a step of the user, an undo, a redo or a save, the next edit starts another step with the same title. When the work fails, the
    /// edits that it has made stay as a step, and <see cref="UndoOwnAsync"/> can take that back.
    /// </para>
    /// <para>
    /// The group belongs to the catalog that is open when it begins. When another one is open later, its edits are refused with <see cref="RefusalKind.NothingOpen"/>.
    /// </para>
    /// <para>
    /// Inside a command or another group, the work belongs to that and to its step. A command of SoundTool that the work runs is a step of its own.
    /// </para>
    /// </remarks>
    /// <example>
    /// <code>
    /// await edits.RunGroupAsync("Import the list", async () =&gt;
    /// {
    ///     foreach (SoundEdit edit in ReadEdits())
    ///         await edits.ApplyAsync(edit);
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
    /// Undoes the newest step when it is one of the extension (<see cref="UndoStep.IsOwn"/>). A step of the user, of SoundTool or of another extension is never undone by this. The user can redo the step.
    /// </summary>
    /// <param name="expectedRevision">The revision of the catalog at which the undo is meant, or <see langword="null"/> for any.</param>
    /// <param name="cancellationToken">Cancels an undo that waits for the UI thread.</param>
    /// <returns>What became of it. It is refused when the newest step is not one of the extension, and whenever an edit would be.</returns>
    /// <exception cref="OperationCanceledException">The undo was canceled before it began.</exception>
    Task<SoundEditOutcome> UndoOwnAsync(long? expectedRevision = null, CancellationToken cancellationToken = default);
}
