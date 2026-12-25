namespace TombEditor.Sessions;

/// <summary>
/// Sent on the messenger of the editor after another level session became the current one, before the differences between the two sessions are announced
/// (<see cref="ILevelSessionHandover"/>), so who keeps services of the session takes the new ones here. The previous session still works then.
/// </summary>
/// <param name="Previous">The session that was current before, or <see langword="null"/> when this is the first.</param>
/// <param name="Current">The session that is current now.</param>
public sealed record LevelSessionChangedMessage(LevelSession? Previous, LevelSession Current);
