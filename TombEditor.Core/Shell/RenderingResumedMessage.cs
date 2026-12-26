namespace TombEditor.Shell;

/// <summary>
/// Sent on the messenger of the program when the 3D view is about to draw again (<see cref="IShellCommands.ResumeRendering"/>), before the main window carries it out.
/// </summary>
public sealed record RenderingResumedMessage;
