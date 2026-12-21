#nullable enable

using System.Windows.Media;
using TombLib.LevelData;
using TombLib.Wad;
using TombLib.WPF.Features.AnimatedTextures;

namespace WadTool.Controls;

/// <summary>
/// Wad Tool flavor of the WPF texture-map view for the animated-textures editor: same
/// configuration hooks as the shared <see cref="PanelTextureMap"/>, plus the animated-texture
/// set outlines of the wad whose sets the editor edits.
/// </summary>
public class WpfAnimatedTextureMapView : PanelTextureMap, IAnimatedTextureMap
{
    private readonly Wad2 _wad;

    /// <summary>Initializes a new instance of the <see cref="WpfAnimatedTextureMapView"/> class.</summary>
    /// <param name="wad">The wad whose animated texture sets the view outlines.</param>
    /// <param name="configuration">The configuration of the texture map.</param>
    public WpfAnimatedTextureMapView(Wad2 wad, Configuration configuration)
    {
        _wad = wad;
        Initialize(configuration);
    }

    protected override float MaxTextureSize => float.PositiveInfinity;
    protected override bool DrawTriangle => false;

    private AnimatedTextureSet? _selectedSet;
    public AnimatedTextureSet? SelectedSet
    {
        get => _selectedSet;
        set
        {
            _selectedSet = value;
            InvalidateVisual();
        }
    }

    protected override void OnPaintSelection(DrawingContext drawingContext)
    {
        AnimatedTextureSetsPainter.Paint(drawingContext, _wad.AnimatedTextureSets, _selectedSet, VisibleTexture, ToVisualCoord, VisualTreeHelper.GetDpi(this).PixelsPerDip);

        base.OnPaintSelection(drawingContext);
    }
}
