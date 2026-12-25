#nullable enable

using System;
using TombEditor.Picks;
using TombEditor.Selection;
using TombEditor.Sessions;
using TombEditor.Settings;
using TombEditor.Texturing;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.Services;
using TombLib.Utils;
using TombLib.Workbench.Settings;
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
/// <param name="session">The session of the level.</param>
/// <param name="selection">The selection of the user.</param>
/// <param name="picks">What the user picked: the texture, the items, the bookmark and the color.</param>
/// <param name="settings">The settings of the editor.</param>
/// <param name="announcer">Tells the views that the settings changed.</param>
/// <param name="faces">Textures the faces of rooms.</param>
/// <param name="files">The texture files of the level.</param>
internal sealed class TexturingInteractiveCommands(
    LevelSession session,
    ISelectionService selection,
    IPickService picks,
    ISettings settings,
    ISettingsAnnouncer announcer,
    FaceTexturing faces,
    LevelTextureFiles files)
{
    /// <summary>
    /// Adds the entries of the type <see cref="CommandType.Textures"/> to the command table, in the order that the keyboard layout dialog and the default hotkeys show.
    /// </summary>
    /// <param name="commands">The command table.</param>
    /// <param name="remapTexture">The body of the texture remap command, which opens the window of a feature slice.</param>
    /// <param name="searchTextures">The body of the texture search command, which opens the tool window of a feature slice.</param>
    public static void AddTo(InteractiveCommandTable commands, Action<CommandArgs> remapTexture, Action<CommandArgs> searchTextures)
    {
        InteractiveCommandTable<TexturingInteractiveCommands> table = commands.For<TexturingInteractiveCommands>();

        table.Add("SwitchBlendMode", "Switch blending mode", CommandType.Textures, static (texturing, _) => texturing.CycleBlendMode());
        table.Add("SetBlendModeNormal", "Set blending mode: Normal", CommandType.Textures, static (texturing, _) => texturing.SetBlendMode(BlendMode.Normal));
        table.Add("SetBlendModeAdd", "Set blending mode: Add", CommandType.Textures, static (texturing, _) => texturing.SetBlendMode(BlendMode.Additive));
        table.Add("SetBlendModeSubtract", "Set blending mode: Subtract", CommandType.Textures, static (texturing, _) => texturing.SetBlendMode(BlendMode.Subtract));
        table.Add("SetBlendModeExclude", "Set blending mode: Exclude", CommandType.Textures, static (texturing, _) => texturing.SetBlendMode(BlendMode.Exclude));
        table.Add("SetBlendModeScreen", "Set blending mode: Screen", CommandType.Textures, static (texturing, _) => texturing.SetBlendMode(BlendMode.Screen));
        table.Add("SetBlendModeLighten", "Set blending mode: Lighten", CommandType.Textures, static (texturing, _) => texturing.SetBlendMode(BlendMode.Lighten));
        table.Add("SetTextureDoubleSided", "Set double-sided attribute", CommandType.Textures, static (texturing, _) => texturing.ToggleDoubleSided());
        table.Add("SetTextureInvisible", "Set invisibility attribute", CommandType.Textures, static (texturing, _) => texturing.SelectInvisible());
        table.Add("ChangeTextureSelectionTileSize", "Change texture selection tile size", CommandType.Textures, static (texturing, _) => texturing.ChangeTileSelectionSize());
        table.Add("RotateTexture", "Rotate selected texture", CommandType.Textures, static (texturing, _) => texturing.RotateSelected());
        table.Add("MirrorTexture", "Mirror selected texture", CommandType.Textures, static (texturing, _) => texturing.MirrorSelected());
        table.Add("AddTexture", "Add texture...", CommandType.Textures, static (texturing, args) => texturing.Add(args.Window));
        table.Add("RemoveTextures", "Remove all textures", CommandType.Textures, static (texturing, args) => texturing.RemoveAll(args.Window));
        table.Add("UnloadTextures", "Unload all textures", CommandType.Textures, static (texturing, args) => texturing.UnloadAll(args.Window));
        table.Add("ReloadTextures", "Reload all textures", CommandType.Textures, static (texturing, _) => texturing.ReloadAll());
        table.Add("ConvertTexturesToPNG", "Convert all textures to PNG", CommandType.Textures, static (texturing, args) => texturing.ConvertAllToPng(args.Window));
        table.Add("RemapTexture", "Remap texture...", CommandType.Textures, remapTexture);
        table.Add("SearchTextures", "Search textures...", CommandType.Textures, searchTextures);
        table.Add("TextureFloor", "Texture floor", CommandType.Textures, static (texturing, _) => texturing.TextureSelection(SectorFaceType.Floor));
        table.Add("TextureCeiling", "Texture ceiling", CommandType.Textures, static (texturing, _) => texturing.TextureSelection(SectorFaceType.Ceiling));
        table.Add("TextureWalls", "Texture walls", CommandType.Textures, static (texturing, _) => texturing.TextureSelection(SectorFaceType.Wall));
        table.Add("ClearAllTexturesInRoom", "Clear all textures in room", CommandType.Textures, static (texturing, _) => texturing.ClearSelection());
        table.Add("ClearAllTexturesInLevel", "Clear all textures in level", CommandType.Textures, static (texturing, _) => texturing.ClearLevel());
        table.Add("EditAnimationRanges", "Edit animation ranges...", CommandType.Textures, static args => EditAnimationRanges(args.Editor));
        table.Add("ToggleNoOpacity", "Toggle no opacity", CommandType.Textures, static (PortalInteractiveCommands portals, CommandArgs _) => portals.SetOpacity(PortalOpacity.None));
        table.Add("ToggleOpacity", "Textured and solid ('Toggle Opacity 1')", CommandType.Textures, static (PortalInteractiveCommands portals, CommandArgs _) => portals.SetOpacity(PortalOpacity.SolidFaces));
        table.Add("ToggleOpacity2", "Textured and traversable ('Toggle Opacity 2')", CommandType.Textures, static (PortalInteractiveCommands portals, CommandArgs _) => portals.SetOpacity(PortalOpacity.TraversableFaces));
    }

    /// <summary>Gives the selected texture the next blend mode of the cycle (<see cref="SelectedTextureEdits.NextBlendMode"/>).</summary>
    public void CycleBlendMode()
    {
        TextureArea texture = picks.Texture;

        picks.SelectTexture(SelectedTextureEdits.WithBlendMode(texture, SelectedTextureEdits.NextBlendMode(texture.BlendMode)));
    }

    /// <summary>Gives the selected texture a blend mode.</summary>
    /// <param name="mode">The mode.</param>
    public void SetBlendMode(BlendMode mode)
        => picks.SelectTexture(SelectedTextureEdits.WithBlendMode(picks.Texture, mode));

    /// <summary>Turns the double-sided flag of the selected texture on or off.</summary>
    public void ToggleDoubleSided()
        => picks.SelectTexture(SelectedTextureEdits.ToggleDoubleSided(picks.Texture));

    /// <summary>Selects the invisible texture.</summary>
    public void SelectInvisible()
        => picks.SelectTexture(TextureArea.Invisible);

    /// <summary>Turns the selected texture by one corner.</summary>
    public void RotateSelected()
        => picks.SelectTexture(SelectedTextureEdits.Rotate(picks.Texture));

    /// <summary>Mirrors the selected texture.</summary>
    public void MirrorSelected()
        => picks.SelectTexture(SelectedTextureEdits.Mirror(picks.Texture));

    /// <summary>Doubles the size of the tile that a click selects in the texture map, or starts over at the smallest (<see cref="TileSelectionSize.Next"/>).</summary>
    public void ChangeTileSelectionSize()
    {
        _ = settings.SetAsync(UiStateSettings.TextureMapTileSelectionSize, TileSelectionSize.Next(settings.Get(UiStateSettings.TextureMapTileSelectionSize)));
        announcer.AnnounceApplied();
    }

    /// <summary>Applies the selected texture to the floors, the ceilings or the walls of the selected sectors, or of the selected room when no sector is selected.</summary>
    /// <param name="type">The floors, the ceilings or the walls.</param>
    public void TextureSelection(SectorFaceType type)
    {
        if (selection.Room is { } room)
            faces.TexturizeAll(room, selection.Sectors, picks.Texture, type);
    }

    /// <summary>Removes the textures of the floors, the ceilings and the walls of the selected sectors, or of the selected room; each kind of face is its own undo step.</summary>
    public void ClearSelection()
    {
        if (selection.Room is not { } room)
            return;

        var emptyTexture = new TextureArea() { Texture = null };

        faces.TexturizeAll(room, selection.Sectors, emptyTexture, SectorFaceType.Floor);
        faces.TexturizeAll(room, selection.Sectors, emptyTexture, SectorFaceType.Ceiling);
        faces.TexturizeAll(room, selection.Sectors, emptyTexture, SectorFaceType.Wall);
    }

    /// <summary>Removes the textures of every face of the level.</summary>
    public void ClearLevel()
        => faces.ClearAll(session.Level);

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
    /// <param name="owner">The window that owns the dialogs.</param>
    public void Add(IWindowOwner? owner)
        => files.Add(owner);

    /// <summary>Asks the user, then removes every texture.</summary>
    /// <param name="owner">The window that owns the confirmation.</param>
    public void RemoveAll(IWindowOwner? owner)
        => files.RemoveAll(owner);

    /// <summary>Asks the user, then unloads every texture.</summary>
    /// <param name="owner">The window that owns the confirmation.</param>
    public void UnloadAll(IWindowOwner? owner)
        => files.UnloadAll(owner);

    /// <summary>Reads every texture file again.</summary>
    public void ReloadAll()
        => files.ReloadAll();

    /// <summary>Converts every texture to a PNG file.</summary>
    /// <param name="owner">The window that owns the confirmations.</param>
    public void ConvertAllToPng(IWindowOwner? owner)
        => files.ConvertAllToPng(owner);
}
