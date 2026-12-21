#nullable enable

using Nickelony.Toolkit.Commands;
using System;
using System.Collections.Generic;
using TombEditor.Composition;
using TombLib.Services;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Commands.CopyPaste;

/// <summary>
/// The Clipboard command group: Cut, Copy and Paste of the Edit menu (typed <see cref="CommandType.Edit"/>), each declared under its interactive id with the descriptor of an entry of the table
/// (<see cref="InteractiveCommandDescriptors"/>: Interactive, the friendly name as the title), with its body in <see cref="ClipboardInteractiveCommands"/>. The group has no cores.
/// </summary>
/// <remarks>
/// The clipboard is the clipboard of the system, which every window of the editor shares, so the group holds no state of a level. Its folder is <c>CopyPaste</c> and not <c>Clipboard</c>: a
/// namespace <c>TombEditor.Commands.Clipboard</c> would hide <c>System.Windows.Clipboard</c> from the code of every namespace below <c>TombEditor.Commands</c>.
/// </remarks>
/// <param name="editor">Gives the editor that the interactive commands run on.</param>
/// <param name="states">Tells which commands are toggles and whether they are on.</param>
/// <param name="text">The language of the user, or <see langword="null"/> for the keys of the texts.</param>
/// <param name="getWindowOwner">Returns the window that owns the dialogs of an interactive command, or <see langword="null"/> for the window of the moment.</param>
public sealed class ClipboardCommandContributor(
    EditorAccessor editor,
    InteractiveCommandStates states,
    ILocalizationService? text = null,
    Func<IWindowOwner?>? getWindowOwner = null)
    : CommandGroupContributor(CommandGroupClaim.None.Including("Cut", "Copy", "Paste"), editor, states, text, getWindowOwner)
{
    /// <inheritdoc />
    public override string Contributor => "clipboard";

    /// <inheritdoc />
    protected override string CategoryKey => "Clipboard.Category";

    /// <inheritdoc />
    protected override IEnumerable<CommandDescriptor> CreateCores()
        => [];
}
