#nullable enable

using Nickelony.Toolkit.Commands;
using System;
using System.Collections.Generic;
using TombEditor.Composition;
using TombLib.Services;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Commands.LevelInfo;

/// <summary>
/// The Level info command group: the Queries that read the level as a whole (<c>level.summary</c>) and the lists of its portals, triggers, lights, volumes, event sets and textures
/// (<see cref="ILevelInfoServices"/>). The group claims no interactive command: the menu commands of these areas open windows and stay with the groups that claim them.
/// </summary>
/// <param name="editor">Gives the editor that the interactive commands run on.</param>
/// <param name="states">Tells which commands are toggles and whether they are on.</param>
/// <param name="services">The queries.</param>
/// <param name="text">The language of the user, or <see langword="null"/> for the keys of the texts.</param>
/// <param name="getWindowOwner">Returns the window that owns the dialogs of an interactive command, or <see langword="null"/> for the window of the moment.</param>
public sealed class LevelInfoCommandContributor(
    EditorAccessor editor,
    InteractiveCommandStates states,
    ILevelInfoServices services,
    ILocalizationService? text = null,
    Func<IWindowOwner?>? getWindowOwner = null)
    : CommandGroupContributor(CommandGroupClaim.None, editor, states, text, getWindowOwner)
{
    /// <inheritdoc />
    public override string Contributor => "level-info";

    /// <inheritdoc />
    protected override string CategoryKey => "LevelInfo.Category";

    /// <inheritdoc />
    protected override IEnumerable<CommandDescriptor> CreateCores()
    {
        yield return Query<LevelSummaryResult>(LevelInfoCommandIds.Summary, "LevelInfo.Summary", services.Summary);
        yield return Query<RoomScopeArguments, PortalListResult>(LevelInfoCommandIds.ListPortals, "LevelInfo.ListPortals", services.ListPortals);
        yield return Query<RoomScopeArguments, TriggerListResult>(LevelInfoCommandIds.ListTriggers, "LevelInfo.ListTriggers", services.ListTriggers);
        yield return Query<RoomScopeArguments, LightListResult>(LevelInfoCommandIds.ListLights, "LevelInfo.ListLights", services.ListLights);
        yield return Query<RoomScopeArguments, VolumeListResult>(LevelInfoCommandIds.ListVolumes, "LevelInfo.ListVolumes", services.ListVolumes);
        yield return Query<EventSetListResult>(LevelInfoCommandIds.ListEventSets, "LevelInfo.ListEventSets", services.ListEventSets);
        yield return Query<TextureListResult>(LevelInfoCommandIds.ListTextures, "LevelInfo.ListTextures", services.ListTextures);
    }
}
