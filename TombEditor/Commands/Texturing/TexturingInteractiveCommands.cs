#nullable enable

using System;
using TombEditor.Settings;
using TombEditor.Texturing;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.Services;
using TombLib.Utils;
using TombLib.WPF;
using TombLib.WPF.Dialogs;

namespace TombEditor.Commands.Texturing;

/// <summary>
/// The interactive commands of the type <see cref="CommandType.Textures"/>: their entries in the command table (<see cref="AddTo"/>), and the bodies of the commands that the Texturing group claims
/// (<see cref="TexturingCommandContributor"/>): the edits of the selected texture, the texturing of the selected sectors with it, the clearing of textures and the management of the texture files
/// of the level. Both drivers of the characterization (the command table and the host) run these bodies, so they share one code path.
/// </summary>
/// <remarks>
/// The texturing of faces is <see cref="FaceTexturing"/> and the texture files are <see cref="LevelTextureFiles"/>, which the 3D view, the texture panel and the agent cores use too. The
/// commands that ask the user (remove, unload, load, convert) ask with the window that the command gives. The three settings of the opacity of the selected portal are of this type too, but the
/// Sectors group claims them (<see cref="SectorsCommandContributor.PortalOpacityCommandIds"/>); their body is <see cref="PortalInteractiveCommands.SetOpacity"/>.
/// </remarks>
internal static class TexturingInteractiveCommands
{
    /// <summary>
    /// Adds the entries of the type <see cref="CommandType.Textures"/> to the command table, in the order that the keyboard layout dialog and the default hotkeys show.
    /// </summary>
    /// <param name="table">The command table.</param>
    /// <param name="remapTexture">The body of the texture remap command, which opens the window of a feature slice.</param>
    /// <param name="searchTextures">The body of the texture search command, which opens the tool window of a feature slice.</param>
    public static void AddTo(InteractiveCommandTable table, Action<CommandArgs> remapTexture, Action<CommandArgs> searchTextures)
    {
        table.Add("SwitchBlendMode", "Switch blending mode", CommandType.Textures, args => CycleBlendMode(args.Editor));
        table.Add("SetBlendModeNormal", "Set blending mode: Normal", CommandType.Textures, args => SetBlendMode(args.Editor, BlendMode.Normal));
        table.Add("SetBlendModeAdd", "Set blending mode: Add", CommandType.Textures, args => SetBlendMode(args.Editor, BlendMode.Additive));
        table.Add("SetBlendModeSubtract", "Set blending mode: Subtract", CommandType.Textures, args => SetBlendMode(args.Editor, BlendMode.Subtract));
        table.Add("SetBlendModeExclude", "Set blending mode: Exclude", CommandType.Textures, args => SetBlendMode(args.Editor, BlendMode.Exclude));
        table.Add("SetBlendModeScreen", "Set blending mode: Screen", CommandType.Textures, args => SetBlendMode(args.Editor, BlendMode.Screen));
        table.Add("SetBlendModeLighten", "Set blending mode: Lighten", CommandType.Textures, args => SetBlendMode(args.Editor, BlendMode.Lighten));
        table.Add("SetTextureDoubleSided", "Set double-sided attribute", CommandType.Textures, args => ToggleDoubleSided(args.Editor));
        table.Add("SetTextureInvisible", "Set invisibility attribute", CommandType.Textures, args => SelectInvisible(args.Editor));
        table.Add("ChangeTextureSelectionTileSize", "Change texture selection tile size", CommandType.Textures, args => ChangeTileSelectionSize(args.Editor));
        table.Add("RotateTexture", "Rotate selected texture", CommandType.Textures, args => RotateSelected(args.Editor));
        table.Add("MirrorTexture", "Mirror selected texture", CommandType.Textures, args => MirrorSelected(args.Editor));
        table.Add("AddTexture", "Add texture...", CommandType.Textures, args => Add(args.Editor, args.Window));
        table.Add("RemoveTextures", "Remove all textures", CommandType.Textures, args => RemoveAll(args.Editor, args.Window));
        table.Add("UnloadTextures", "Unload all textures", CommandType.Textures, args => UnloadAll(args.Editor, args.Window));
        table.Add("ReloadTextures", "Reload all textures", CommandType.Textures, args => ReloadAll(args.Editor));
        table.Add("ConvertTexturesToPNG", "Convert all textures to PNG", CommandType.Textures, args => ConvertAllToPng(args.Editor, args.Window));
        table.Add("RemapTexture", "Remap texture...", CommandType.Textures, remapTexture);
        table.Add("SearchTextures", "Search textures...", CommandType.Textures, searchTextures);
        table.Add("TextureFloor", "Texture floor", CommandType.Textures, args => TextureSelection(args.Editor, SectorFaceType.Floor));
        table.Add("TextureCeiling", "Texture ceiling", CommandType.Textures, args => TextureSelection(args.Editor, SectorFaceType.Ceiling));
        table.Add("TextureWalls", "Texture walls", CommandType.Textures, args => TextureSelection(args.Editor, SectorFaceType.Wall));
        table.Add("ClearAllTexturesInRoom", "Clear all textures in room", CommandType.Textures, args => ClearSelection(args.Editor));
        table.Add("ClearAllTexturesInLevel", "Clear all textures in level", CommandType.Textures, args => ClearLevel(args.Editor));
        table.Add("EditAnimationRanges", "Edit animation ranges...", CommandType.Textures, args => EditAnimationRanges(args.Editor));
        table.Add("ToggleNoOpacity", "Toggle no opacity", CommandType.Textures, args => PortalInteractiveCommands.SetOpacity(args.Editor, PortalOpacity.None));
        table.Add("ToggleOpacity", "Textured and solid ('Toggle Opacity 1')", CommandType.Textures, args => PortalInteractiveCommands.SetOpacity(args.Editor, PortalOpacity.SolidFaces));
        table.Add("ToggleOpacity2", "Textured and traversable ('Toggle Opacity 2')", CommandType.Textures, args => PortalInteractiveCommands.SetOpacity(args.Editor, PortalOpacity.TraversableFaces));
    }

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
        => editor.Service<FaceTexturing>().TexturizeAll(editor.SelectedRoom, editor.SelectedSectors, editor.SelectedTexture, type);

    /// <summary>Removes the textures of the floors, the ceilings and the walls of the selected sectors, or of the selected room; each kind of face is its own undo step.</summary>
    /// <param name="editor">The editor.</param>
    public static void ClearSelection(Editor editor)
    {
        var texturing = editor.Service<FaceTexturing>();
        var emptyTexture = new TextureArea() { Texture = null };

        texturing.TexturizeAll(editor.SelectedRoom, editor.SelectedSectors, emptyTexture, SectorFaceType.Floor);
        texturing.TexturizeAll(editor.SelectedRoom, editor.SelectedSectors, emptyTexture, SectorFaceType.Ceiling);
        texturing.TexturizeAll(editor.SelectedRoom, editor.SelectedSectors, emptyTexture, SectorFaceType.Wall);
    }

    /// <summary>Removes the textures of every face of the level.</summary>
    /// <param name="editor">The editor.</param>
    public static void ClearLevel(Editor editor)
        => editor.Service<FaceTexturing>().ClearAll(editor.Level);

    /// <summary>Opens the window of the animated texture sets, or brings it to the front.</summary>
    /// <param name="editor">The editor.</param>
    public static void EditAnimationRanges(Editor editor)
    {
        DialogHost dialogs = DialogHost.Current;
        TombEditorAnimatedTexturesContext? context = null;
        System.Windows.Window? mainWindow = System.Windows.Application.Current.MainWindow;

        // The window can stay open while the level is saved or replaced or the editor closes, which a user starts in the main window. The main window is also activated in the
        // middle of the close of the window, before Cancel has put the old sets back, so the look at the sets waits for the end of that.
        void RecordChanges(object? sender, EventArgs e) => mainWindow?.Dispatcher.BeginInvoke(() => context?.RecordChanges());

        dialogs.ShowOrActivateTool(
            () =>
            {
                context = new TombEditorAnimatedTexturesContext(editor, AppLocalization.Instance["TombLib.AnimatedTextures.Title"]);

                if (mainWindow is not null)
                    mainWindow.Activated += RecordChanges;

                return new TombLib.WPF.Features.AnimatedTextures.AnimatedTexturesWindowViewModel(context, new Controls.WpfAnimatedTextureMapView());
            },
            mainWindow,
            // The window is modeless; the context listens to editor events and must be released on close.
            closed: () =>
            {
                if (mainWindow is not null)
                    mainWindow.Activated -= RecordChanges;

                context?.RecordChanges();
                context?.Dispose();
            },
            placement: new DialogPlacement(new SettingsWindowPlacementStore(editor.Settings), "AnimatedTextures"));
    }

    /// <summary>Asks for image files and loads them as level textures.</summary>
    /// <param name="editor">The editor.</param>
    /// <param name="owner">The window that owns the dialogs.</param>
    public static void Add(Editor editor, IWindowOwner? owner)
        => editor.Service<LevelTextureFiles>().Add(owner);

    /// <summary>Asks the user, then removes every texture.</summary>
    /// <param name="editor">The editor.</param>
    /// <param name="owner">The window that owns the confirmation.</param>
    public static void RemoveAll(Editor editor, IWindowOwner? owner)
        => editor.Service<LevelTextureFiles>().RemoveAll(owner);

    /// <summary>Asks the user, then unloads every texture.</summary>
    /// <param name="editor">The editor.</param>
    /// <param name="owner">The window that owns the confirmation.</param>
    public static void UnloadAll(Editor editor, IWindowOwner? owner)
        => editor.Service<LevelTextureFiles>().UnloadAll(owner);

    /// <summary>Reads every texture file again.</summary>
    /// <param name="editor">The editor.</param>
    public static void ReloadAll(Editor editor)
        => editor.Service<LevelTextureFiles>().ReloadAll();

    /// <summary>Converts every texture to a PNG file.</summary>
    /// <param name="editor">The editor.</param>
    /// <param name="owner">The window that owns the confirmations.</param>
    public static void ConvertAllToPng(Editor editor, IWindowOwner? owner)
        => editor.Service<LevelTextureFiles>().ConvertAllToPng(owner);
}
