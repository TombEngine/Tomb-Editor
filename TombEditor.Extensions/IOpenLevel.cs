using System;
using System.Threading.Tasks;

namespace TombEditor.Extensions;

/// <summary>
/// Tells about the level that is open in the editor, and reads it. It can be used on any thread.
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
    /// Reads the whole level, except the sectors of its rooms (<see cref="ReadSectors"/>). It takes a moment in a large level, and the user interface waits for it.
    /// </summary>
    /// <returns>A copy of what the level holds now, or <see langword="null"/> when no level is open.</returns>
    LevelContent? Read();

    /// <summary>
    /// Reads the sectors of one room, with their heights, flags and textures. Read only the rooms that are needed; a large level has many thousand sectors.
    /// </summary>
    /// <param name="room">The room.</param>
    /// <returns>A copy of what the sectors hold now, or <see langword="null"/> when the open level does not have the room any more.</returns>
    RoomSectors? ReadSectors(RoomId room);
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
