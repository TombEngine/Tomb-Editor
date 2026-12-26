namespace TombEditor.Documents;

/// <summary>
/// Hears of everything that changes a level and of each save, so that the program can tell the history of the level. The level document calls it
/// (<see cref="ILevelDocument"/>); it is a service of the level session, and a program without one keeps no log.
/// </summary>
public interface ILevelChangeLog
{
    /// <summary>Notes a change of the level. It can be called on any thread.</summary>
    /// <param name="change">The message of the change, or <see langword="null"/> when no message tells it.</param>
    /// <param name="what">What changed, in a few English words, for a change that neither a message nor an undo step names; <see langword="null"/> when the caller knows of one that does.</param>
    void Note(ILevelChange? change, string? what = null);

    /// <summary>Notes that the level was saved: its file holds everything that was noted before.</summary>
    void NoteSaved();

    /// <summary>Starts the log again, empty: the level was opened.</summary>
    void Restart();
}
