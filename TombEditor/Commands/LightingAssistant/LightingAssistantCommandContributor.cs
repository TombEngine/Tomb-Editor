#nullable enable

using Nickelony.Toolkit.Commands;
using System;
using System.Collections.Generic;
using TombEditor.Composition;
using TombLib.Services;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Commands.LightingAssistant;

/// <summary>
/// The lighting assistant command group: the Queries <c>lights.levels</c> and <c>lights.check</c>, which estimate the light of rooms and report the rooms that are too dark or flat
/// (<see cref="ILightingAssistantServices"/>). They sit in the Lights category of the palette. The group claims no interactive command.
/// </summary>
/// <param name="editor">Gives the editor that the interactive commands run on.</param>
/// <param name="states">Tells which commands are toggles and whether they are on.</param>
/// <param name="services">The queries.</param>
/// <param name="text">The language of the user, or <see langword="null"/> for the keys of the texts.</param>
/// <param name="getWindowOwner">Returns the window that owns the dialogs of an interactive command, or <see langword="null"/> for the window of the moment.</param>
public sealed class LightingAssistantCommandContributor(
    EditorAccessor editor,
    InteractiveCommandStates states,
    ILightingAssistantServices services,
    ILocalizationService? text = null,
    Func<IWindowOwner?>? getWindowOwner = null)
    : CommandGroupContributor(CommandGroupClaim.None, editor, states, text, getWindowOwner)
{
    /// <inheritdoc />
    public override string Contributor => "lighting-assistant";

    /// <inheritdoc />
    protected override string CategoryKey => "LightingAssistant.Category";

    /// <inheritdoc />
    protected override IEnumerable<CommandDescriptor> CreateCores()
    {
        yield return Query<RoomLightLevelsArguments, RoomLightLevelsResult>(LightingAssistantCommandIds.Levels, "LightingAssistant.Levels", services.Levels);
        yield return Query<LightingCheckArguments, LightingCheckResult>(LightingAssistantCommandIds.Check, "LightingAssistant.Check", services.Check);
    }
}
