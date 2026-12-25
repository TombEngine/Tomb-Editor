namespace TombEditor.Shell;

/// <summary>
/// Sent on the messenger of the editor when the command palette is about to open
/// (<see cref="IShellCommands.ShowCommandPalette"/>), before the main window carries it out.
/// </summary>
public sealed record CommandPaletteRequestedMessage;
