#nullable enable

using Nickelony.Toolkit.Commands;
using System;
using System.Collections.Generic;
using TombEditor.Composition;
using TombLib.Services;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Commands.LevelSetup;

/// <summary>
/// The LevelSetup command group: the Queries <c>levelSettings.get</c> and <c>sounds.list</c> and the Actions <c>levelSettings.edit</c>, <c>wads.add</c>, <c>wads.remove</c>, <c>soundCatalogs.add</c>,
/// <c>soundCatalogs.remove</c> and <c>resources.reload</c> (<see cref="ILevelSetupServices"/>), and the four interactive commands of the type Objects that manage the wads and the sound catalogs of the level (<c>AddWad</c>,
/// <c>RemoveWads</c>, <c>ReloadWads</c> and <c>ReloadSounds</c>), each declared with the descriptor of an entry of the table (<see cref="InteractiveCommandDescriptors"/>: Interactive, the friendly name as the title).
/// </summary>
/// <param name="editor">Gives the editor that the interactive commands run on.</param>
/// <param name="states">Tells which commands are toggles and whether they are on.</param>
/// <param name="services">The cores.</param>
/// <param name="text">The language of the user, or <see langword="null"/> for the keys of the texts.</param>
/// <param name="getWindowOwner">Returns the window that owns the dialogs of an interactive command, or <see langword="null"/> for the window of the moment.</param>
public sealed class LevelSetupCommandContributor(
    EditorAccessor editor,
    InteractiveCommandStates states,
    ILevelSetupServices services,
    ILocalizationService? text = null,
    Func<IWindowOwner?>? getWindowOwner = null)
    : CommandGroupContributor(CommandGroupClaim.None.Including([.. InteractiveCommandIds]), editor, states, text, getWindowOwner)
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
        yield return Query<LevelSettingsResult>(LevelSetupCommandIds.Get, "LevelSetup.Get", services.Get);
        yield return Core<EditLevelSettingsArguments, EditLevelSettingsResult>(LevelSetupCommandIds.Edit, "LevelSetup.Edit", services.Edit);
        yield return Core<AddWadsArguments, LevelResourcesResult>(LevelSetupCommandIds.AddWads, "LevelSetup.AddWads", services.AddWads);
        yield return Core<RemoveResourceArguments, LevelResourcesResult>(LevelSetupCommandIds.RemoveWad, "LevelSetup.RemoveWad", services.RemoveWad);
        yield return Core<AddSoundCatalogArguments, LevelResourcesResult>(LevelSetupCommandIds.AddSoundCatalog, "LevelSetup.AddSoundCatalog", services.AddSoundCatalog);
        yield return Core<RemoveResourceArguments, LevelResourcesResult>(LevelSetupCommandIds.RemoveSoundCatalog, "LevelSetup.RemoveSoundCatalog", services.RemoveSoundCatalog);
        yield return Query<SoundListArguments, SoundListResult>(LevelSetupCommandIds.ListSounds, "LevelSetup.ListSounds", services.ListSounds);
        yield return Core<ReloadResourcesArguments, ReloadResourcesResult>(LevelSetupCommandIds.ReloadResources, "LevelSetup.ReloadResources", services.ReloadResources);
    }
}
