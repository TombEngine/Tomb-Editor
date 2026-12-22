#nullable enable

namespace TombEditor.Commands.LevelSetup;

/// <summary>
/// The cores of the LevelSetup command group. Each edit applies new level settings as one undo step of the editor (the step of the level settings window), opens no dialog, shows no message and
/// leaves the selection of the user alone. Loading and removing wads and sound catalogs reloads the resources of the level, so those commands start off for an agent, and so does reading the
/// files of the level again (<see cref="ReloadResources"/>), which makes no undo step.
/// </summary>
public interface ILevelSetupServices
{
    /// <summary>Reads the level settings.</summary>
    /// <returns>The settings.</returns>
    LevelSettingsResult Get();

    /// <summary>Changes the level settings.</summary>
    /// <param name="arguments">The arguments.</param>
    /// <returns>The settings after the change.</returns>
    EditLevelSettingsResult Edit(EditLevelSettingsArguments arguments);

    /// <summary>Loads wads.</summary>
    /// <param name="arguments">The arguments.</param>
    /// <returns>The resources after the change.</returns>
    LevelResourcesResult AddWads(AddWadsArguments arguments);

    /// <summary>Removes a wad.</summary>
    /// <param name="arguments">The arguments.</param>
    /// <returns>The resources after the change.</returns>
    LevelResourcesResult RemoveWad(RemoveResourceArguments arguments);

    /// <summary>Loads a sound catalog.</summary>
    /// <param name="arguments">The arguments.</param>
    /// <returns>The resources after the change.</returns>
    LevelResourcesResult AddSoundCatalog(AddSoundCatalogArguments arguments);

    /// <summary>Removes a sound catalog.</summary>
    /// <param name="arguments">The arguments.</param>
    /// <returns>The resources after the change.</returns>
    LevelResourcesResult RemoveSoundCatalog(RemoveResourceArguments arguments);

    /// <summary>Lists the sounds of the level: those of its sound catalogs and the selected ones that no catalog holds, as the sound list of the level settings window shows them.</summary>
    /// <param name="arguments">The filters and the page.</param>
    /// <returns>One page of the sounds.</returns>
    SoundListResult ListSounds(SoundListArguments arguments);

    /// <summary>
    /// Reads the wads, the sound catalogs or the textures of the level again from their files, as the reload commands of the menus do. The paths stay as they are, so it makes no undo step.
    /// </summary>
    /// <param name="arguments">The kinds of files.</param>
    /// <returns>What was read again and what did not load.</returns>
    ReloadResourcesResult ReloadResources(ReloadResourcesArguments arguments);
}
