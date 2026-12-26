#nullable enable

using Nickelony.Toolkit.Commands;
using System.Collections.Generic;
using TombEditor.Sessions;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Commands.LevelInfo;

/// <summary>
/// The Level info command group: the Queries that read the level as a whole (<c>level.summary</c>) and the lists of its portals, triggers, lights, volumes, event sets and textures
/// (<see cref="ILevelInfoServices"/>). The group claims no interactive command: the menu commands of these areas open windows and stay with the groups that claim them.
/// </summary>
/// <param name="runner">Runs the interactive commands.</param>
/// <param name="states">Tells which commands are toggles and whether they are on.</param>
/// <param name="services">The queries, of the level that is open when a command runs.</param>
/// <param name="text">The language of the user, or <see langword="null"/> for the keys of the texts.</param>
public sealed class LevelInfoCommandContributor(
    InteractiveCommandRunner runner,
    InteractiveCommandStates states,
    ICurrent<ILevelInfoServices> services,
    ILocalizationService? text = null)
    : CommandGroupContributor(CommandGroupClaim.None, runner, states, text)
{
    /// <inheritdoc />
    public override string Contributor => "level-info";

    /// <inheritdoc />
    protected override string CategoryKey => "LevelInfo.Category";

    /// <inheritdoc />
    protected override IEnumerable<CommandDescriptor> CreateCores()
    {
        yield return Query<LevelSummaryResult>(LevelInfoCommandIds.Summary, "LevelInfo.Summary", () => services.Value.Summary());
        yield return Query<RoomScopeArguments, PortalListResult>(LevelInfoCommandIds.ListPortals, "LevelInfo.ListPortals", arguments => services.Value.ListPortals(arguments));
        yield return Query<RoomScopeArguments, TriggerListResult>(LevelInfoCommandIds.ListTriggers, "LevelInfo.ListTriggers", arguments => services.Value.ListTriggers(arguments));
        yield return Query<RoomScopeArguments, LightListResult>(LevelInfoCommandIds.ListLights, "LevelInfo.ListLights", arguments => services.Value.ListLights(arguments));
        yield return Query<RoomScopeArguments, VolumeListResult>(LevelInfoCommandIds.ListVolumes, "LevelInfo.ListVolumes", arguments => services.Value.ListVolumes(arguments));
        yield return Query<EventSetListResult>(LevelInfoCommandIds.ListEventSets, "LevelInfo.ListEventSets", () => services.Value.ListEventSets());
        yield return Query<TextureListResult>(LevelInfoCommandIds.ListTextures, "LevelInfo.ListTextures", () => services.Value.ListTextures());
    }
}
