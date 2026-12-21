#nullable enable

using Nickelony.Toolkit.Commands;
using System;
using System.Collections.Generic;
using TombEditor.Composition;
using TombLib.Services;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Commands.View;

/// <summary>
/// The View command group: the interactive commands of the type <see cref="CommandType.View"/> and the toggle of the fly mode (typed <see cref="CommandType.General"/>) under their interactive ids (Interactive
/// wrappers), which move, fly and preview the camera of the 3D view and turn the drawing and the picking options of the viewport on and off. Their entries and bodies are in
/// <see cref="ViewInteractiveCommands"/> (the entry of the fly mode in <see cref="Modes.GeneralInteractiveCommands"/>); the group has no cores.
/// </summary>
/// <param name="editor">Gives the editor that the interactive commands run on.</param>
/// <param name="states">Tells which commands are toggles and whether they are on.</param>
/// <param name="text">The language of the user, or <see langword="null"/> for the keys of the texts.</param>
/// <param name="getWindowOwner">Returns the window that owns the dialogs of an interactive command, or <see langword="null"/> for the window of the moment.</param>
public sealed class ViewCommandContributor(
    EditorAccessor editor,
    InteractiveCommandStates states,
    ILocalizationService? text = null,
    Func<IWindowOwner?>? getWindowOwner = null)
    : CommandGroupContributor(CommandGroupClaim.OfTypes(CommandType.View).Including([.. GeneralCommandIds]), editor, states, text, getWindowOwner)
{
    /// <summary>Gets the names of the interactive commands of the type <see cref="CommandType.General"/> that the group claims: the toggle of the fly mode of the camera.</summary>
    internal static IReadOnlyList<string> GeneralCommandIds { get; } = ["ToggleFlyMode"];

    /// <inheritdoc />
    public override string Contributor => "view";

    /// <inheritdoc />
    protected override string CategoryKey => "View.Category";

    /// <inheritdoc />
    protected override IEnumerable<CommandDescriptor> CreateCores()
        => [];
}
