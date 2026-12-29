#nullable enable

using TombEditor.Documents;
using TombLib.LevelData;
using TombLib.Utils;
using TombLib.Workbench.Commands;

namespace TombEditor.LevelResources;

/// <summary>
/// The wads and sound catalogs of the level read again from their files, as Reload all wads and Reload all sound catalogs of the Items menu do. The level textures have their own
/// files class (<see cref="Texturing.LevelTextureFiles.ReloadAll"/>).
/// </summary>
/// <remarks>
/// A reload makes no undo step: the paths stay as they are and only the content of the files is read again, and an undo would have to bring back the content that the files had
/// before, which lives outside the level. A file that cannot be read keeps its place in the list with its load error.
/// </remarks>
/// <param name="document">The document of the level whose files are read again, which announces that the wads or the sound catalogs changed.</param>
public sealed class WadAndCatalogFiles(ILevelDocument document)
{
    /// <summary>
    /// Reads every wad of the level again.
    /// </summary>
    /// <param name="dialogs">Asks the user about a wad that cannot be read, or <see langword="null"/> to ask nothing and keep the load error.</param>
    /// <returns>How it ended: it failed when a file could not be read.</returns>
    public CommandEnd ReloadWads(IDialogHandler? dialogs)
    {
        LevelSettings settings = document.Level.Settings;

        foreach (ReferencedWad wad in settings.Wads)
            wad.Reload(settings, dialogs);

        document.AnnounceLoadedWadsChange();

        return ReloadEnd.Of(settings.Wads);
    }

    /// <summary>
    /// Reads every sound catalog of the level again.
    /// </summary>
    /// <param name="dialogs">Asks the user about a catalog that cannot be read, or <see langword="null"/> to ask nothing and keep the load error.</param>
    /// <returns>How it ended: it failed when a file could not be read.</returns>
    public CommandEnd ReloadSoundCatalogs(IDialogHandler? dialogs)
    {
        LevelSettings settings = document.Level.Settings;

        foreach (ReferencedSoundCatalog catalog in settings.SoundCatalogs)
            catalog.Reload(settings, dialogs);

        document.AnnounceLoadedSoundCatalogsChange();

        return ReloadEnd.Of(settings.SoundCatalogs);
    }
}
