namespace TombEditor.Sessions;

/// <summary>
/// Sent on the messenger of the editor after another level session became the current one. The previous session still works while the message is delivered and ends right after.
/// </summary>
/// <param name="Previous">The session that was current before, or <see langword="null"/> when this is the first.</param>
/// <param name="Current">The session that is current now.</param>
public sealed record LevelSessionChangedMessage(LevelSession? Previous, LevelSession Current);
