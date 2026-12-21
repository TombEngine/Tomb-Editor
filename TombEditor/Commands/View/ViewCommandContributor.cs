#nullable enable

using Nickelony.Toolkit.Commands;
using System;
using System.Collections.Generic;
using TombEditor.Composition;
using TombLib.Services;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Commands.View;

/// <summary>
/// The View command group: the legacy commands of the type <see cref="CommandType.View"/> under their legacy ids (Interactive wrappers), which move and preview the camera of the 3D view and turn the
/// drawing and the picking options of the viewport on and off. Their entries and bodies are in <see cref="ViewLegacyCommands"/>; the group has no cores.
/// </summary>
/// <param name="editor">Gives the editor that the legacy commands run on.</param>
/// <param name="states">Tells which commands are toggles and whether they are on.</param>
/// <param name="text">The language of the user, or <see langword="null"/> for the keys of the texts.</param>
/// <param name="getWindowOwner">Returns the window that owns the dialogs of a legacy command, or <see langword="null"/> for the window of the moment.</param>
public sealed class ViewCommandContributor(
    EditorAccessor editor,
    LegacyCommandStates states,
    ILocalizationService? text = null,
    Func<IWindowOwner?>? getWindowOwner = null)
    : CommandGroupContributor(CommandGroupClaim.OfTypes(CommandType.View), editor, states, text, getWindowOwner)
{
    /// <inheritdoc />
    public override string Contributor => "view";

    /// <inheritdoc />
    protected override string CategoryKey => "View.Category";

    /// <inheritdoc />
    protected override IEnumerable<CommandDescriptor> CreateCores()
        => [];
}
