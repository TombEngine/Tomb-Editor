using TombLib.LevelData;

namespace TombEditor.Sessions;

/// <summary>
/// Holds the level session that is open now. Tomb Editor holds one level at a time: opening a level replaces the session of the one before.
/// </summary>
/// <remarks>
/// Code that lives as long as the program reads the services of the session from <see cref="Current"/> when it starts its work, or again on <see cref="LevelSessionChangedMessage"/>,
/// and keeps no reference to a session or its services beyond that.
/// </remarks>
public interface ILevelSessionHost
{
    /// <summary>Gets the session that is open now, or <see langword="null"/> before the first level is opened.</summary>
    LevelSession? Current { get; }

    /// <summary>
    /// Opens a session for a level and makes it the current one: the new session is made first, then it becomes <see cref="Current"/>, then <see cref="LevelSessionChangedMessage"/>
    /// is sent. Then the services that follow the level start (<see cref="ILevelSessionStart"/>) and the differences from the previous session are announced
    /// (<see cref="ILevelSessionHandover"/>), and at the end the previous session ends.
    /// </summary>
    /// <param name="level">The level, loaded and checked by the caller.</param>
    /// <returns>The new session.</returns>
    LevelSession Open(Level level);
}
