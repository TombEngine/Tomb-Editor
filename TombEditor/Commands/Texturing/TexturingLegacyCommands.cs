#nullable enable

using TombEditor.Settings;
using TombEditor.Texturing;
using TombLib.LevelData.SectorEnums;
using TombLib.Services;
using TombLib.Utils;
using TombLib.WPF.Dialogs;

namespace TombEditor.Commands.Texturing;

/// <summary>
/// The bodies of the legacy commands of the Texturing group: the edits of the selected texture, the texturing of the selected sectors with it, the clearing of textures and the management
/// of the texture files of the level. Both drivers of the characterization (the legacy table and the host) run these bodies, so they share one code path.
/// </summary>
/// <remarks>
/// The texturing of faces is <see cref="FaceTexturing"/> and the texture files are <see cref="LevelTextureFiles"/>, which the 3D view, the texture panel and the agent cores use too. The
/// commands that ask the user (remove, unload, load, convert) ask with the window that the command gives.
/// </remarks>
internal static class TexturingLegacyCommands
{
    /// <summary>Gives the selected texture the next blend mode of the cycle (<see cref="SelectedTextureEdits.NextBlendMode"/>).</summary>
    /// <param name="editor">The editor.</param>
    public static void CycleBlendMode(Editor editor)
    {
        TextureArea texture = editor.SelectedTexture;

        editor.SelectedTexture = SelectedTextureEdits.WithBlendMode(texture, SelectedTextureEdits.NextBlendMode(texture.BlendMode));
    }

    /// <summary>Gives the selected texture a blend mode.</summary>
    /// <param name="editor">The editor.</param>
    /// <param name="mode">The mode.</param>
    public static void SetBlendMode(Editor editor, BlendMode mode)
        => editor.SelectedTexture = SelectedTextureEdits.WithBlendMode(editor.SelectedTexture, mode);

    /// <summary>Turns the double-sided flag of the selected texture on or off.</summary>
    /// <param name="editor">The editor.</param>
    public static void ToggleDoubleSided(Editor editor)
        => editor.SelectedTexture = SelectedTextureEdits.ToggleDoubleSided(editor.SelectedTexture);

    /// <summary>Selects the invisible texture.</summary>
    /// <param name="editor">The editor.</param>
    public static void SelectInvisible(Editor editor)
        => editor.SelectedTexture = TextureArea.Invisible;

    /// <summary>Turns the selected texture by one corner.</summary>
    /// <param name="editor">The editor.</param>
    public static void RotateSelected(Editor editor)
        => editor.SelectedTexture = SelectedTextureEdits.Rotate(editor.SelectedTexture);

    /// <summary>Mirrors the selected texture.</summary>
    /// <param name="editor">The editor.</param>
    public static void MirrorSelected(Editor editor)
        => editor.SelectedTexture = SelectedTextureEdits.Mirror(editor.SelectedTexture);

    /// <summary>Doubles the size of the tile that a click selects in the texture map, or starts over at the smallest (<see cref="TileSelectionSize.Next"/>).</summary>
    /// <param name="editor">The editor.</param>
    public static void ChangeTileSelectionSize(Editor editor)
    {
        _ = editor.Settings.SetAsync(UiStateSettings.TextureMapTileSelectionSize, TileSelectionSize.Next(editor.Settings.Get(UiStateSettings.TextureMapTileSelectionSize)));
        editor.ConfigurationChange();
    }

    /// <summary>Applies the selected texture to the floors, the ceilings or the walls of the selected sectors, or of the selected room when no sector is selected.</summary>
    /// <param name="editor">The editor.</param>
    /// <param name="type">The floors, the ceilings or the walls.</param>
    public static void TextureSelection(Editor editor, SectorFaceType type)
        => new FaceTexturing(editor).TexturizeAll(editor.SelectedRoom, editor.SelectedSectors, editor.SelectedTexture, type);

    /// <summary>Removes the textures of the floors, the ceilings and the walls of the selected sectors, or of the selected room; each kind of face is its own undo step.</summary>
    /// <param name="editor">The editor.</param>
    public static void ClearSelection(Editor editor)
    {
        var texturing = new FaceTexturing(editor);
        var emptyTexture = new TextureArea() { Texture = null };

        texturing.TexturizeAll(editor.SelectedRoom, editor.SelectedSectors, emptyTexture, SectorFaceType.Floor);
        texturing.TexturizeAll(editor.SelectedRoom, editor.SelectedSectors, emptyTexture, SectorFaceType.Ceiling);
        texturing.TexturizeAll(editor.SelectedRoom, editor.SelectedSectors, emptyTexture, SectorFaceType.Wall);
    }

    /// <summary>Removes the textures of every face of the level.</summary>
    /// <param name="editor">The editor.</param>
    public static void ClearLevel(Editor editor)
        => new FaceTexturing(editor).ClearAll(editor.Level);

    /// <summary>Opens the window of the animated texture sets, or brings it to the front.</summary>
    /// <param name="editor">The editor.</param>
    public static void EditAnimationRanges(Editor editor)
    {
        TombEditorAnimatedTexturesContext? context = null;

        DialogHost.Current.ShowOrActivateTool(
            () =>
            {
                context = new TombEditorAnimatedTexturesContext(editor);

                return new TombLib.WPF.Features.AnimatedTextures.AnimatedTexturesWindowViewModel(context, new Controls.WpfAnimatedTextureMapView());
            },
            System.Windows.Application.Current.MainWindow,
            // The window is modeless; the context listens to editor events and must be released on close.
            closed: () => context?.Dispose());
    }

    /// <summary>Asks for image files and loads them as level textures.</summary>
    /// <param name="editor">The editor.</param>
    /// <param name="owner">The window that owns the dialogs.</param>
    public static void Add(Editor editor, IWindowOwner? owner)
        => new LevelTextureFiles(editor).Add(owner);

    /// <summary>Asks the user, then removes every texture.</summary>
    /// <param name="editor">The editor.</param>
    /// <param name="owner">The window that owns the confirmation.</param>
    public static void RemoveAll(Editor editor, IWindowOwner? owner)
        => new LevelTextureFiles(editor).RemoveAll(owner);

    /// <summary>Asks the user, then unloads every texture.</summary>
    /// <param name="editor">The editor.</param>
    /// <param name="owner">The window that owns the confirmation.</param>
    public static void UnloadAll(Editor editor, IWindowOwner? owner)
        => new LevelTextureFiles(editor).UnloadAll(owner);

    /// <summary>Reads every texture file again.</summary>
    /// <param name="editor">The editor.</param>
    public static void ReloadAll(Editor editor)
        => new LevelTextureFiles(editor).ReloadAll();

    /// <summary>Converts every texture to a PNG file.</summary>
    /// <param name="editor">The editor.</param>
    /// <param name="owner">The window that owns the confirmations.</param>
    public static void ConvertAllToPng(Editor editor, IWindowOwner? owner)
        => new LevelTextureFiles(editor).ConvertAllToPng(owner);
}
