namespace TombEditor.Shell;

/// <summary>
/// Sent on the messenger of the program when the palette panel and the level are about to get the default colors
/// (<see cref="IShellCommands.ResetPalette"/>), before the main window carries it out.
/// </summary>
public sealed record PaletteResetRequestedMessage;
