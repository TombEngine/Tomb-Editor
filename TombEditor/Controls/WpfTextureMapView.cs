#nullable enable

using System.Windows.Input;
using TombEditor.LevelResources;
using TombEditor.Settings;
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

    protected override float TileSelectionSize => _editor.Settings.Get(UiStateSettings.TextureMapTileSelectionSize);
    protected override bool ResetAttributesOnNewSelection => _editor.Settings.Get(TextureMapSettings.ResetAttributesOnNewSelection);
    protected override bool ResetParentAreaOnNewSelection => true;
    protected override bool MouseWheelMovesTheTextureInsteadOfZooming => _editor.Settings.Get(TextureMapSettings.MouseWheelMovesTheTextureInsteadOfZooming);
    protected override float NavigationSpeedKeyMove => _editor.Settings.Get(TextureMapSettings.NavigationSpeedKeyMove);
    protected override float NavigationSpeedKeyZoom => _editor.Settings.Get(TextureMapSettings.NavigationSpeedKeyZoom);
    protected override float NavigationSpeedMouseZoom => _editor.Settings.Get(TextureMapSettings.NavigationSpeedMouseZoom);
    protected override float NavigationSpeedMouseWheelZoom => _editor.Settings.Get(TextureMapSettings.NavigationSpeedMouseWheelZoom);
    protected override float NavigationMaxZoom => _editor.Settings.Get(TextureMapSettings.NavigationMaxZoom);
    protected override float NavigationMinZoom => _editor.Settings.Get(TextureMapSettings.NavigationMinZoom);
    protected override bool DrawSelectionDirectionIndicators => _editor.Settings.Get(TextureMapSettings.DrawSelectionDirectionIndicators);

    private void OnEditorEventRaised(IEditorEvent obj)
    {
        // The map marks the default texture of the level settings.
        if (obj is Editor.ConfigurationChangedEvent or Editor.LevelSettingsReplacedEvent)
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
                _editor.Service<ResourceReplacement>().Ask(owner, _editor.Level.Settings, current);
            else
                _editor.Service<LevelTextureFiles>().Add(owner);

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
        => _editor.Level is { } level
            ? ResourceLoadHint.For(_localization, ReloadableResourceType.Texture, base.VisibleTexture as LevelTexture, level.Settings)
            : string.Empty;
}
