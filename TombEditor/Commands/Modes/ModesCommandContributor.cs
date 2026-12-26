#nullable enable

using Nickelony.Toolkit.Commands;
using System;
using System.Collections.Generic;
using TombEditor.Commands.Shell;
using TombEditor.Commands.View;
using TombEditor.Composition;
using TombLib.Services;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Commands.Modes;

/// <summary>
/// The Modes command group: the interactive commands of the type <see cref="CommandType.General"/> that set how the user works, under their interactive ids (Interactive wrappers): the switches of the mode,
/// the tool keys, the highlighted split, the step height and the cancel of the action under way. Their entries and bodies are in <see cref="GeneralInteractiveCommands"/>; the group has no cores.
/// </summary>
/// <remarks>
/// The other commands of the type belong to the groups that own what they do, which claim them by name: the fly mode to the View group (<see cref="ViewCommandContributor.GeneralCommandIds"/>), the
/// quit, the palette panel, the in-place searches and the command palette to the Shell group (<see cref="ShellCommandContributor.GeneralCommandIds"/>), and the undo and the redo to the undo
/// contributor (<see cref="TombEditorUndoContributor.InteractiveCommandIds"/>).
/// </remarks>
/// <param name="editor">Gives the editor that the interactive commands run on.</param>
/// <param name="states">Tells which commands are toggles and whether they are on.</param>
/// <param name="text">The language of the user, or <see langword="null"/> for the keys of the texts.</param>
/// <param name="getWindowOwner">Returns the window that owns the dialogs of an interactive command, or <see langword="null"/> for the window of the moment.</param>
public sealed class ModesCommandContributor(
    EditorAccessor editor,
    InteractiveCommandStates states,
    ILocalizationService? text = null,
    Func<IWindowOwner?>? getWindowOwner = null)
    : CommandGroupContributor(s_claim, editor, states, text, getWindowOwner)
{
    private static readonly CommandGroupClaim s_claim = CommandGroupClaim.OfTypes(CommandType.General)
        .Excluding([.. ViewCommandContributor.GeneralCommandIds, .. ShellCommandContributor.GeneralCommandIds, .. TombEditorUndoContributor.InteractiveCommandIds]);

    /// <inheritdoc />
    public override string Contributor => "modes";

    /// <inheritdoc />
    protected override string CategoryKey => "Modes.Category";

    /// <inheritdoc />
    protected override IEnumerable<CommandDescriptor> CreateCores()
        => [];
}
