using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace DarkUI.WPF.CustomControls;

/// <summary>
/// A <see cref="Border"/> that can draw its top and left edges with one brush and its bottom and right edges with another, the two-tone
/// frame of the Classic theme. The edges lie inside the normal <see cref="Border.BorderThickness"/>, so measure and arrange are those of
/// <see cref="Border"/>. When neither edge brush draws anything, the control renders exactly like <see cref="Border"/> and uses
/// <see cref="Border.BorderBrush"/>.
/// </summary>
/// <remarks>
/// A brush that is <see langword="null"/>, or a <see cref="SolidColorBrush"/> that is fully transparent, counts as "no bevel". The flat
/// themes therefore leave both edge tokens transparent. When a bevel is drawn, <see cref="Border.BorderBrush"/> is not used, and a
/// non-zero <see cref="Border.CornerRadius"/> falls back to the plain border, because the bevel is defined for square corners only.
/// The bottom and right edges are drawn after the top and left edges, so the dark edge wins the two corners where the edges meet.
/// </remarks>
public class BevelBorder : Border
{
    /// <summary>Identifies the <see cref="LightEdgeBrush"/> dependency property.</summary>
    public static readonly DependencyProperty LightEdgeBrushProperty =
        DependencyProperty.Register(
            nameof(LightEdgeBrush),
            typeof(Brush),
            typeof(BevelBorder),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Identifies the <see cref="DarkEdgeBrush"/> dependency property.</summary>
    public static readonly DependencyProperty DarkEdgeBrushProperty =
        DependencyProperty.Register(
            nameof(DarkEdgeBrush),
            typeof(Brush),
            typeof(BevelBorder),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Identifies the <see cref="IsInverted"/> dependency property.</summary>
    public static readonly DependencyProperty IsInvertedProperty =
        DependencyProperty.Register(
            nameof(IsInverted),
            typeof(bool),
            typeof(BevelBorder),
            new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Gets or sets the brush of the top and left edges. It is the light edge of a raised bevel.</summary>
    public Brush? LightEdgeBrush
    {
        get => (Brush?)GetValue(LightEdgeBrushProperty);
        set => SetValue(LightEdgeBrushProperty, value);
    }

    /// <summary>Gets or sets the brush of the bottom and right edges. It is the dark edge of a raised bevel.</summary>
    public Brush? DarkEdgeBrush
    {
        get => (Brush?)GetValue(DarkEdgeBrushProperty);
        set => SetValue(DarkEdgeBrushProperty, value);
    }

    /// <summary>Gets or sets a value that says whether the two brushes swap sides, which makes the bevel sunken, as a pressed button shows it.</summary>
    public bool IsInverted
    {
        get => (bool)GetValue(IsInvertedProperty);
        set => SetValue(IsInvertedProperty, value);
    }

    /// <inheritdoc />
    protected override void OnRender(DrawingContext drawingContext)
    {
        Brush? topLeft = LightEdgeBrush;
        Brush? bottomRight = DarkEdgeBrush;

        if (IsInverted)
            (topLeft, bottomRight) = (bottomRight, topLeft);

        if (!Draws(topLeft))
            topLeft = null;

        if (!Draws(bottomRight))
            bottomRight = null;

        if ((topLeft is null && bottomRight is null) || HasRoundedCorners())
        {
            base.OnRender(drawingContext);

            return;
        }

        DrawBevel(drawingContext, topLeft, bottomRight);
    }

    private static bool Draws(Brush? brush)
        => brush is not null && brush.Opacity > 0.0 && brush is not SolidColorBrush { Color.A: 0 };

    private bool HasRoundedCorners()
    {
        var radius = CornerRadius;

        return radius.TopLeft > 0.0 || radius.TopRight > 0.0 || radius.BottomRight > 0.0 || radius.BottomLeft > 0.0;
    }

    // The rule of UIElement.RoundLayoutValue, which Border applies to its border thickness: whole pixels at 100 percent, nearest device pixel otherwise.
    private static double RoundToDevicePixel(double value, double scale)
        => Math.Abs(scale - 1.0) < 0.0001 ? Math.Round(value) : Math.Round(value * scale) / scale;

    private void DrawBevel(DrawingContext drawingContext, Brush? topLeft, Brush? bottomRight)
    {
        double width = RenderSize.Width;
        double height = RenderSize.Height;
        var border = BorderThickness;

        // With layout rounding the edges lie on whole device pixels, as Border draws its border, so that they stay crisp at 125, 150 and 175 percent.
        if (UseLayoutRounding)
        {
            var dpi = VisualTreeHelper.GetDpi(this);

            border = new Thickness(
                RoundToDevicePixel(border.Left, dpi.DpiScaleX),
                RoundToDevicePixel(border.Top, dpi.DpiScaleY),
                RoundToDevicePixel(border.Right, dpi.DpiScaleX),
                RoundToDevicePixel(border.Bottom, dpi.DpiScaleY));
        }

        double left = Math.Min(border.Left, width);
        double top = Math.Min(border.Top, height);
        double right = Math.Min(border.Right, width);
        double bottom = Math.Min(border.Bottom, height);

        // The background fills what lies inside the border, as Border draws it.
        if (Background is not null && width > left + right && height > top + bottom)
            drawingContext.DrawRectangle(Background, null, new Rect(left, top, width - left - right, height - top - bottom));

        if (topLeft is not null)
        {
            drawingContext.DrawRectangle(topLeft, null, new Rect(0.0, 0.0, width, top));
            drawingContext.DrawRectangle(topLeft, null, new Rect(0.0, 0.0, left, height));
        }

        if (bottomRight is not null)
        {
            drawingContext.DrawRectangle(bottomRight, null, new Rect(width - right, 0.0, right, height));
            drawingContext.DrawRectangle(bottomRight, null, new Rect(0.0, height - bottom, width, bottom));
        }
    }
}
