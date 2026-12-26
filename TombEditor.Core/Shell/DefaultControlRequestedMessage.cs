namespace TombEditor.Shell;

/// <summary>
/// Sent on the messenger of the program when the default control of a panel is about to get the focus
/// (<see cref="IShellCommands.ActivateDefaultControl"/>), before the main window carries it out.
/// </summary>
/// <param name="ContainerName">The logical name of the panel, such as <c>ItemBrowser</c>.</param>
public sealed record DefaultControlRequestedMessage(string ContainerName);
