namespace TombEditor.Documents;

/// <summary>
/// Sent on the messenger of the program after the user has saved the level to go on to another one or to end the program, and before that happens. Who waits with a notice about the level gives it now,
/// as long as the level is the open one.
/// </summary>
public sealed record LevelLeavingMessage;
