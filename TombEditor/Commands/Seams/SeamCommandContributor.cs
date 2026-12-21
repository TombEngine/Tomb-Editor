#nullable enable

using Nickelony.Toolkit.Commands;
using System;
using System.Collections.Generic;
using TombEditor.Composition;
using TombLib.Services;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Commands.Seams;

/// <summary>
/// The Seams command group: the Query that checks the room geometry for T-junctions (<see cref="ISeamServices"/>). It sits in the Sectors category of the palette, beside the
/// geometry commands that fix what it finds. The group claims no interactive command.
/// </summary>
/// <param name="editor">Gives the editor that the interactive commands run on.</param>
/// <param name="states">Tells which commands are toggles and whether they are on.</param>
/// <param name="services">The query.</param>
/// <param name="text">The language of the user, or <see langword="null"/> for the keys of the texts.</param>
/// <param name="getWindowOwner">Returns the window that owns the dialogs of an interactive command, or <see langword="null"/> for the window of the moment.</param>
public sealed class SeamCommandContributor(
    EditorAccessor editor,
    InteractiveCommandStates states,
    ISeamServices services,
    ILocalizationService? text = null,
    Func<IWindowOwner?>? getWindowOwner = null)
    : CommandGroupContributor(CommandGroupClaim.None, editor, states, text, getWindowOwner)
{
    /// <inheritdoc />
    public override string Contributor => "seams";

    /// <inheritdoc />
    protected override string CategoryKey => "Seams.Category";

    /// <inheritdoc />
    protected override IEnumerable<CommandDescriptor> CreateCores()
    {
        yield return Query<SeamListArguments, SeamListResult>(SeamCommandIds.List, "Seams.List", services.List);
    }
}
