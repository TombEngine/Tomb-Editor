#nullable enable

using Nickelony.Toolkit.Commands;
using System;
using System.Collections.Generic;
using TombEditor.Composition;
using TombLib.Services;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Commands.Blueprints;

/// <summary>
/// The Blueprints command group: <c>rooms.build</c>, which builds or reshapes a room from a text blueprint (<see cref="IBlueprintServices"/>). It sits in the Rooms category of
/// the palette and claims no interactive command.
/// </summary>
/// <param name="editor">Gives the editor that the interactive commands run on.</param>
/// <param name="states">Tells which commands are toggles and whether they are on.</param>
/// <param name="services">The cores.</param>
/// <param name="text">The language of the user, or <see langword="null"/> for the keys of the texts.</param>
/// <param name="getWindowOwner">Returns the window that owns the dialogs of an interactive command, or <see langword="null"/> for the window of the moment.</param>
public sealed class BlueprintCommandContributor(
    EditorAccessor editor,
    InteractiveCommandStates states,
    IBlueprintServices services,
    ILocalizationService? text = null,
    Func<IWindowOwner?>? getWindowOwner = null)
    : CommandGroupContributor(CommandGroupClaim.None, editor, states, text, getWindowOwner)
{
    /// <inheritdoc />
    public override string Contributor => "blueprints";

    /// <inheritdoc />
    protected override string CategoryKey => "Blueprints.Category";

    /// <inheritdoc />
    protected override IEnumerable<CommandDescriptor> CreateCores()
    {
        yield return Core<BuildRoomArguments, BuildRoomResult>(BlueprintCommandIds.Build, "Blueprints.Build", services.Build);
    }
}
