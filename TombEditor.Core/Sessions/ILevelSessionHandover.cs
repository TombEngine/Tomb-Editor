namespace TombEditor.Sessions;

/// <summary>
/// Announces how the state of a new level session differs from the state of the session that it replaces: what was selected in the old level is not selected in the new one, and who
/// follows the selection hears it as a change like any other. The level session host runs each handover after everything that starts with the session
/// (<see cref="ILevelSessionStart"/>), in the order of their registration, while the previous session still works. The first session replaces none, so nothing is announced for it.
/// </summary>
public interface ILevelSessionHandover
{
    /// <summary>Announces the differences on the messenger of the program.</summary>
    /// <param name="previous">The session that is replaced; it ends after the handover.</param>
    /// <param name="current">The session that is current now.</param>
    void Announce(LevelSession previous, LevelSession current);
}
