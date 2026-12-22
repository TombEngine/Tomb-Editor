#nullable enable

using Nickelony.Toolkit.MessageBox;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using TombLib.LevelData;
using TombLib.Services;
using TombLib.Utils;
using TombLib.WPF;
using TombLib.WPF.Services;

namespace TombEditor.Texturing;

/// <summary>
/// The texture files of the level that the user manages from the menu, the toolbar and the texture panel: loading, unloading, removing, reloading and converting them to PNG.
/// </summary>
/// <remarks>
/// Each change of the textures is one undo step. A change waits for no other change of the resources of the level: it does nothing while one is pending
/// (<see cref="Editor.EnsureNoResourceChangePending"/>). The methods that take a window owner ask the user (a file dialog, a confirmation, a retry); the others ask nothing.
/// </remarks>
public sealed class LevelTextureFiles
{
    private readonly Editor _editor;

    /// <summary>
    /// Initializes a new instance of the <see cref="LevelTextureFiles"/> class.
    /// </summary>
    /// <param name="editor">The editor whose level holds the textures.</param>
    public LevelTextureFiles(Editor editor)
        => _editor = editor;

    private LevelSettings Settings
        => _editor.Level.Settings;

    /// <summary>
    /// Loads image files as level textures, as one undo step. A file that cannot be read asks the user to retry, to skip it (with several files) or to cancel the whole load.
    /// </summary>
    /// <param name="owner">The window that owns the dialogs.</param>
    /// <param name="paths">The files, or <see langword="null"/> to ask the user for them in a file dialog.</param>
    /// <returns>The loaded textures; none when the user loaded nothing or cancelled.</returns>
    public IReadOnlyList<LevelTexture> Add(IWindowOwner? owner, IEnumerable<string>? paths = null)
    {
        if (!_editor.EnsureNoResourceChangePending())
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

        using var undo = _editor.BeginResourceChange(changed => changed.Textures.AddRange(loaded));

        settings.Textures.AddRange(loaded);
        _editor.LoadedTexturesChange(loaded.FirstOrDefault());

        return loaded;
    }

    /// <summary>
    /// Asks the user, then unloads every texture (<see cref="UnloadAll()"/>).
    /// </summary>
    /// <param name="owner">The window that owns the confirmation.</param>
    public void UnloadAll(IWindowOwner? owner)
    {
        if (UserDialogs.Show(owner, "Are you sure to unload ALL " + Settings.Textures.Count + " texture files loaded?", "Are you sure?", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != MessageBoxOutcome.Yes)
            return;

        UnloadAll();
    }

    /// <summary>
    /// Forgets the path and the image of every texture but keeps the texture entries and what uses them. The path is level data, so this is one undo step; the image comes back with the path.
    /// </summary>
    public void UnloadAll()
    {
        if (!_editor.EnsureNoResourceChangePending())
            return;

        using var undo = _editor.BeginResourceChange();

        foreach (LevelTexture texture in Settings.Textures)
            texture.SetPath(Settings, null);

        _editor.LoadedTexturesChange();
    }

    /// <summary>
    /// Asks the user, then removes every texture (<see cref="RemoveAll()"/>).
    /// </summary>
    /// <param name="owner">The window that owns the confirmation.</param>
    public void RemoveAll(IWindowOwner? owner)
    {
        if (UserDialogs.Show(owner, "Are you sure to DELETE ALL " + Settings.Textures.Count + " texture files loaded? Everything will be untextured.", "Are you sure?",
                MessageBoxButtons.YesNo, MessageBoxIcon.Question) != MessageBoxOutcome.Yes)
        {
            return;
        }

        RemoveAll();
    }

    /// <summary>
    /// Removes every texture and animated texture set, and untextures everything that used them. One undo step brings it all back.
    /// </summary>
    public void RemoveAll()
    {
        if (!_editor.EnsureNoResourceChangePending())
            return;

        // The replacement settings are applied like the level settings window does, which strips the faces, frames and the
        // default texture of the removed textures, and which the undo step records.
        LevelSettings settings = Settings.Clone();

        settings.Textures.Clear();
        settings.AnimatedTextureSets.Clear();

        _editor.SelectedTexture = TextureArea.None;
        _editor.UpdateLevelSettingsWithUndo(settings);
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
        if (!_editor.EnsureNoResourceChangePending())
            return;

        LevelSettings settings = Settings.Clone();

        settings.Textures.RemoveAll(item => item.UniqueID == texture.UniqueID);

        if (_editor.SelectedTexture.Texture == texture)
            _editor.SelectedTexture = TextureArea.None;

        _editor.UpdateLevelSettingsWithUndo(settings);
        _editor.LoadedTexturesChange(Settings.Textures.FirstOrDefault());
    }

    /// <summary>
    /// Reads every texture file again.
    /// </summary>
    public void ReloadAll()
    {
        // No undo step: only the content of the files is read again, and an undo could not bring back the old content.
        foreach (LevelTexture texture in Settings.Textures)
            texture.Reload(Settings);

        _editor.LoadedTexturesChange();
    }

    /// <summary>
    /// Saves every texture as a PNG file next to its file and points the texture at the PNG file. A PNG file that exists already is overwritten only when the user agrees.
    /// </summary>
    /// <param name="owner">The window that owns the confirmation.</param>
    /// <remarks>
    /// One undo step holds all the converted textures, also when the conversion stops half way. The new PNG files stay on disk, and the undo points the textures at their old files again.
    /// Two limits: an old file that was deleted since shows the image that was in memory, and an existing PNG that the user let it overwrite cannot be restored.
    /// </remarks>
    public void ConvertAllToPng(IWindowOwner? owner)
    {
        if (_editor.Level is null || Settings.Textures.Count == 0)
        {
            _editor.SendMessage("No texture loaded. Nothing to convert.", PopupType.Error);
            return;
        }

        if (!_editor.EnsureNoResourceChangePending())
            return;

        using var undo = _editor.BeginResourceChange();

        foreach (LevelTexture texture in Settings.Textures)
        {
            if (texture.LoadException is not null)
            {
                _editor.SendMessage("The texture that should be converted to *.png could not be loaded. " + texture.LoadException.Message, PopupType.Error);
                return;
            }

            string currentTexturePath = Settings.MakeAbsolute(texture.Path);
            string pngFilePath = Path.Combine(Path.GetDirectoryName(currentTexturePath) ?? string.Empty, Path.GetFileNameWithoutExtension(currentTexturePath) + ".png");

            if (File.Exists(pngFilePath)
                && UserDialogs.Show(owner, "There is already a file at \"" + pngFilePath + "\". Continue and overwrite the file?", "File already exists",
                    MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != MessageBoxOutcome.Yes)
            {
                return;
            }

            texture.Image.SaveToFile(pngFilePath);

            _editor.SendMessage("TGA texture map was converted to PNG without errors and saved at \"" + pngFilePath + "\".", PopupType.Info);
            texture.SetPath(Settings, Settings.MakeRelative(pngFilePath, VariableType.LevelDirectory));
        }

        _editor.LoadedTexturesChange();
    }
}
