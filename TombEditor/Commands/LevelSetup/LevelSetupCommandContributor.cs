#nullable enable

using Nickelony.Toolkit.Commands;
using System.Collections.Generic;
using TombEditor.Sessions;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Commands.LevelSetup;

/// <summary>
/// The LevelSetup command group: the Queries <c>levelSettings.get</c> and <c>sounds.list</c> and the Actions <c>levelSettings.edit</c>, <c>wads.add</c>, <c>wads.remove</c>, <c>soundCatalogs.add</c>,
/// <c>soundCatalogs.remove</c> and <c>resources.reload</c> (<see cref="ILevelSetupServices"/>), and the four interactive commands of the type Objects that manage the wads and the sound catalogs of the level (<c>AddWad</c>,
/// <c>RemoveWads</c>, <c>ReloadWads</c> and <c>ReloadSounds</c>), each declared with the descriptor of an entry of the table (<see cref="InteractiveCommandDescriptors"/>: Interactive, the friendly name as the title).
/// </summary>
/// <param name="runner">Runs the interactive commands.</param>
/// <param name="states">Tells which commands are toggles and whether they are on.</param>
/// <param name="services">The cores, of the level that is open when a command runs.</param>
/// <param name="text">The language of the user, or <see langword="null"/> for the keys of the texts.</param>
public sealed class LevelSetupCommandContributor(
    InteractiveCommandRunner runner,
    InteractiveCommandStates states,
    ICurrent<ILevelSetupServices> services,
    ILocalizationService? text = null)
    : CommandGroupContributor(CommandGroupClaim.None.Including([.. InteractiveCommandIds]), runner, states, text)
{
    /// <summary>Gets the interactive commands that the group claims: the four of the type Objects that manage the wads and the sound catalogs of the level. The Objects group leaves them out of its claim.</summary>
    internal static IReadOnlyList<string> InteractiveCommandIds { get; } = ["AddWad", "RemoveWads", "ReloadWads", "ReloadSounds"];

    /// <inheritdoc />
    public override string Contributor => "level-setup";

    /// <inheritdoc />
    protected override string CategoryKey => "LevelSetup.Category";

    /// <inheritdoc />
    protected override IEnumerable<CommandDescriptor> CreateCores()
    {
        yield return Query<LevelSettingsResult>(LevelSetupCommandIds.Get, "LevelSetup.Get", () => services.Value.Get());
        yield return Core<EditLevelSettingsArguments, EditLevelSettingsResult>(LevelSetupCommandIds.Edit, "LevelSetup.Edit", arguments => services.Value.Edit(arguments));
        yield return Core<AddWadsArguments, LevelResourcesResult>(LevelSetupCommandIds.AddWads, "LevelSetup.AddWads", arguments => services.Value.AddWads(arguments));
        yield return Core<RemoveResourceArguments, LevelResourcesResult>(LevelSetupCommandIds.RemoveWad, "LevelSetup.RemoveWad", arguments => services.Value.RemoveWad(arguments));
        yield return Core<AddSoundCatalogArguments, LevelResourcesResult>(LevelSetupCommandIds.AddSoundCatalog, "LevelSetup.AddSoundCatalog", arguments => services.Value.AddSoundCatalog(arguments));
        yield return Core<RemoveResourceArguments, LevelResourcesResult>(LevelSetupCommandIds.RemoveSoundCatalog, "LevelSetup.RemoveSoundCatalog", arguments => services.Value.RemoveSoundCatalog(arguments));
        yield return Query<SoundListArguments, SoundListResult>(LevelSetupCommandIds.ListSounds, "LevelSetup.ListSounds", arguments => services.Value.ListSounds(arguments));
        yield return Core<ReloadResourcesArguments, ReloadResourcesResult>(LevelSetupCommandIds.ReloadResources, "LevelSetup.ReloadResources", arguments => services.Value.ReloadResources(arguments));
    }
}
