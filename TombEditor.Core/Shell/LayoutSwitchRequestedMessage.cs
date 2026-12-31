namespace TombEditor.Shell;

/// <summary>
/// Sent on the messenger of the program when the panels are about to be arranged as a saved layout
/// (<see cref="IShellCommands.SwitchLayout"/>), before the main window carries it out.
/// </summary>
/// <param name="LayoutIndex">The index of the saved layout, or <c>-1</c> for the default layout.</param>
public sealed record LayoutSwitchRequestedMessage(int LayoutIndex);
