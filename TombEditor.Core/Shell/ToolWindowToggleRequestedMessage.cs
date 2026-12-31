namespace TombEditor.Shell;

/// <summary>
/// Sent on the messenger of the program when a tool window is about to be shown or hidden
/// (<see cref="IShellCommands.ToggleToolWindow"/>), before the main window carries it out.
/// </summary>
/// <param name="Name">The logical name of the tool window, such as <c>TexturePanel</c>.</param>
public sealed record ToolWindowToggleRequestedMessage(string Name);
