#nullable enable

using Nickelony.Toolkit.Commands;
using System;
using System.Collections.Generic;
using TombEditor.Composition;
using TombLib.Services;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Commands.Shell;

/// <summary>
/// The Shell command group: the interactive commands of the types <see cref="CommandType.Windows"/> and <see cref="CommandType.Settings"/> under their interactive ids (Interactive wrappers), which show and
/// hide the tool windows, pop the views out, switch the layouts of the main window, open the level settings, the editor options and the keyboard layout, and start the other programs of the suite;
/// and the commands of the type <see cref="CommandType.General"/> that ask the main window and its panels (<see cref="GeneralCommandIds"/>): the quit, the sampling and the reset of the palette
/// panel, the in-place searches of the panels and the command palette. Their entries and bodies are in <see cref="WindowInteractiveCommands"/>, <see cref="SettingsInteractiveCommands"/> and
/// <see cref="Modes.GeneralInteractiveCommands"/>; the group has no cores.
/// </summary>
/// <param name="editor">Gives the editor that the interactive commands run on.</param>
/// <param name="states">Tells which commands are toggles and whether they are on.</param>
/// <param name="text">The language of the user, or <see langword="null"/> for the keys of the texts.</param>
/// <param name="getWindowOwner">Returns the window that owns the dialogs of an interactive command, or <see langword="null"/> for the window of the moment.</param>
public sealed class ShellCommandContributor(
    EditorAccessor editor,
    InteractiveCommandStates states,
    ILocalizationService? text = null,
    Func<IWindowOwner?>? getWindowOwner = null)
    : CommandGroupContributor(CommandGroupClaim.OfTypes(CommandType.Windows, CommandType.Settings).Including([.. GeneralCommandIds]), editor, states, text, getWindowOwner)
{
    /// <summary>Gets the names of the interactive commands of the type <see cref="CommandType.General"/> that the group claims.</summary>
    internal static IReadOnlyList<string> GeneralCommandIds { get; } =
    [
        "QuitEditor",
        "SamplePaletteFromTextures",
        "ResetPalette",
        "InPlaceSearchRooms",
        "InPlaceSearchItems",
        "InPlaceSearchTextures",
        "InPlaceSearchImportedGeometry",
        CommandPaletteCommand.Name
    ];

    /// <inheritdoc />
    public override string Contributor => "shell";

    /// <inheritdoc />
    protected override string CategoryKey => "Shell.Category";

    /// <inheritdoc />
    protected override IEnumerable<CommandDescriptor> CreateCores()
        => [];
}
