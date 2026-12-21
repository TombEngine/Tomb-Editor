#nullable enable

using TombEditor.Services;

namespace TombEditor.Shell;

/// <summary>
/// The pause of the 3D view while the geometry of rooms is rebuilt, as the editor and the undo history ask for it: the legacy event first, for the subscribers that still hear it on
/// the events of the editor, and then the main window, which heard it last when it was a subscriber of those events.
/// </summary>
public static class ShellRenderingRequests
{
    /// <summary>Raises <see cref="Editor.SuspendRenderingEvent"/>, then stops drawing the 3D view (<see cref="IShellCommands.SuspendRendering"/>).</summary>
    /// <param name="shell">The requests to the main window.</param>
    /// <param name="changes">The change notices of the editor, which raise the legacy event.</param>
    public static void SuspendRendering(this IShellCommands shell, IEditorChanges changes)
    {
        changes.RaiseEvent(new Editor.SuspendRenderingEvent());
        shell.SuspendRendering();
    }

    /// <summary>Raises <see cref="Editor.ResumeRenderingEvent"/>, then draws the 3D view again (<see cref="IShellCommands.ResumeRendering"/>).</summary>
    /// <param name="shell">The requests to the main window.</param>
    /// <param name="changes">The change notices of the editor, which raise the legacy event.</param>
    public static void ResumeRendering(this IShellCommands shell, IEditorChanges changes)
    {
        changes.RaiseEvent(new Editor.ResumeRenderingEvent());
        shell.ResumeRendering();
    }
}
