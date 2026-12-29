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
    event Func<LevelNotice, Task> Saved;

    /// <summary>Gets the full path of the level file, or <see langword="null"/> when the level was never saved. Ask each time, because another level can be opened.</summary>
    string? FileName { get; }

    /// <summary>Gets a number that grows with each change and with each level that is opened. As long as it is the same as <see cref="LevelContent.Revision"/>, that content is up to date.</summary>
    long Revision { get; }

    /// <summary>
    /// Reads the whole level, except the sectors of its rooms (<see cref="ReadSectorsAsync"/>). It takes a moment in a large level, and the user interface waits for it.
    /// </summary>
    /// <param name="cancellationToken">Cancels a read that waits for the UI thread.</param>
    /// <returns>A copy of what the level holds then, or <see langword="null"/> when no level is open.</returns>
    /// <exception cref="OperationCanceledException">The read was canceled, or the editor has ended.</exception>
    /// <remarks>On the UI thread the content is there at once, so nothing can change the level before an <c>await</c> goes on.</remarks>
    Task<LevelContent?> ReadAsync(CancellationToken cancellationToken = default);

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
    /// <remarks>
    /// Outside of the lighting mode the editor lights a room only when the user goes to that mode, so the light can be the one before the last change of the room. Use <see cref="LightRoomsAsync"/> first when the light matters.
    /// </remarks>
    /// <param name="room">The room.</param>
    /// <param name="cancellationToken">Cancels a read that waits for the UI thread.</param>
    /// <returns>A copy of the faces, or <see langword="null"/> when the open level does not have the room any more.</returns>
    /// <exception cref="OperationCanceledException">The read was canceled, or the editor has ended.</exception>
    Task<DrawnRoom?> ReadDrawnAsync(RoomId room, CancellationToken cancellationToken = default);

    /// <summary>
    /// Lights the rooms again whose geometry or lights changed since they were lit, as the editor does when the user goes to the lighting mode. The level itself does not change, so there is nothing to undo or to save.
    /// Many rooms are lit a few at a time, and the user can go on meanwhile.
    /// </summary>
    /// <param name="rooms">The rooms, or <see langword="null"/> for all of the level. A room that is lit already is left out, and so is one that the level does not have any more.</param>
    /// <param name="cancellationToken">Stops the work after the rooms that are being lit.</param>
    /// <returns>A task that ends when the rooms are lit, at once when no level is open.</returns>
    /// <example>
    /// Measures how bright a room is:
    /// <code>
    /// await level.LightRoomsAsync([room]);
    ///
    /// DrawnRoom? drawn = await level.ReadDrawnAsync(room);
    /// float brightest = drawn?.Faces.SelectMany(face => face.Corners).Max(corner => corner.Light.X) ?? 0;
    /// </code>
    /// </example>
    /// <exception cref="OperationCanceledException">The work was canceled, or the editor has ended.</exception>
    Task LightRoomsAsync(IReadOnlyList<RoomId>? rooms = null, CancellationToken cancellationToken = default);
}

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
