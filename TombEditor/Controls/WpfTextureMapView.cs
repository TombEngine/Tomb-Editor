#nullable enable

using System.Windows.Input;
using TombEditor.Documents;
using TombEditor.Sessions;
using TombEditor.Settings;
using TombEditor.Texturing;
using TombLib.LevelData;
using TombLib.Workbench.Settings;
using TombLib.WPF;
using TombLib.WPF.Controls;
using TombLib.WPF.Services;

namespace TombEditor.Controls;

/// <summary>
/// WPF texture-map view with the settings of the editor. Per-dialog subclasses
/// override only the behavioral hooks.
/// </summary>
/// <remarks>The map of a dialog reads the open editor from its creation on; the one of the texture panel gets its source from the main window (<see cref="Attach"/>).</remarks>
public class WpfTextureMapView : TextureMapBase
{
    private readonly LocalizationService _localization = new();
    private TextureMapSource? _source;

    public WpfTextureMapView() : this(Editor.Instance)
    { }

    /// <summary>Initializes a new instance of the <see cref="WpfTextureMapView"/> class.</summary>
    /// <param name="editor">The editor that the map reads, or <see langword="null"/> when the map gets its source later (<see cref="Attach"/>).</param>
    private protected WpfTextureMapView(Editor? editor)
    {
        if (editor is not null)
            Attach(new TextureMapSource(editor.Messages, editor.Service<ILevelSessionHost>(), editor.Settings, editor.Service<ICurrent<LevelTextureRequests>>()));
    }

    /// <summary>Lets the map read the settings and the open level from now on, and hear their changes until it is unloaded.</summary>
    /// <param name="source">What the map reads.</param>
    private protected void Attach(TextureMapSource source)
    {
        _source = source;

        source.Messages.For(this)
            // The map marks the default texture of the level settings.
            .On<SettingsAppliedMessage>(static (map, _) => map.InvalidateVisual())
            .On<LevelSettingsReplacedMessage>(static (map, _) => map.InvalidateVisual());

        Unloaded += (_, _) => source.Messages.Stop(this);
    }

    /// <summary>Gets the open level, or <see langword="null"/> before the first one.</summary>
    protected Level? Level => _source?.Level;

    public new LevelTexture? VisibleTexture
    {
        get => base.VisibleTexture as LevelTexture;
        set => base.VisibleTexture = value;
    }

    protected override float TileSelectionSize => GetSetting(UiStateSettings.TextureMapTileSelectionSize);
    protected override bool ResetAttributesOnNewSelection => GetSetting(TextureMapSettings.ResetAttributesOnNewSelection);
    protected override bool ResetParentAreaOnNewSelection => true;
    protected override bool MouseWheelMovesTheTextureInsteadOfZooming => GetSetting(TextureMapSettings.MouseWheelMovesTheTextureInsteadOfZooming);
    protected override float NavigationSpeedKeyMove => GetSetting(TextureMapSettings.NavigationSpeedKeyMove);
    protected override float NavigationSpeedKeyZoom => GetSetting(TextureMapSettings.NavigationSpeedKeyZoom);
    protected override float NavigationSpeedMouseZoom => GetSetting(TextureMapSettings.NavigationSpeedMouseZoom);
    protected override float NavigationSpeedMouseWheelZoom => GetSetting(TextureMapSettings.NavigationSpeedMouseWheelZoom);
    protected override float NavigationMaxZoom => GetSetting(TextureMapSettings.NavigationMaxZoom);
    protected override float NavigationMinZoom => GetSetting(TextureMapSettings.NavigationMinZoom);
    protected override bool DrawSelectionDirectionIndicators => GetSetting(TextureMapSettings.DrawSelectionDirectionIndicators);

    private T GetSetting<T>(SettingDescriptor<T> setting)
        => _source is null ? setting.Default : _source.Settings.Get(setting);

    protected override void OnMouseDown(MouseButtonEventArgs e)
    {
        // When there is no valid texture, a left-click opens the same load or reload dialog
        // the toolbar uses instead of falling through to selection input.
        if (!(base.VisibleTexture is { IsAvailable: true }))
        {
            var owner = WPFUtils.GetWindowOwner();

            if (VisibleTexture is { } current)
                _source?.Requests.Replace(owner, current);
            else
                _source?.Requests.Add(owner);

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
        => Level is { } level
            ? ResourceLoadHint.For(_localization, ReloadableResourceType.Texture, base.VisibleTexture as LevelTexture, level.Settings)
            : string.Empty;
}
