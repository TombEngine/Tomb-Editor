#nullable enable

using Nickelony.Toolkit.Commands;
using System;
using System.Collections.Generic;
using TombEditor.Composition;
using TombLib.Services;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Commands.Shell;

/// <summary>
/// The Shell command group: the legacy commands of the types <see cref="CommandType.Windows"/> and <see cref="CommandType.Settings"/> under their legacy ids (Interactive wrappers), which show and
/// hide the tool windows, pop the views out, switch the layouts of the main window, open the level settings, the editor options and the keyboard layout, and start the other programs of the suite.
/// Their entries and bodies are in <see cref="WindowLegacyCommands"/> and <see cref="SettingsLegacyCommands"/>; the group has no cores.
/// </summary>
/// <param name="editor">Gives the editor that the legacy commands run on.</param>
/// <param name="states">Tells which commands are toggles and whether they are on.</param>
/// <param name="text">The language of the user, or <see langword="null"/> for the keys of the texts.</param>
/// <param name="getWindowOwner">Returns the window that owns the dialogs of a legacy command, or <see langword="null"/> for the window of the moment.</param>
public sealed class ShellCommandContributor(
    EditorAccessor editor,
    LegacyCommandStates states,
    ILocalizationService? text = null,
    Func<IWindowOwner?>? getWindowOwner = null)
    : CommandGroupContributor(CommandGroupClaim.OfTypes(CommandType.Windows, CommandType.Settings), editor, states, text, getWindowOwner)
{
    /// <inheritdoc />
    public override string Contributor => "shell";

    /// <inheritdoc />
    protected override string CategoryKey => "Shell.Category";

    /// <inheritdoc />
    protected override IEnumerable<CommandDescriptor> CreateCores()
        => [];
}
