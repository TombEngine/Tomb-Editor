namespace TombEditor.Shell;

/// <summary>
/// Sent on the messenger of the editor when the main window is asked to close
/// (<see cref="IShellCommands.Quit"/>), before the main window carries it out.
/// </summary>
public sealed record QuitRequestedMessage;
