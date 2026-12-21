#nullable enable

using System.Windows.Input;
using TombEditor.Texturing;
using TombLib.LevelData;
using TombLib.WPF;
using TombLib.WPF.Controls;
using TombLib.WPF.Services;

namespace TombEditor.Controls;

/// <summary>
/// WPF texture-map view backed by the global editor's configuration. Per-dialog subclasses
/// override only the behavioral hooks.
/// </summary>
public class WpfTextureMapView : TextureMapBase
{
    protected readonly Editor _editor;
    private readonly LocalizationService _localization = new();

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
                new LevelTextureFiles(_editor).Add(owner);

            return;
        }

        base.OnMouseDown(e);
    }

    // The whole map is the click target of its empty state.
    protected override void OnQueryCursor(QueryCursorEventArgs e)
    {
        if (base.VisibleTexture is { IsAvailable: true })
        {
            base.OnQueryCursor(e);
            return;
        }

        e.Cursor = Cursors.Hand;
        e.Handled = true;
    }

    protected override string GetMissingTextureMessage()
        => ResourceLoadHint.For(_localization, ReloadableResourceType.Texture, base.VisibleTexture as LevelTexture, _editor.Level.Settings);
}
