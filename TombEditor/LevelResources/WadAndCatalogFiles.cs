#nullable enable

using TombEditor.Services;
using TombLib.LevelData;
using TombLib.Utils;

namespace TombEditor.LevelResources;

/// <summary>
/// The wads and sound catalogs of the level read again from their files, as Reload all wads and Reload all sound catalogs of the Items menu do. The level textures have their own
/// files class (<see cref="Texturing.LevelTextureFiles.ReloadAll"/>).
/// </summary>
/// <remarks>
/// A reload makes no undo step: the paths stay as they are and only the content of the files is read again, and an undo would have to bring back the content that the files had
/// before, which lives outside the level. A file that cannot be read keeps its place in the list with its load error.
/// </remarks>
/// <param name="level">Gives the level whose files are read again.</param>
/// <param name="changes">Tells the views that the wads or the sound catalogs changed.</param>
public sealed class WadAndCatalogFiles(ILevelContext level, IEditorChanges changes)
{
    /// <summary>
    /// Reads every wad of the level again.
    /// </summary>
    /// <param name="dialogs">Asks the user about a wad that cannot be read, or <see langword="null"/> to ask nothing and keep the load error.</param>
    public void ReloadWads(IDialogHandler? dialogs)
    {
        LevelSettings settings = level.Level.Settings;

        foreach (ReferencedWad wad in settings.Wads)
            wad.Reload(settings, dialogs);

        changes.LoadedWadsChange();
    }

    /// <summary>
    /// Reads every sound catalog of the level again.
    /// </summary>
    /// <param name="dialogs">Asks the user about a catalog that cannot be read, or <see langword="null"/> to ask nothing and keep the load error.</param>
    public void ReloadSoundCatalogs(IDialogHandler? dialogs)
    {
        LevelSettings settings = level.Level.Settings;

        foreach (ReferencedSoundCatalog catalog in settings.SoundCatalogs)
            catalog.Reload(settings, dialogs);

        changes.LoadedSoundsCatalogsChange();
    }
}
