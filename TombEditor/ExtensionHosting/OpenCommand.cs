#nullable enable

using TombEditor.Composition;
using TombEditor.Sessions;
using TombLib.Extensions.Hosting;

namespace TombEditor.ExtensionHosting;

/// <summary>
/// Keeps the commands that extensions run out of a command of the editor that goes on, such as the build of the level or one with a window: they would change the level under it, and their
/// changes would be in its undo step. A window of the level that no command opened, such as the one of an object after a double click, keeps them out too, because its object could leave the
/// level under it.
/// </summary>
/// <param name="history">The undo history of the level, which knows the command.</param>
/// <param name="windows">The windows of the level.</param>
/// <param name="refusals">Says why a command is refused.</param>
internal sealed class OpenCommand(ICurrent<EditorUndoManager> history, ICurrent<LevelWindows> windows, LevelEditRefusals refusals) : IProgramActivity
{
    /// <inheritdoc />
    public string? GetBusyReason()
    {
        if (history.Value.Bridge.OpenRunTitle is { } title)
            return refusals.Describe("CommandRunning", title);

        return windows.Value.IsOpen ? refusals.Describe("WindowOpen") : null;
    }
}
