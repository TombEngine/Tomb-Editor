#nullable enable

using Nickelony.Toolkit.MessageBox;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using TombEditor.Documents;
using TombEditor.LevelResources;
using TombEditor.Notifications;
using TombEditor.Picks;
using TombEditor.Sessions;
using TombLib.LevelData;
using TombLib.Services;
using TombLib.Utils;
using TombLib.WPF;
using TombLib.WPF.Services;
using TombLib.Workbench.Commands;

namespace TombEditor.Texturing;

/// <summary>
/// The texture files of the level that the user manages from the menu, the toolbar and the texture panel: loading, unloading, removing, reloading and converting them to PNG.
/// </summary>
/// <remarks>
/// Each change of the textures is one undo step. A change waits for no other change of the resources of the level: it does nothing while one is pending
/// (<see cref="EditorUndoManager.EnsureNoResourceChangePending"/>). The methods that take a window owner ask the user (a file dialog, a confirmation, a retry); the others ask nothing.
/// </remarks>
/// <param name="session">The session of the level.</param>
/// <param name="document">The document of the level, which announces what changed.</param>
/// <param name="history">The undo history of the level.</param>
/// <param name="picks">Holds the texture that painting applies.</param>
/// <param name="notifications">Shows messages to the user.</param>
public sealed class LevelTextureFiles(
    LevelSession session,
    ILevelDocument document,
    EditorUndoManager history,
    IPickService picks,
    INotificationService notifications)
{
    private LevelSettings Settings
        => session.Level.Settings;

    /// <summary>
    /// Loads image files as level textures, as one undo step. A file that cannot be read asks the user to retry, to skip it (with several files) or to cancel the whole load.
    /// </summary>
    /// <param name="owner">The window that owns the dialogs.</param>
    /// <param name="paths">The files, or <see langword="null"/> to ask the user for them in a file dialog.</param>
    /// <returns>The loaded textures; none when the user loaded nothing or cancelled.</returns>
    public IReadOnlyList<LevelTexture> Add(IWindowOwner? owner, IEnumerable<string>? paths = null)
    {
        if (!history.EnsureNoResourceChangePending())
            return [];

        LevelSettings settings = Settings;
        List<string> files = [.. paths ?? LevelFileDialog.BrowseFiles(owner, settings, PathC.GetDirectoryNameTry(settings.LevelFilePath), "Load texture files", ImageC.FileExtensions, VariableType.LevelDirectory)];

        if (files.Count == 0)
            return [];

        var results = new LevelTexture?[files.Count];

        Parallel.For(0, files.Count, i => results[i] = new LevelTexture(settings, files[i]));

        for (int i = 0; i < results.Length; ++i)
        {
            while (results[i] is { LoadException: { } exception } failed)
            {
                MessageBoxOutcome outcome = UserDialogs.Show(
                    owner,
                    "An error occurred while loading texture file '" + files[i] + "'.\nError message: " + exception.GetType(),
                    "Unable to load texture file.",
                    files.Count == 1 ? MessageBoxButtons.RetryCancel : MessageBoxButtons.AbortRetryIgnore,
                    MessageBoxIcon.Error,
                    files.Count == 1 ? MessageBoxDefaultButton.Button2 : MessageBoxDefaultButton.Button1);

                switch (outcome)
                {
                    case MessageBoxOutcome.Retry:
                        failed.Reload(settings);
                        break;

                    case MessageBoxOutcome.Ignore:
                        results[i] = null;
                        break;

                    default:
                        return [];
                }
            }
        }

        List<LevelTexture> loaded = [.. results.OfType<LevelTexture>()];

        using var undo = history.BeginResourceChange(changed => changed.Textures.AddRange(loaded));

        settings.Textures.AddRange(loaded);
        document.AnnounceLoadedTexturesChange(loaded.FirstOrDefault());

        return loaded;
    }

    /// <summary>
    /// Asks the user, then unloads every texture (<see cref="UnloadAll()"/>).
    /// </summary>
    /// <param name="owner">The window that owns the confirmation.</param>
    /// <returns><see langword="false"/> when it did nothing.</returns>
    public bool UnloadAll(IWindowOwner? owner)
    {
        if (UserDialogs.Show(owner, "Are you sure to unload ALL " + Settings.Textures.Count + " texture files loaded?", "Are you sure?", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != MessageBoxOutcome.Yes)
            return false;

        return UnloadAll();
    }

    /// <summary>
    /// Forgets the path and the image of every texture but keeps the texture entries and what uses them. The path is level data, so this is one undo step; the image comes back with the path.
    /// </summary>
    /// <returns><see langword="false"/> when it did nothing.</returns>
    public bool UnloadAll()
    {
        if (!history.EnsureNoResourceChangePending())
            return false;

        using var undo = history.BeginResourceChange();

        foreach (LevelTexture texture in Settings.Textures)
            texture.SetPath(Settings, null);

        document.AnnounceLoadedTexturesChange();

        return true;
    }

    /// <summary>
    /// Asks the user, then removes every texture (<see cref="RemoveAll()"/>).
    /// </summary>
    /// <param name="owner">The window that owns the confirmation.</param>
    /// <returns><see langword="false"/> when it did nothing.</returns>
    public bool RemoveAll(IWindowOwner? owner)
    {
        if (UserDialogs.Show(owner, "Are you sure to DELETE ALL " + Settings.Textures.Count + " texture files loaded? Everything will be untextured.", "Are you sure?",
                MessageBoxButtons.YesNo, MessageBoxIcon.Question) != MessageBoxOutcome.Yes)
        {
            return false;
        }

        return RemoveAll();
    }

    /// <summary>
    /// Removes every texture and animated texture set, and untextures everything that used them. One undo step brings it all back.
    /// </summary>
    /// <returns><see langword="false"/> when it did nothing.</returns>
    public bool RemoveAll()
    {
        if (!history.EnsureNoResourceChangePending())
            return false;

        // The replacement settings are applied like the level settings window does, which strips the faces, frames and the
        // default texture of the removed textures, and which the undo step records.
        LevelSettings settings = Settings.Clone();

        settings.Textures.Clear();
        settings.AnimatedTextureSets.Clear();

        picks.SelectTexture(TextureArea.None);
        history.UpdateLevelSettingsWithUndo(settings);

        return true;
    }

    /// <summary>
    /// Asks the user, then removes one texture (<see cref="Remove(LevelTexture)"/>).
    /// </summary>
    /// <param name="owner">The window that owns the confirmation.</param>
    /// <param name="texture">The texture.</param>
    public void Remove(IWindowOwner? owner, LevelTexture texture)
    {
        if (UserDialogs.Show(owner, "Are you sure to DELETE the texture " + texture + "? Everything using the texture will be untextured.", "Are you sure?",
                MessageBoxButtons.YesNo, MessageBoxIcon.Question) != MessageBoxOutcome.Yes)
        {
            return;
        }

        Remove(texture);
    }

    /// <summary>
    /// Removes one texture and untextures everything that used it. One undo step brings it all back.
    /// </summary>
    /// <param name="texture">The texture.</param>
    public void Remove(LevelTexture texture)
    {
        if (!history.EnsureNoResourceChangePending())
            return;

        LevelSettings settings = Settings.Clone();

        settings.Textures.RemoveAll(item => item.UniqueID == texture.UniqueID);

        if (picks.Texture.Texture == texture)
            picks.SelectTexture(TextureArea.None);

        history.UpdateLevelSettingsWithUndo(settings);
        document.AnnounceLoadedTexturesChange(Settings.Textures.FirstOrDefault());
    }

    /// <summary>
    /// Reads every texture file again.
    /// </summary>
    /// <returns>How it ended: it failed when a file could not be read.</returns>
    public CommandEnd ReloadAll()
    {
        // No undo step: only the content of the files is read again, and an undo could not bring back the old content.
        foreach (LevelTexture texture in Settings.Textures)
            texture.Reload(Settings);

        document.AnnounceLoadedTexturesChange();

        return ReloadEnd.Of(Settings.Textures);
    }

    /// <summary>
    /// Saves every texture as a PNG file next to its file and points the texture at the PNG file. A PNG file that exists already is overwritten only when the user agrees.
    /// </summary>
    /// <param name="owner">The window that owns the confirmation.</param>
    /// <remarks>
    /// One undo step holds all the converted textures, also when the conversion stops half way. The new PNG files stay on disk, and the undo points the textures at their old files again.
    /// Two limits: an old file that was deleted since shows the image that was in memory, and an existing PNG that the user let it overwrite cannot be restored.
    /// </remarks>
    /// <returns><see langword="false"/> when it did nothing.</returns>
    public bool ConvertAllToPng(IWindowOwner? owner)
    {
        if (Settings.Textures.Count == 0)
        {
            notifications.Refuse("No texture loaded. Nothing to convert.", PopupType.Error);
            return false;
        }

        if (!history.EnsureNoResourceChangePending())
            return false;

        using var undo = history.BeginResourceChange();

        foreach (LevelTexture texture in Settings.Textures)
        {
            if (texture.LoadException is not null)
            {
                notifications.NotifyOrClear("The texture that should be converted to *.png could not be loaded. " + texture.LoadException.Message, PopupType.Error);
                return false;
            }

            string currentTexturePath = Settings.MakeAbsolute(texture.Path);
            string pngFilePath = Path.Combine(Path.GetDirectoryName(currentTexturePath) ?? string.Empty, Path.GetFileNameWithoutExtension(currentTexturePath) + ".png");

            if (File.Exists(pngFilePath)
                && UserDialogs.Show(owner, "There is already a file at \"" + pngFilePath + "\". Continue and overwrite the file?", "File already exists",
                    MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != MessageBoxOutcome.Yes)
            {
                return false;
            }

            texture.Image.SaveToFile(pngFilePath);

            notifications.NotifyOrClear("TGA texture map was converted to PNG without errors and saved at \"" + pngFilePath + "\".", PopupType.Info);
            texture.SetPath(Settings, Settings.MakeRelative(pngFilePath, VariableType.LevelDirectory));
        }

        document.AnnounceLoadedTexturesChange();

        return true;
    }
}
