namespace TombEditor.Shell;

/// <summary>
/// Sent on the messenger of the program when the 3D view is about to stop drawing while the geometry of rooms is rebuilt (<see cref="IShellCommands.SuspendRendering"/>), before the main
/// window carries it out.
/// </summary>
public sealed record RenderingSuspendedMessage;
