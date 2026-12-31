namespace TombEditor.Shell;

/// <summary>
/// Sent on the messenger of the program after the main window, or the window of a view or a tool panel that was popped out of it, became the active window, so services read again what another program may have
/// changed, and views that draw what another window may have changed draw again.
/// </summary>
public sealed record ShellActivatedMessage;
