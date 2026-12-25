#nullable enable

using System.Numerics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using TombEditor.Controls;
using TombEditor.Picks;
using TombEditor.Sessions;
using TombLib.Utils;
using TombLib.WPF;

namespace TombEditor.Features.DockableViews.TexturePanel;

/// <summary>
/// Main-panel specialization that paints the level-wide "default texture" hint on top of the
/// regular selection overlay.
/// </summary>
public sealed class MainTextureMapView : WpfTextureMapView
{
    private const float ContextMenuMaxTravelSquared = 16.0f;

    private static readonly Pen DefaultTexturePen = CreateFrozenPen(Color.FromArgb(230, 238, 150, 238), 2.0);

    private ICurrent<IPickService>? _picks;
    private ICurrent<LevelSettingsChoices>? _choices;

    public MainTextureMapView() : base(null)
    { }

    /// <summary>Lets the map read the settings and the open level from now on.</summary>
    /// <param name="source">What the map reads.</param>
    /// <param name="picks">Has the texture that the user picked.</param>
    /// <param name="choices">Stores the default texture in the level.</param>
    internal void Attach(TextureMapSource source, ICurrent<IPickService> picks, ICurrent<LevelSettingsChoices> choices)
    {
        _picks = picks;
        _choices = choices;
        Attach(source);
    }

    protected override void OnMouseUp(MouseButtonEventArgs e)
    {
        // Right-button-up with negligible travel opens the context menu instead of
        // committing a pan.
        if (e.ChangedButton == MouseButton.Right && _startPos.HasValue)
        {
            Point current = e.GetPosition(this);
            var travel = new Vector2((float)current.X, (float)current.Y) - _startPos.Value;

            if (travel.LengthSquared() <= ContextMenuMaxTravelSquared)
                ShowContextMenu();
        }

        base.OnMouseUp(e);
    }

    private void ShowContextMenu()
    {
        if (Level?.Settings is not { } settings || _picks is not { } picks || _choices is not { } choices)
            return;

        string setLabel = AppLocalization.Instance["TombEditor.MainTextureMap.SetAsDefaultTexture"];
        string clearLabel = AppLocalization.Instance["TombEditor.MainTextureMap.ClearDefaultTexture"];

        var menu = new ContextMenu { PlacementTarget = this };

        if (picks.Value.Texture != TextureArea.None)
        {
            var setDefault = new MenuItem { Header = setLabel };
            setDefault.Click += (_, _) =>
            {
                choices.Value.SetDefaultTexture(picks.Value.Texture);
                InvalidateVisual();
            };
            menu.Items.Add(setDefault);
        }

        if (settings.DefaultTexture != TextureArea.None)
        {
            var clearDefault = new MenuItem { Header = clearLabel };
            clearDefault.Click += (_, _) =>
            {
                choices.Value.SetDefaultTexture(TextureArea.None);
                InvalidateVisual();
            };
            menu.Items.Add(clearDefault);
        }

        if (menu.Items.Count > 0)
            menu.IsOpen = true;
    }

    protected override void OnPaintSelection(DrawingContext drawingContext)
    {
        base.OnPaintSelection(drawingContext);

        if (Level is not { } level)
            return;

        TextureArea defaultTexture = level.Settings.DefaultTexture;

        if (defaultTexture == TextureArea.None || defaultTexture.Texture is null)
            return;

        if (defaultTexture.Texture != base.VisibleTexture)
            return;

        Point p0 = ToVisualCoord(defaultTexture.TexCoord0);
        Point p1 = ToVisualCoord(defaultTexture.TexCoord1);
        Point p2 = ToVisualCoord(defaultTexture.TexCoord2);
        Point p3 = ToVisualCoord(defaultTexture.TexCoord3);

        var geometry = new StreamGeometry();

        using (var ctx = geometry.Open())
        {
            ctx.BeginFigure(p0, false, true);
            ctx.LineTo(p1, true, false);
            ctx.LineTo(p2, true, false);
            ctx.LineTo(p3, true, false);
        }

        geometry.Freeze();
        drawingContext.DrawGeometry(null, DefaultTexturePen, geometry);
    }

    private static Pen CreateFrozenPen(Color color, double thickness)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();

        var pen = new Pen(brush, thickness)
        {
            LineJoin = PenLineJoin.Round
        };

        pen.Freeze();
        return pen;
    }
}
