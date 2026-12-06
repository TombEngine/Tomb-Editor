using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace DarkUI.WPF.CustomControls;

/// <summary>
/// The one element that draws the chrome of a control template: the background, the bevel or the border, the state fill and the outline.
/// The single child is the content of the control.
/// </summary>
/// <remarks>
/// <para>
/// Measure and arrange are those of <see cref="Border"/>: the child lies inside <see cref="Border.BorderThickness"/> and
/// <see cref="Border.Padding"/>. With no bevel, no overlay and no outline the control renders exactly like <see cref="Border"/>.
/// Everything else is drawn inside the bounds of the control, so no layer takes layout space. All of it reads the one
/// <see cref="Border.CornerRadius"/>, so the background, the state fill and the outline cannot drift apart.
/// </para>
/// <para>
/// Layers, bottom to top: the background and the border or bevel, the state fill (<see cref="OverlayBrush"/>), the content, and the
/// outline (<see cref="OutlineBrush"/>), which is drawn after the content, as a CSS outline is, so that content that reaches the edge
/// cannot hide it. The outline lives in a visual child that is created when an outline is first drawn; it has no size and is not hit testable.
/// </para>
/// <para>
/// The state fill is a brush, which a trigger swaps. With a non-zero <see cref="TransitionDuration"/> a swap fades from the previous brush
/// to the new one inside the control, so a template needs no storyboard and no shared brush is ever changed. A brush that is
/// <see langword="null"/>, or a <see cref="SolidColorBrush"/> that is fully transparent, draws nothing. The whole area of the control is
/// hit testable, like the control that it is the template of.
/// </para>
/// <para>
/// A bevel is drawn when <see cref="BevelStyle"/> is not <see cref="CustomControls.BevelStyle.None"/>, an edge brush draws something and
/// <see cref="Border.CornerRadius"/> is zero: the bevel is for square corners only. In every other case <see cref="Border.BorderBrush"/> is used.
/// The bottom and right edges are drawn after the top and left edges, so the dark edge wins the two corners where the edges meet.
/// With layout rounding, every thickness lies on whole device pixels, as <see cref="Border"/> draws its border.
/// </para>
/// </remarks>
public class ControlChrome : Border
{
    private const double TransitionFrameMilliseconds = 15.0;

    /// <summary>Identifies the <see cref="BevelStyle"/> dependency property. It is an attached property, so that a style of the templated control can set it.</summary>
    public static readonly DependencyProperty BevelStyleProperty =
        DependencyProperty.RegisterAttached(
            "BevelStyle",
            typeof(BevelStyle),
            typeof(ControlChrome),
            new FrameworkPropertyMetadata(BevelStyle.Raised, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Identifies the <see cref="LightEdgeBrush"/> dependency property.</summary>
    public static readonly DependencyProperty LightEdgeBrushProperty =
        DependencyProperty.Register(
            nameof(LightEdgeBrush),
            typeof(Brush),
            typeof(ControlChrome),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Identifies the <see cref="DarkEdgeBrush"/> dependency property.</summary>
    public static readonly DependencyProperty DarkEdgeBrushProperty =
        DependencyProperty.Register(
            nameof(DarkEdgeBrush),
            typeof(Brush),
            typeof(ControlChrome),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Identifies the <see cref="Shape"/> dependency property.</summary>
    public static readonly DependencyProperty ShapeProperty =
        DependencyProperty.Register(
            nameof(Shape),
            typeof(ChromeShape),
            typeof(ControlChrome),
            new FrameworkPropertyMetadata(ChromeShape.Rectangle, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Identifies the <see cref="BorderOpacity"/> dependency property.</summary>
    public static readonly DependencyProperty BorderOpacityProperty =
        DependencyProperty.Register(
            nameof(BorderOpacity),
            typeof(double),
            typeof(ControlChrome),
            new FrameworkPropertyMetadata(1.0, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Identifies the <see cref="BackgroundUnderBorder"/> dependency property.</summary>
    public static readonly DependencyProperty BackgroundUnderBorderProperty =
        DependencyProperty.Register(
            nameof(BackgroundUnderBorder),
            typeof(bool),
            typeof(ControlChrome),
            new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Identifies the <see cref="OverlayBrush"/> dependency property.</summary>
    public static readonly DependencyProperty OverlayBrushProperty =
        DependencyProperty.Register(
            nameof(OverlayBrush),
            typeof(Brush),
            typeof(ControlChrome),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender, OnOverlayBrushChanged));

    /// <summary>Identifies the <see cref="OutlineBrush"/> dependency property.</summary>
    public static readonly DependencyProperty OutlineBrushProperty =
        DependencyProperty.Register(
            nameof(OutlineBrush),
            typeof(Brush),
            typeof(ControlChrome),
            new FrameworkPropertyMetadata(null, OnOutlineChanged));

    /// <summary>Identifies the <see cref="OutlineThickness"/> dependency property.</summary>
    public static readonly DependencyProperty OutlineThicknessProperty =
        DependencyProperty.Register(
            nameof(OutlineThickness),
            typeof(Thickness),
            typeof(ControlChrome),
            new FrameworkPropertyMetadata(new Thickness(1.0), OnOutlineChanged));

    /// <summary>Identifies the <see cref="OutlineStyle"/> dependency property.</summary>
    public static readonly DependencyProperty OutlineStyleProperty =
        DependencyProperty.Register(
            nameof(OutlineStyle),
            typeof(OutlineStyle),
            typeof(ControlChrome),
            new FrameworkPropertyMetadata(OutlineStyle.Solid, OnOutlineChanged));

    /// <summary>Identifies the <see cref="OutlineOpacity"/> dependency property.</summary>
    public static readonly DependencyProperty OutlineOpacityProperty =
        DependencyProperty.Register(
            nameof(OutlineOpacity),
            typeof(double),
            typeof(ControlChrome),
            new FrameworkPropertyMetadata(1.0, OnOutlineChanged));

    /// <summary>Identifies the <see cref="TransitionDuration"/> dependency property.</summary>
    public static readonly DependencyProperty TransitionDurationProperty =
        DependencyProperty.Register(
            nameof(TransitionDuration),
            typeof(TimeSpan),
            typeof(ControlChrome),
            new FrameworkPropertyMetadata(TimeSpan.Zero));

    /// <summary>Identifies the <see cref="TransitionProgress"/> dependency property.</summary>
    public static readonly DependencyProperty TransitionProgressProperty =
        DependencyProperty.Register(
            nameof(TransitionProgress),
            typeof(double),
            typeof(ControlChrome),
            new FrameworkPropertyMetadata(1.0, FrameworkPropertyMetadataOptions.AffectsRender));

    private OutlineLayer? _outlineLayer;
    private DispatcherTimer? _transitionTimer;
    private Brush? _previousOverlay;
    private long _transitionStart;

    /// <summary>Gets or sets the bevel of the frame. A raised bevel is the default, and it draws nothing while the two edge brushes draw nothing.</summary>
    public BevelStyle BevelStyle
    {
        get => (BevelStyle)GetValue(BevelStyleProperty);
        set => SetValue(BevelStyleProperty, value);
    }

    /// <summary>Gets or sets the shape of the frame. An ellipse fills the bounds and ignores <see cref="Border.CornerRadius"/>; the overlay and the outline follow it.</summary>
    public ChromeShape Shape
    {
        get => (ChromeShape)GetValue(ShapeProperty);
        set => SetValue(ShapeProperty, value);
    }

    /// <summary>
    /// Gets or sets the opacity of the border or the bevel edges, from <c>0.0</c> to <c>1.0</c>. The background and the content keep their own
    /// opacity, so a disabled control can dim its frame over a fill that stays whole.
    /// </summary>
    public double BorderOpacity
    {
        get => (double)GetValue(BorderOpacityProperty);
        set => SetValue(BorderOpacityProperty, value);
    }

    /// <summary>
    /// Gets or sets a value that says whether <see cref="Border.Background"/> fills the area below the border as well, as a CSS background does,
    /// instead of only what lies inside the border, as <see cref="Border"/> draws it.
    /// </summary>
    public bool BackgroundUnderBorder
    {
        get => (bool)GetValue(BackgroundUnderBorderProperty);
        set => SetValue(BackgroundUnderBorderProperty, value);
    }

    /// <summary>Gets or sets the brush of the top and left edges of a raised bevel.</summary>
    public Brush? LightEdgeBrush
    {
        get => (Brush?)GetValue(LightEdgeBrushProperty);
        set => SetValue(LightEdgeBrushProperty, value);
    }

    /// <summary>Gets or sets the brush of the bottom and right edges of a raised bevel.</summary>
    public Brush? DarkEdgeBrush
    {
        get => (Brush?)GetValue(DarkEdgeBrushProperty);
        set => SetValue(DarkEdgeBrushProperty, value);
    }

    /// <summary>
    /// Gets or sets the state fill, drawn over the background inside the border and clipped to the same rounded shape. It is
    /// <see langword="null"/> at rest, and a translucent brush while the control is hovered, pressed or checked.
    /// </summary>
    public Brush? OverlayBrush
    {
        get => (Brush?)GetValue(OverlayBrushProperty);
        set => SetValue(OverlayBrushProperty, value);
    }

    /// <summary>Gets or sets the brush of the outline, drawn above the content over the outer edge of the control. It takes no layout space.</summary>
    public Brush? OutlineBrush
    {
        get => (Brush?)GetValue(OutlineBrushProperty);
        set => SetValue(OutlineBrushProperty, value);
    }

    /// <summary>Gets or sets the thickness of the outline. A dashed or dotted outline uses the largest of the four sides.</summary>
    public Thickness OutlineThickness
    {
        get => (Thickness)GetValue(OutlineThicknessProperty);
        set => SetValue(OutlineThicknessProperty, value);
    }

    /// <summary>Gets or sets the line style of the outline.</summary>
    public OutlineStyle OutlineStyle
    {
        get => (OutlineStyle)GetValue(OutlineStyleProperty);
        set => SetValue(OutlineStyleProperty, value);
    }

    /// <summary>Gets or sets the opacity of the outline, from <c>0.0</c> to <c>1.0</c>; a disabled control dims its outline with its content.</summary>
    public double OutlineOpacity
    {
        get => (double)GetValue(OutlineOpacityProperty);
        set => SetValue(OutlineOpacityProperty, value);
    }

    /// <summary>
    /// Gets or sets the time that a change of <see cref="OverlayBrush"/> takes to fade from the previous brush to the new one. Zero, the
    /// default, switches at once. The fade starts only on a control that has been arranged.
    /// </summary>
    public TimeSpan TransitionDuration
    {
        get => (TimeSpan)GetValue(TransitionDurationProperty);
        set => SetValue(TransitionDurationProperty, value);
    }

    /// <summary>
    /// Gets or sets how far a state transition has come, from <c>0.0</c> (the previous <see cref="OverlayBrush"/>) to <c>1.0</c> (the current
    /// one). The control drives it while a transition runs and leaves it at <c>1.0</c> otherwise; setting it by hand shows one frame of a transition.
    /// </summary>
    public double TransitionProgress
    {
        get => (double)GetValue(TransitionProgressProperty);
        set => SetValue(TransitionProgressProperty, value);
    }

    /// <inheritdoc />
    protected override int VisualChildrenCount
        => base.VisualChildrenCount + (_outlineLayer is null ? 0 : 1);

    /// <summary>Gets the bevel style of an element; the template of a control binds it to the chrome, and a style of the control sets it.</summary>
    /// <param name="element">The element.</param>
    /// <returns>The bevel style.</returns>
    public static BevelStyle GetBevelStyle(DependencyObject element)
        => (BevelStyle)element.GetValue(BevelStyleProperty);

    /// <summary>Sets the bevel style of an element. A flat style of a button sets <see cref="CustomControls.BevelStyle.None"/>.</summary>
    /// <param name="element">The element.</param>
    /// <param name="value">The bevel style.</param>
    public static void SetBevelStyle(DependencyObject element, BevelStyle value)
        => element.SetValue(BevelStyleProperty, value);

    /// <inheritdoc />
    protected override Visual GetVisualChild(int index)
    {
        if (_outlineLayer is not null && index == base.VisualChildrenCount)
            return _outlineLayer;

        return base.GetVisualChild(index);
    }

    /// <inheritdoc />
    protected override void OnVisualChildrenChanged(DependencyObject visualAdded, DependencyObject visualRemoved)
    {
        base.OnVisualChildrenChanged(visualAdded, visualRemoved);

        // The outline lies above the content, so it is the last visual child, also when the content is set after the first outline.
        if (_outlineLayer is not null && ReferenceEquals(visualAdded, Child))
        {
            RemoveVisualChild(_outlineLayer);
            AddVisualChild(_outlineLayer);
        }
    }

    /// <inheritdoc />
    protected override Size MeasureOverride(Size constraint)
    {
        _outlineLayer?.Measure(default);

        return base.MeasureOverride(constraint);
    }

    /// <inheritdoc />
    protected override Size ArrangeOverride(Size finalSize)
    {
        Size size = base.ArrangeOverride(finalSize);

        _outlineLayer?.Arrange(new Rect(size));

        return size;
    }

    /// <inheritdoc />
    protected override HitTestResult? HitTestCore(PointHitTestParameters hitTestParameters)
        => new Rect(RenderSize).Contains(hitTestParameters.HitPoint) ? new PointHitTestResult(this, hitTestParameters.HitPoint) : null;

    /// <inheritdoc />
    protected override void OnRender(DrawingContext drawingContext)
    {
        (Brush? topLeft, Brush? bottomRight) = GetEdges();

        if (UsesOwnFrame)
            DrawFrame(drawingContext, topLeft, bottomRight);
        else if ((topLeft is null && bottomRight is null) || HasRoundedCorners())
            base.OnRender(drawingContext);
        else
            DrawBevel(drawingContext, topLeft, bottomRight);

        DrawOverlay(drawingContext);

        _outlineLayer?.InvalidateVisual();
    }

    private static bool Draws(Brush? brush)
        => brush is not null && brush.Opacity > 0.0 && brush is not SolidColorBrush { Color.A: 0 };

    // The rule of UIElement.RoundLayoutValue, which Border applies to its border thickness: whole pixels at 100 percent, nearest device pixel otherwise.
    private static double RoundToDevicePixel(double value, double scale)
        => Math.Abs(scale - 1.0) < 0.0001 ? Math.Round(value) : Math.Round(value * scale) / scale;

    private static void OnOverlayBrushChanged(DependencyObject sender, DependencyPropertyChangedEventArgs e)
        => ((ControlChrome)sender).BeginTransition(e.OldValue as Brush);

    private static void OnOutlineChanged(DependencyObject sender, DependencyPropertyChangedEventArgs e)
        => ((ControlChrome)sender).UpdateOutlineLayer();

    // Border fills its background inside the border, with the radius of the middle of the border less half of the border thickness.
    private static Corners GetInnerCorners(CornerRadius radius, Thickness border)
        => new(
            new Vector(Math.Max(0.0, radius.TopLeft - (border.Left / 2.0)), Math.Max(0.0, radius.TopLeft - (border.Top / 2.0))),
            new Vector(Math.Max(0.0, radius.TopRight - (border.Right / 2.0)), Math.Max(0.0, radius.TopRight - (border.Top / 2.0))),
            new Vector(Math.Max(0.0, radius.BottomRight - (border.Right / 2.0)), Math.Max(0.0, radius.BottomRight - (border.Bottom / 2.0))),
            new Vector(Math.Max(0.0, radius.BottomLeft - (border.Left / 2.0)), Math.Max(0.0, radius.BottomLeft - (border.Bottom / 2.0))));

    // The outer edge lies half of the border thickness further out than the radius of a rounded corner.
    private static Corners GetOuterCorners(CornerRadius radius, Thickness border)
        => new(
            radius.TopLeft > 0.0 ? new Vector(radius.TopLeft + (border.Left / 2.0), radius.TopLeft + (border.Top / 2.0)) : default,
            radius.TopRight > 0.0 ? new Vector(radius.TopRight + (border.Right / 2.0), radius.TopRight + (border.Top / 2.0)) : default,
            radius.BottomRight > 0.0 ? new Vector(radius.BottomRight + (border.Right / 2.0), radius.BottomRight + (border.Bottom / 2.0)) : default,
            radius.BottomLeft > 0.0 ? new Vector(radius.BottomLeft + (border.Left / 2.0), radius.BottomLeft + (border.Bottom / 2.0)) : default);

    private static Vector Shrink(Vector radius, double x, double y)
        => new(Math.Max(0.0, radius.X - x), Math.Max(0.0, radius.Y - y));

    private static bool IsEmpty(Thickness thickness)
        => thickness.Left <= 0.0 && thickness.Top <= 0.0 && thickness.Right <= 0.0 && thickness.Bottom <= 0.0;

    private static void AddFigure(StreamGeometryContext context, Rect rect, Corners corners)
    {
        double left = rect.Left;
        double top = rect.Top;
        double right = rect.Right;
        double bottom = rect.Bottom;

        context.BeginFigure(new Point(left + corners.TopLeft.X, top), true, true);
        context.LineTo(new Point(right - corners.TopRight.X, top), true, false);
        ArcTo(context, new Point(right, top + corners.TopRight.Y), corners.TopRight);
        context.LineTo(new Point(right, bottom - corners.BottomRight.Y), true, false);
        ArcTo(context, new Point(right - corners.BottomRight.X, bottom), corners.BottomRight);
        context.LineTo(new Point(left + corners.BottomLeft.X, bottom), true, false);
        ArcTo(context, new Point(left, bottom - corners.BottomLeft.Y), corners.BottomLeft);
        context.LineTo(new Point(left, top + corners.TopLeft.Y), true, false);
        ArcTo(context, new Point(left + corners.TopLeft.X, top), corners.TopLeft);
    }

    private static void ArcTo(StreamGeometryContext context, Point point, Vector radius)
    {
        if (radius.X > 0.0 && radius.Y > 0.0)
            context.ArcTo(point, new Size(radius.X, radius.Y), 0.0, false, SweepDirection.Clockwise, true, false);
    }

    private static Geometry CreateGeometry(Rect rect, Corners corners)
    {
        var geometry = new StreamGeometry();

        using (StreamGeometryContext context = geometry.Open())
        {
            AddFigure(context, rect, corners);
        }

        geometry.Freeze();

        return geometry;
    }

    private static void DrawOverlayLayer(DrawingContext drawingContext, Brush? brush, double opacity, Rect inner, Geometry? geometry)
    {
        if (!Draws(brush) || opacity <= 0.0)
            return;

        drawingContext.PushOpacity(opacity);

        if (geometry is null)
            drawingContext.DrawRectangle(brush, null, inner);
        else
            drawingContext.DrawGeometry(brush, null, geometry);

        drawingContext.Pop();
    }

    // The thickness of a border or an outline as it is drawn: on whole device pixels with layout rounding.
    private Thickness Snap(Thickness thickness)
    {
        if (!UseLayoutRounding)
            return thickness;

        var dpi = VisualTreeHelper.GetDpi(this);

        return new Thickness(
            RoundToDevicePixel(thickness.Left, dpi.DpiScaleX),
            RoundToDevicePixel(thickness.Top, dpi.DpiScaleY),
            RoundToDevicePixel(thickness.Right, dpi.DpiScaleX),
            RoundToDevicePixel(thickness.Bottom, dpi.DpiScaleY));
    }

    private (Brush? TopLeft, Brush? BottomRight) GetEdges()
    {
        Brush? topLeft = LightEdgeBrush;
        Brush? bottomRight = DarkEdgeBrush;

        if (BevelStyle == BevelStyle.None)
            return (null, null);

        if (BevelStyle == BevelStyle.Sunken)
            (topLeft, bottomRight) = (bottomRight, topLeft);

        return (Draws(topLeft) ? topLeft : null, Draws(bottomRight) ? bottomRight : null);
    }

    // An ellipse, a background below the border and a dimmed border are drawn here; every other frame is drawn by Border or by DrawBevel.
    private bool UsesOwnFrame
        => Shape == ChromeShape.Ellipse || BackgroundUnderBorder || BorderOpacity < 1.0;

    private bool HasRoundedCorners()
    {
        var radius = CornerRadius;

        return radius.TopLeft > 0.0 || radius.TopRight > 0.0 || radius.BottomRight > 0.0 || radius.BottomLeft > 0.0;
    }

    // The corners of the outer edge: an ellipse takes half of the size, a rectangle the radius of the middle of the border plus half of it.
    private Corners GetOuterCorners(Thickness border)
        => Shape == ChromeShape.Ellipse
            ? new Corners(
                new Vector(RenderSize.Width / 2.0, RenderSize.Height / 2.0),
                new Vector(RenderSize.Width / 2.0, RenderSize.Height / 2.0),
                new Vector(RenderSize.Width / 2.0, RenderSize.Height / 2.0),
                new Vector(RenderSize.Width / 2.0, RenderSize.Height / 2.0))
            : GetOuterCorners(CornerRadius, border);

    // The corners of the area inside the border, where the background and the state fill lie.
    private Corners GetInnerCorners(Thickness border)
    {
        if (Shape != ChromeShape.Ellipse)
            return GetInnerCorners(CornerRadius, border);

        Corners outer = GetOuterCorners(border);

        return new Corners(
            Shrink(outer.TopLeft, border.Left, border.Top),
            Shrink(outer.TopRight, border.Right, border.Top),
            Shrink(outer.BottomRight, border.Right, border.Bottom),
            Shrink(outer.BottomLeft, border.Left, border.Bottom));
    }

    private void DrawFrame(DrawingContext drawingContext, Brush? topLeft, Brush? bottomRight)
    {
        double width = RenderSize.Width;
        double height = RenderSize.Height;
        var border = Snap(BorderThickness);
        var full = new Rect(0.0, 0.0, width, height);
        var inner = new Rect(border.Left, border.Top, Math.Max(0.0, width - border.Left - border.Right), Math.Max(0.0, height - border.Top - border.Bottom));
        bool ellipse = Shape == ChromeShape.Ellipse;
        Corners outerCorners = GetOuterCorners(border);
        Corners innerCorners = GetInnerCorners(border);
        double opacity = Math.Clamp(BorderOpacity, 0.0, 1.0);

        // The background lies inside the border, or under it as well.
        Rect fill = BackgroundUnderBorder ? full : inner;
        Corners fillCorners = BackgroundUnderBorder ? outerCorners : innerCorners;

        if (Background is not null && fill.Width > 0.0 && fill.Height > 0.0)
        {
            if (ellipse)
                drawingContext.DrawGeometry(Background, null, new EllipseGeometry(fill));
            else if (fillCorners.IsSquare)
                drawingContext.DrawRectangle(Background, null, fill);
            else
                drawingContext.DrawGeometry(Background, null, CreateGeometry(fill, fillCorners));
        }

        if (opacity <= 0.0)
            return;

        if (opacity < 1.0)
            drawingContext.PushOpacity(opacity);

        if (!ellipse && outerCorners.IsSquare && (topLeft is not null || bottomRight is not null))
            DrawBevelEdges(drawingContext, topLeft, bottomRight, border);
        else if (Draws(BorderBrush) && !IsEmpty(border))
            DrawRing(drawingContext, BorderBrush, full, outerCorners, inner, innerCorners);

        if (opacity < 1.0)
            drawingContext.Pop();
    }

    private static void DrawRing(DrawingContext drawingContext, Brush? brush, Rect outer, Corners outerCorners, Rect inner, Corners innerCorners)
    {
        var ring = new StreamGeometry { FillRule = FillRule.EvenOdd };

        using (StreamGeometryContext context = ring.Open())
        {
            AddFigure(context, outer, outerCorners);
            AddFigure(context, inner, innerCorners);
        }

        ring.Freeze();
        drawingContext.DrawGeometry(brush, null, ring);
    }

    private void DrawBevel(DrawingContext drawingContext, Brush? topLeft, Brush? bottomRight)
    {
        double width = RenderSize.Width;
        double height = RenderSize.Height;
        var border = Snap(BorderThickness);

        double left = Math.Min(border.Left, width);
        double top = Math.Min(border.Top, height);
        double right = Math.Min(border.Right, width);
        double bottom = Math.Min(border.Bottom, height);

        // The background fills what lies inside the border, as Border draws it.
        if (Background is not null && width > left + right && height > top + bottom)
            drawingContext.DrawRectangle(Background, null, new Rect(left, top, width - left - right, height - top - bottom));

        DrawBevelEdges(drawingContext, topLeft, bottomRight, border);
    }

    private void DrawBevelEdges(DrawingContext drawingContext, Brush? topLeft, Brush? bottomRight, Thickness border)
    {
        double width = RenderSize.Width;
        double height = RenderSize.Height;

        double left = Math.Min(border.Left, width);
        double top = Math.Min(border.Top, height);
        double right = Math.Min(border.Right, width);
        double bottom = Math.Min(border.Bottom, height);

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

    private void DrawOverlay(DrawingContext drawingContext)
    {
        double progress = Math.Clamp(TransitionProgress, 0.0, 1.0);
        bool fading = progress < 1.0;

        if (!Draws(OverlayBrush) && !(fading && Draws(_previousOverlay)))
            return;

        var border = Snap(BorderThickness);
        var inner = new Rect(border.Left, border.Top, RenderSize.Width - border.Left - border.Right, RenderSize.Height - border.Top - border.Bottom);

        if (inner.Width <= 0.0 || inner.Height <= 0.0)
            return;

        Corners corners = GetInnerCorners(border);
        Geometry? geometry = corners.IsSquare ? null : CreateGeometry(inner, corners);

        if (fading)
        {
            DrawOverlayLayer(drawingContext, _previousOverlay, 1.0 - progress, inner, geometry);
            DrawOverlayLayer(drawingContext, OverlayBrush, progress, inner, geometry);
        }
        else
        {
            DrawOverlayLayer(drawingContext, OverlayBrush, 1.0, inner, geometry);
        }
    }

    private void BeginTransition(Brush? previous)
    {
        StopTransition();

        // A control that has not been arranged yet takes its brushes at once, as it does while its template is applied.
        if (TransitionDuration <= TimeSpan.Zero || ActualWidth <= 0.0 || ActualHeight <= 0.0)
            return;

        _previousOverlay = previous;
        _transitionStart = Stopwatch.GetTimestamp();
        TransitionProgress = 0.0;

        _transitionTimer = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(TransitionFrameMilliseconds) };
        _transitionTimer.Tick += OnTransitionTick;
        _transitionTimer.Start();
    }

    private void OnTransitionTick(object? sender, EventArgs e)
    {
        double elapsed = Stopwatch.GetElapsedTime(_transitionStart).TotalMilliseconds;
        double duration = TransitionDuration.TotalMilliseconds;

        if (duration <= 0.0 || elapsed >= duration)
            StopTransition();
        else
            TransitionProgress = elapsed / duration;
    }

    private void StopTransition()
    {
        if (_transitionTimer is not null)
        {
            _transitionTimer.Stop();
            _transitionTimer.Tick -= OnTransitionTick;
            _transitionTimer = null;
        }

        _previousOverlay = null;

        if (TransitionProgress < 1.0)
            TransitionProgress = 1.0;
    }

    private void UpdateOutlineLayer()
    {
        if (_outlineLayer is null)
        {
            if (!Draws(OutlineBrush) || IsEmpty(OutlineThickness))
                return;

            _outlineLayer = new OutlineLayer(this);

            AddVisualChild(_outlineLayer);
            _outlineLayer.Measure(default);
            _outlineLayer.Arrange(new Rect(RenderSize));
        }

        _outlineLayer.InvalidateVisual();
    }

    private void RenderOutline(DrawingContext drawingContext)
    {
        Brush? brush = OutlineBrush;
        double opacity = Math.Clamp(OutlineOpacity, 0.0, 1.0);
        var thickness = Snap(OutlineThickness);

        if (!Draws(brush) || opacity <= 0.0 || IsEmpty(thickness))
            return;

        double width = RenderSize.Width;
        double height = RenderSize.Height;
        Corners outerCorners = GetOuterCorners(Snap(BorderThickness));

        if (opacity < 1.0)
            drawingContext.PushOpacity(opacity);

        if (OutlineStyle == OutlineStyle.Solid)
        {
            var inner = new Rect(thickness.Left, thickness.Top, Math.Max(0.0, width - thickness.Left - thickness.Right), Math.Max(0.0, height - thickness.Top - thickness.Bottom));
            var innerCorners = new Corners(
                Shrink(outerCorners.TopLeft, thickness.Left, thickness.Top),
                Shrink(outerCorners.TopRight, thickness.Right, thickness.Top),
                Shrink(outerCorners.BottomRight, thickness.Right, thickness.Bottom),
                Shrink(outerCorners.BottomLeft, thickness.Left, thickness.Bottom));

            var ring = new StreamGeometry { FillRule = FillRule.EvenOdd };

            using (StreamGeometryContext context = ring.Open())
            {
                AddFigure(context, new Rect(0.0, 0.0, width, height), outerCorners);
                AddFigure(context, inner, innerCorners);
            }

            ring.Freeze();
            drawingContext.DrawGeometry(brush, null, ring);
        }
        else
        {
            // The line lies on the middle of the outline band; the dash lengths are in units of the line thickness.
            double line = Math.Max(Math.Max(thickness.Left, thickness.Right), Math.Max(thickness.Top, thickness.Bottom));
            var middle = new Rect(line / 2.0, line / 2.0, Math.Max(0.0, width - line), Math.Max(0.0, height - line));
            var middleCorners = new Corners(
                Shrink(outerCorners.TopLeft, line / 2.0, line / 2.0),
                Shrink(outerCorners.TopRight, line / 2.0, line / 2.0),
                Shrink(outerCorners.BottomRight, line / 2.0, line / 2.0),
                Shrink(outerCorners.BottomLeft, line / 2.0, line / 2.0));

            // A line of an odd number of device pixels starts on the middle of a pixel, so the pattern is moved half a unit to put its edges on pixel edges.
            double offset = Math.Round(line * VisualTreeHelper.GetDpi(this).DpiScaleX) % 2.0 == 1.0 ? 0.5 : 0.0;
            var dashes = OutlineStyle == OutlineStyle.Dashed ? new DashStyle([3.0, 2.0], offset) : new DashStyle([1.0, 1.0], offset);
            var pen = new Pen(brush, line) { DashStyle = dashes, DashCap = PenLineCap.Flat };

            drawingContext.DrawGeometry(null, pen, CreateGeometry(middle, middleCorners));
        }

        if (opacity < 1.0)
            drawingContext.Pop();
    }

    private readonly record struct Corners(Vector TopLeft, Vector TopRight, Vector BottomRight, Vector BottomLeft)
    {
        public bool IsSquare
            => TopLeft == default && TopRight == default && BottomRight == default && BottomLeft == default;
    }

    // The outline is a visual child of its own, after the content, so that it is drawn above it. It has no size and is not hit testable.
    private sealed class OutlineLayer : FrameworkElement
    {
        private readonly ControlChrome _owner;

        public OutlineLayer(ControlChrome owner)
        {
            _owner = owner;

            IsHitTestVisible = false;
            Focusable = false;
        }

        protected override Size MeasureOverride(Size availableSize)
            => default;

        protected override void OnRender(DrawingContext drawingContext)
            => _owner.RenderOutline(drawingContext);
    }
}
