#nullable enable

using TombEditor.Sessions;
using TombLib.Extensions.Hosting;

namespace TombEditor.ExtensionHosting;

/// <summary>
/// Keeps the commands that extensions run out of a command of the editor that goes on, such as the build of the level or one with a window: they would change the level under it, and their
/// changes would be in its undo step.
/// </summary>
/// <param name="history">The undo history of the level, which knows the command.</param>
/// <param name="refusals">Says why a command is refused.</param>
internal sealed class OpenCommand(ICurrent<EditorUndoManager> history, LevelEditRefusals refusals) : IProgramActivity
{
    /// <inheritdoc />
    public string? GetBusyReason()
        => history.Value.Bridge.OpenRunTitle is { } title ? refusals.Describe("CommandRunning", title) : null;
}
