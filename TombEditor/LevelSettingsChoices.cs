#nullable enable

using System.Collections.Generic;
using System.Linq;
using TombEditor.Documents;
using TombEditor.Sessions;
using TombLib.LevelData;
using TombLib.Utils;

namespace TombEditor;

/// <summary>
/// The choices of the panels that are stored in the level: the default texture, the palette and the favorites. Each method writes the value and marks the level as changed,
/// unless it has that value already. The default texture and the palette make an undo step; a favorite goes back with the same click.
/// </summary>
/// <param name="session">The session of the level.</param>
/// <param name="document">The document of the level, which is marked as changed.</param>
/// <param name="history">The undo history of the level.</param>
internal sealed class LevelSettingsChoices(LevelSession session, ILevelDocument document, EditorUndoManager history)
{
    /// <summary>Sets the texture that new faces get.</summary>
    /// <param name="texture">The texture, or <see cref="TextureArea.None"/> for none.</param>
    public void SetDefaultTexture(TextureArea texture)
    {
        LevelSettings settings = session.Level.Settings;

        if (settings.DefaultTexture == texture)
            return;

        LevelSettingsSnapshot before = LevelSettingsSnapshot.Capture(session.Level, settings);

        settings.DefaultTexture = texture;
        history.PushLevelSettingsChanged(before);
        document.MarkChanged();
    }

    /// <summary>Sets the colors of the palette.</summary>
    /// <param name="palette">The colors; the level takes this list.</param>
    public void SetPalette(List<ColorC> palette)
    {
        LevelSettings settings = session.Level.Settings;

        if (settings.Palette.SequenceEqual(palette))
            return;

        history.Push(new PaletteUndoInstance(history));
        settings.Palette = palette;
        document.MarkChanged();
    }

    /// <summary>Adds an item of the content browser to the favorites or removes it.</summary>
    /// <param name="key">The key of the item.</param>
    /// <param name="isFavorite">Whether the item is a favorite.</param>
    public void SetFavorite(string key, bool isFavorite)
    {
        LevelSettings settings = session.Level.Settings;

        if (isFavorite ? settings.Favorites.Add(key) : settings.Favorites.Remove(key))
            document.MarkChanged(isFavorite ? "A favorite of the content browser was added" : "A favorite of the content browser was removed");
    }
}
