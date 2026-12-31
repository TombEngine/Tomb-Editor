#nullable enable

namespace TombEditor.Commands.CopyPaste;

/// <summary>
/// The Clipboard command group: Cut, Copy, Paste and Paste textures only of the Edit menu (typed <see cref="CommandType.Edit"/>), with their bodies in <see cref="ClipboardInteractiveCommands"/>.
/// </summary>
/// <remarks>
/// The clipboard is the clipboard of the system, which every window of the editor shares, so the group holds no state of a level. Its folder is <c>CopyPaste</c> and not <c>Clipboard</c>: a
/// namespace <c>TombEditor.Commands.Clipboard</c> would hide <c>System.Windows.Clipboard</c> from the code of every namespace below <c>TombEditor.Commands</c>.
/// </remarks>
/// <param name="runner">Runs the interactive commands.</param>
/// <param name="states">Tells which commands are toggles and whether they are on.</param>
public sealed class ClipboardCommandContributor(InteractiveCommandRunner runner, InteractiveCommandStates states)
    : CommandGroupContributor(CommandGroupClaim.None.Including("Cut", "Copy", "Paste", "PasteTextures"), runner, states)
{
    /// <inheritdoc />
    public override string Contributor => "clipboard";
}
