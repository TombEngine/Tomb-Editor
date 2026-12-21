#nullable enable

using System.Windows.Input;
using TombLib.LevelData;
using TombLib.Utils;
using TombLib.WPF;
using TombLib.WPF.Controls;

namespace TombEditor.Controls;

/// <summary>
/// WPF texture-map view backed by the global editor's configuration. Per-dialog subclasses
/// override only the behavioral hooks.
/// </summary>
public class WpfTextureMapView : TextureMapBase
{
    protected readonly Editor _editor;

    public WpfTextureMapView()
    {
        _editor = Editor.Instance;
        _editor.EditorEventRaised += OnEditorEventRaised;
        Unloaded += (_, _) => _editor.EditorEventRaised -= OnEditorEventRaised;
    }

    public new LevelTexture? VisibleTexture
    {
        get => base.VisibleTexture as LevelTexture;
        set => base.VisibleTexture = value;
    }

    protected override float TileSelectionSize => _editor.Configuration.TextureMap_TileSelectionSize;
    protected override bool ResetAttributesOnNewSelection => _editor.Configuration.TextureMap_ResetAttributesOnNewSelection;
    protected override bool MouseWheelMovesTheTextureInsteadOfZooming => _editor.Configuration.TextureMap_MouseWheelMovesTheTextureInsteadOfZooming;
    protected override float NavigationSpeedKeyMove => _editor.Configuration.TextureMap_NavigationSpeedKeyMove;
    protected override float NavigationSpeedKeyZoom => _editor.Configuration.TextureMap_NavigationSpeedKeyZoom;
    protected override float NavigationSpeedMouseZoom => _editor.Configuration.TextureMap_NavigationSpeedMouseZoom;
    protected override float NavigationSpeedMouseWheelZoom => _editor.Configuration.TextureMap_NavigationSpeedMouseWheelZoom;
    protected override float NavigationMaxZoom => _editor.Configuration.TextureMap_NavigationMaxZoom;
    protected override float NavigationMinZoom => _editor.Configuration.TextureMap_NavigationMinZoom;
    protected override bool DrawSelectionDirectionIndicators => _editor.Configuration.TextureMap_DrawSelectionDirectionIndicators;

    private void OnEditorEventRaised(IEditorEvent obj)
    {
        if (obj is Editor.ConfigurationChangedEvent)
            InvalidateVisual();
    }

    protected override void OnMouseDown(MouseButtonEventArgs e)
    {
        // When there is no valid texture, a left-click opens the same load or reload dialog
        // the toolbar uses instead of falling through to selection input.
        if (!(base.VisibleTexture is { IsAvailable: true }))
        {
            var owner = WPFUtils.GetWindowOwner();
            var current = base.VisibleTexture as LevelTexture;

            if (current is not null)
                EditorActions.ReloadResource(owner, _editor.Level.Settings, current);
            else
                EditorActions.AddTexture(owner);

            return;
        }

        base.OnMouseDown(e);
    }

    protected override string GetMissingTextureMessage()
        => BuildMissingTextureMessage(base.VisibleTexture as LevelTexture, _editor.Level.Settings);

    /// <summary>
    /// Returns the message shown when a level texture cannot be displayed and the action that resolves it.
    /// </summary>
    public static string BuildMissingTextureMessage(LevelTexture? texture, LevelSettings? settings)
    {
        if (texture is null || string.IsNullOrEmpty(texture.Path))
            return "Click here to load new texture file.";

        string fileName = PathC.GetFileNameWithoutExtensionTry(texture.Path) ?? string.Empty;
        string head = PathC.IsFileNotFoundException(texture.LoadException)
            ? $"Texture file '{fileName}' was not found!\n"
            : $"Unable to load texture from file '{fileName}'.\n";

        return head
            + "Click here to choose a replacement.\n\n"
            + "Path: " + (settings?.MakeAbsolute(texture.Path) ?? string.Empty);
    }
}
