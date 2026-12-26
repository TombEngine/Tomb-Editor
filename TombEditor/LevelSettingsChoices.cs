#nullable enable

using System.Collections.Generic;
using System.Linq;
using TombLib.LevelData;
using TombLib.Utils;

namespace TombEditor;

/// <summary>
/// The choices of the panels that are stored in the level: the default texture, the palette and the favorites. Each method writes the value and marks the level as changed,
/// unless it has that value already. The default texture and the palette make an undo step; a favorite goes back with the same click.
/// </summary>
internal static class LevelSettingsChoices
{
    /// <summary>Sets the texture that new faces get.</summary>
    /// <param name="editor">The editor that has the level open.</param>
    /// <param name="texture">The texture, or <see cref="TextureArea.None"/> for none.</param>
    public static void SetDefaultTexture(this Editor editor, TextureArea texture)
    {
        LevelSettings settings = editor.Level.Settings;

        if (settings.DefaultTexture == texture)
            return;

        LevelSettingsSnapshot before = LevelSettingsSnapshot.Capture(editor.Level, settings);

        settings.DefaultTexture = texture;
        editor.UndoManager.PushLevelSettingsChanged(before);
        editor.HasUnsavedChanges = true;
    }

    /// <summary>Sets the colors of the palette.</summary>
    /// <param name="editor">The editor that has the level open.</param>
    /// <param name="palette">The colors; the level takes this list.</param>
    public static void SetPalette(this Editor editor, List<ColorC> palette)
    {
        LevelSettings settings = editor.Level.Settings;

        if (settings.Palette.SequenceEqual(palette))
            return;

        editor.UndoManager.Push(new PaletteUndoInstance(editor.UndoManager));
        settings.Palette = palette;
        editor.HasUnsavedChanges = true;
    }

    /// <summary>Adds an item of the content browser to the favorites or removes it.</summary>
    /// <param name="editor">The editor that has the level open.</param>
    /// <param name="key">The key of the item.</param>
    /// <param name="isFavorite">Whether the item is a favorite.</param>
    public static void SetFavorite(this Editor editor, string key, bool isFavorite)
    {
        LevelSettings settings = editor.Level.Settings;

        if (isFavorite ? settings.Favorites.Add(key) : settings.Favorites.Remove(key))
            editor.HasUnsavedChanges = true;
    }
}
