#nullable enable

namespace TombEditor.Commands.LevelSetup;

/// <summary>
/// The ids of the cores of the LevelSetup command group: the level settings (game version, paths and options), the wads and sound catalogs of the level with the sounds of the catalogs, and the
/// reload of the files of the level. The level textures are loaded and removed with <c>textures.load</c> and <c>textures.remove</c>, and the imported geometry models with the
/// <c>importedGeometry.*</c> commands.
/// </summary>
public static class LevelSetupCommandIds
{
    /// <summary>Reads the level settings (no arguments, answering <see cref="LevelSettingsResult"/>).</summary>
    public const string Get = "levelSettings.get";

    /// <summary>Changes the game version, the paths and the options of the level (<see cref="EditLevelSettingsArguments"/>, answering <see cref="EditLevelSettingsResult"/>).</summary>
    public const string Edit = "levelSettings.edit";

    /// <summary>Loads wads into the level (<see cref="AddWadsArguments"/>, answering <see cref="LevelResourcesResult"/>).</summary>
    public const string AddWads = "wads.add";

    /// <summary>Removes a wad from the level (<see cref="RemoveResourceArguments"/>, answering <see cref="LevelResourcesResult"/>).</summary>
    public const string RemoveWad = "wads.remove";

    /// <summary>Loads a sound catalog into the level (<see cref="AddSoundCatalogArguments"/>, answering <see cref="LevelResourcesResult"/>).</summary>
    public const string AddSoundCatalog = "soundCatalogs.add";

    /// <summary>Removes a sound catalog from the level (<see cref="RemoveResourceArguments"/>, answering <see cref="LevelResourcesResult"/>).</summary>
    public const string RemoveSoundCatalog = "soundCatalogs.remove";

    /// <summary>Lists the sounds of the sound catalogs of the level with their ids, names and catalogs (<see cref="SoundListArguments"/>, answering <see cref="SoundListResult"/>).</summary>
    public const string ListSounds = "sounds.list";

    /// <summary>Reads the wads, the sound catalogs or the textures of the level again from their files (<see cref="ReloadResourcesArguments"/>, answering <see cref="ReloadResourcesResult"/>).</summary>
    public const string ReloadResources = "resources.reload";
}
