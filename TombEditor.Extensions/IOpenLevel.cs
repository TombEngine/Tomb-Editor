using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace TombEditor.Extensions;

/// <summary>
/// Tells about the level that is open in the editor, and reads it. It can be used on any thread.
/// Only Tomb Editor implements it, and a later version can add members.
/// </summary>
/// <remarks>
/// The events are raised on the UI thread, shortly after what they tell (<see cref="TombLib.Extensions.IProgram"/> says how handlers work). Several changes in a row can be one notice, but a drag still gives many of them: read the level when its content is needed, not
/// at each notice.
/// </remarks>
public interface IOpenLevel
{
    /// <summary>Raised after a level was opened, also a new one. <see cref="Changed"/> can follow it, for what the editor does to the level then.</summary>
    event Func<LevelNotice, Task> Opened;

    /// <summary>Raised after the level changed, whatever it was, undo and redo among it.</summary>
    event Func<LevelNotice, Task> Changed;

    /// <summary>Raised after the user saved the level. An automatic backup is no save, see <see cref="ILevelBackups"/>.</summary>
    /// <remarks>The program waits for the handlers to return their tasks before it opens another level or closes. A handler that asks the user something in a window does it after <c>await Task.Yield()</c>.</remarks>
    event Func<LevelNotice, Task> Saved;

    /// <summary>Gets the full path of the level file, or <see langword="null"/> when the level was never saved, such as a new or an imported one. Ask each time, because another level can be opened.</summary>
    string? FileName { get; }

    /// <summary>Gets a number that grows with each change and with each level that is opened. As long as it is the same as <see cref="LevelContent.Revision"/>, that content is up to date.</summary>
    long Revision { get; }

    /// <summary>
    /// Looks whether the level file (<see cref="FileName"/>) is still as the editor has read or saved it last. Nothing tells of a change of the file, so ask when it matters.
    /// </summary>
    /// <param name="cancellationToken">Cancels a question that waits for the UI thread.</param>
    /// <returns>The state of the file now, or <see langword="null"/> when no level is open or the level was never saved.</returns>
    /// <exception cref="OperationCanceledException">The question was canceled, or the editor has ended.</exception>
    /// <remarks>
    /// The editor compares the time and the size of the file. When the user saves over a file that has changed, the editor asks first, also when an extension runs the command <c>SaveLevel</c>. The command <c>SaveLevelAs</c> with the path
    /// of the level and a value for <c>replace</c> asks nothing.
    /// </remarks>
    /// <example>
    /// Opens the level again after another program wrote it, unless the user has changed it too:
    /// <code>
    /// if (await level.ReadFileStateAsync() is LevelFileState.Changed &amp;&amp; !history.HasUnsavedChanges)
    ///     await commands.RunAsync("OpenLevel", new Dictionary&lt;string, object&gt; { ["path"] = level.FileName! });
    /// </code>
    /// </example>
    Task<LevelFileState?> ReadFileStateAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Looks whether another window of Tomb Editor has a level file open, so that a change of the file from here would get lost or in the way.
    /// </summary>
    /// <param name="path">The full path of the level file, which can be that of the open level.</param>
    /// <param name="cancellationToken">Cancels a question that waits for the UI thread.</param>
    /// <returns>
    /// <see langword="true"/> when another window of the user has the file open. A window that opened it by another path, such as a mapped drive instead of its network name, and a window on another computer are not found.
    /// </returns>
    /// <exception cref="ArgumentException">The path is not a full path.</exception>
    /// <exception cref="OperationCanceledException">The question was canceled, or the editor has ended.</exception>
    Task<bool> IsOpenElsewhereAsync(string path, CancellationToken cancellationToken = default);

    /// <summary>
    /// Tells what may have changed since a revision, so that only that needs another look. It takes much less time than <see cref="ReadAsync"/> and can be asked at each notice.
    /// </summary>
    /// <param name="revision">The revision that is known, such as the one of the content that was read last (<see cref="LevelContent.Revision"/>).</param>
    /// <param name="cancellationToken">Cancels a question that waits for the UI thread.</param>
    /// <returns>The changes up to now, or <see langword="null"/> when the revision is not one of the open level, because another one was opened since: then everything is new.</returns>
    /// <exception cref="OperationCanceledException">The question was canceled, or the editor has ended.</exception>
    /// <example>
    /// A table of objects that follows the level:
    /// <code>
    /// if (await level.GetChangesSinceAsync(shown.Revision) is not { } changes)
    ///     ShowAll(await level.ReadAsync());
    /// else if (await level.ReadObjectsAsync(changes.Objects) is { } changed)
    ///     Replace(changes.Objects, changed.Objects);
    /// </code>
    /// </example>
    Task<LevelChanges?> GetChangesSinceAsync(long revision, CancellationToken cancellationToken = default);

    /// <summary>
    /// Reads the whole level, except the sectors of its rooms (<see cref="ReadSectorsAsync"/>). It takes a moment in a large level, and the user interface waits for it.
    /// </summary>
    /// <param name="cancellationToken">Cancels a read that waits for the UI thread.</param>
    /// <returns>A copy of what the level holds then, or <see langword="null"/> when no level is open.</returns>
    /// <exception cref="OperationCanceledException">The read was canceled, or the editor has ended.</exception>
    /// <remarks>On the UI thread the content is there at once, so nothing can change the level before an <c>await</c> goes on.</remarks>
    Task<LevelContent?> ReadAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Reads some objects, such as those that <see cref="LevelChanges.Objects"/> names. It takes much less time than <see cref="ReadAsync"/>.
    /// </summary>
    /// <param name="objects">The objects.</param>
    /// <param name="cancellationToken">Cancels a read that waits for the UI thread.</param>
    /// <returns>A copy of what they hold then, or <see langword="null"/> when no level is open.</returns>
    /// <exception cref="OperationCanceledException">The read was canceled, or the editor has ended.</exception>
    Task<LevelObjects?> ReadObjectsAsync(IReadOnlyCollection<ObjectId> objects, CancellationToken cancellationToken = default);

    /// <summary>
    /// Reads the sectors of one room, with their heights, flags and textures. Read only the rooms that are needed; a large level has many thousand sectors.
    /// </summary>
    /// <param name="room">The room.</param>
    /// <param name="cancellationToken">Cancels a read that waits for the UI thread.</param>
    /// <returns>A copy of what the sectors hold then, or <see langword="null"/> when the open level does not have the room any more.</returns>
    /// <exception cref="OperationCanceledException">The read was canceled, or the editor has ended.</exception>
    Task<RoomSectors?> ReadSectorsAsync(RoomId room, CancellationToken cancellationToken = default);

    /// <summary>
    /// Reads the faces of one room as the 3D view draws them, with their places, textures and light. What the sectors are made of is in <see cref="ReadSectorsAsync"/>.
    /// Read a large level room by room: each room is one short wait for the user interface.
    /// </summary>
    /// <param name="room">The room.</param>
    /// <param name="cancellationToken">Cancels a read that waits for the UI thread.</param>
    /// <returns>A copy of the faces, or <see langword="null"/> when the open level does not have the room any more.</returns>
    /// <exception cref="OperationCanceledException">The read was canceled, or the editor has ended.</exception>
    Task<DrawnRoom?> ReadDrawnAsync(RoomId room, CancellationToken cancellationToken = default);
}

/// <summary>
/// Some objects of a level.
/// </summary>
/// <param name="Revision">The revision of the level then (<see cref="IOpenLevel.Revision"/>).</param>
/// <param name="Objects">The objects in the order of the level. One that the level does not have is missing.</param>
public sealed record LevelObjects(long Revision, IReadOnlyList<LevelObject> Objects);

/// <summary>
/// Tells that something happened to the open level.
/// </summary>
/// <param name="Revision">The revision of the level now (<see cref="IOpenLevel.Revision"/>).</param>
public sealed record LevelNotice(long Revision)
{
    /// <summary>
    /// Gets whether edits of the extension that hears this made all of the change (<see cref="ILevelEdits"/>). An extension that edits the level when it changes leaves out such a notice, or it would answer
    /// itself for ever. It is <see langword="false"/> when the user or another extension changed something too, and for a level that was opened or saved.
    /// </summary>
    public bool IsOwn { get; init; }
}

/// <summary>
/// What became of the file of the open level since the editor read or saved it last. A later version can add values.
/// </summary>
public enum LevelFileState
{
    /// <summary>The file is as the editor left it.</summary>
    Unchanged,

    /// <summary>Something else has written the file, such as another window or program. A save would replace that.</summary>
    Changed,

    /// <summary>The file is gone.</summary>
    Missing
}
