#nullable enable

using DarkUI.WPF;
using System;
using System.Numerics;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using TombLib.Types;

namespace WadTool.Controls;

/// <summary>
/// Renders a blend curve with two draggable handles. Double-clicking an empty spot resets
/// the curve to linear. <see cref="Value"/> shares the caller's <see cref="BezierCurve2"/>
/// instance and mutates it in place while dragging.
/// </summary>
public class BezierCurveEditor : FrameworkElement
{
    private const double HandleRadius = 6.0;
    private const double HandleOutlineRadius = 9.0;

    public event EventHandler? ValueChanged;

    /// <summary>Raised before every change that the user makes to the curve, also before each move of a drag.</summary>
    public event EventHandler? ValueChanging;

    /// <summary>Raised after a handle was let go.</summary>
    public event EventHandler? DragEnded;

    // The graph keeps this distance to the border, so a handle in a corner of the graph is whole and can be grabbed.
    private const double GraphMargin = HandleRadius + 3.0;

    private static readonly Vector2 s_linearStartHandle = new(1.0f / 3.0f);
    private static readonly Vector2 s_linearEndHandle = new(2.0f / 3.0f);

    private BezierCurve2 _bezierCurve = BezierCurve2.Linear.Clone();
    private int _selectedPoint = -1;
    private bool _isDragging;

    public BezierCurve2 Value
    {
        get => _bezierCurve;
        set
        {
            _bezierCurve = value ?? BezierCurve2.Linear.Clone();
            UpdateUI();
        }
    }

    public BezierCurveEditor()
    {
        // WPF draws past the bounds of an element unless it is told not to, and a file can hold a handle outside of the graph.
        ClipToBounds = true;

        IsEnabledChanged += (_, _) => InvalidateVisual();

        // The editor redraws on a change of the theme only while it is in a window.
        _ = ThemeTokens.WhenChanged(this, InvalidateVisual);
    }

    /// <summary>Redraws after the curve was mutated externally (e.g. a preset was applied).</summary>
    public void UpdateUI() => InvalidateVisual();

    /// <summary>Gets the area of the graph, whose corners are the start and the end of the curve.</summary>
    private Rect Graph
        => new(GraphMargin, GraphMargin, Math.Max(ActualWidth - (GraphMargin * 2.0), 1.0), Math.Max(ActualHeight - (GraphMargin * 2.0), 1.0));

    private bool IsLinear
        => _bezierCurve.StartHandle == _bezierCurve.Start && _bezierCurve.EndHandle == _bezierCurve.End;

    private Vector2 TransformToBezier(Point point)
        => new((float)((point.X - Graph.Left) / Graph.Width), (float)((Graph.Bottom - point.Y) / Graph.Height));

    private Point TransformToScreen(Vector2 point)
        => new(Graph.Left + (point.X * Graph.Width), Graph.Bottom - (point.Y * Graph.Height));

    /// <summary>
    /// Screen positions of the four control points. For an exactly linear curve the handles sit
    /// on the corners, so they are displayed at 1/3 and 2/3 of the diagonal to stay grabbable
    /// (same behavior as the control). A handle that is dragged is shown where it is.
    /// </summary>
    internal Point[] GetScreenPoints()
    {
        bool showsHandlesAway = IsLinear && !_isDragging;

        return
        [
            TransformToScreen(_bezierCurve.Start),
            TransformToScreen(showsHandlesAway ? s_linearStartHandle : _bezierCurve.StartHandle),
            TransformToScreen(showsHandlesAway ? s_linearEndHandle : _bezierCurve.EndHandle),
            TransformToScreen(_bezierCurve.End)
        ];
    }

    private int HitTestHandle(Point position)
    {
        Point[] points = GetScreenPoints();

        for (int i = 1; i < 3; i++)
        {
            if (Math.Abs(position.X - points[i].X) < HandleOutlineRadius * 2 &&
                Math.Abs(position.Y - points[i].Y) < HandleOutlineRadius * 2)
                return i;
        }

        return -1;
    }

    protected override void OnRender(DrawingContext drawingContext)
    {
        base.OnRender(drawingContext);

        double w = ActualWidth, h = ActualHeight;
        if (w <= 0 || h <= 0)
            return;

        Color background = ThemeTokens.Color("Color_Surface", this);
        Color lightBorder = ThemeTokens.Color("Color_Border", this);
        Color disabled = ThemeTokens.Color("Color_Control_Background_Disabled", this);
        Color curveColor = IsEnabled ? ThemeTokens.Color("Color_Border_Strong", this) : disabled;
        Color handleLine = IsEnabled ? ThemeTokens.Color("Color_Text_Muted", this) : disabled;

        var backgroundBrush = new SolidColorBrush(background);
        backgroundBrush.Freeze();
        drawingContext.DrawRectangle(backgroundBrush, null, new Rect(0, 0, w, h));

        Point[] points = GetScreenPoints();

        var curveGeometry = new StreamGeometry();
        using (StreamGeometryContext context = curveGeometry.Open())
        {
            context.BeginFigure(points[0], isFilled: false, isClosed: false);
            context.BezierTo(points[1], points[2], points[3], isStroked: true, isSmoothJoin: true);
        }
        curveGeometry.Freeze();

        var curvePen = new Pen(new SolidColorBrush(curveColor), 2.0);
        curvePen.Freeze();
        drawingContext.DrawGeometry(null, curvePen, curveGeometry);

        var handleLinePen = new Pen(new SolidColorBrush(handleLine), 1.0);
        handleLinePen.Freeze();
        drawingContext.DrawLine(handleLinePen, points[0], points[1]);
        drawingContext.DrawLine(handleLinePen, points[3], points[2]);

        var outlineBrush = new SolidColorBrush(background);
        outlineBrush.Freeze();

        for (int i = 1; i < 3; i++)
        {
            drawingContext.DrawEllipse(outlineBrush, null, points[i], HandleOutlineRadius, HandleOutlineRadius);

            Color handleColor = !IsEnabled ? disabled : (i == _selectedPoint ? curveColor : handleLine);
            var handleBrush = new SolidColorBrush(handleColor);
            handleBrush.Freeze();
            drawingContext.DrawEllipse(handleBrush, null, points[i], HandleRadius, HandleRadius);
        }

        var innerBorderPen = new Pen(outlineBrush, 3.0);
        innerBorderPen.Freeze();
        drawingContext.DrawRectangle(null, innerBorderPen, new Rect(0.5, 0.5, w - 1.0, h - 1.0));

        var borderPen = new Pen(new SolidColorBrush(lightBorder), 1.0);
        borderPen.Freeze();
        drawingContext.DrawRectangle(null, borderPen, new Rect(0.5, 0.5, w - 1.0, h - 1.0));
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonDown(e);

        if (e.ClickCount == 2)
        {
            // Any double click resets the curve, even on a handle.
            if (Value != BezierCurve2.Linear)
            {
                ValueChanging?.Invoke(this, EventArgs.Empty);
                Value.Set(BezierCurve2.Linear);
                ValueChanged?.Invoke(this, EventArgs.Empty);
                InvalidateVisual();
            }

            return;
        }

        if (BeginDrag(e.GetPosition(this)))
            CaptureMouse();

        InvalidateVisual();
        e.Handled = true;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);

        if (_selectedPoint == -1 || e.LeftButton != MouseButtonState.Pressed)
            return;

        DragTo(e.GetPosition(this));
    }

    /// <summary>Starts to drag a handle.</summary>
    /// <param name="position">The position of the mouse.</param>
    /// <returns><see langword="true"/> when a handle is there.</returns>
    internal bool BeginDrag(Point position)
    {
        _selectedPoint = HitTestHandle(position);

        return _selectedPoint != -1;
    }

    /// <summary>Moves the handle that is dragged; it stays inside the graph.</summary>
    /// <param name="position">The position of the mouse.</param>
    internal void DragTo(Point position)
    {
        ValueChanging?.Invoke(this, EventArgs.Empty);

        if (!_isDragging)
        {
            // Keep the other handle where it is displayed (a linear curve shows both handles away from the corners).
            if (IsLinear)
            {
                _bezierCurve.StartHandle = s_linearStartHandle;
                _bezierCurve.EndHandle = s_linearEndHandle;
            }

            _isDragging = true;
        }

        Vector2 handle = Vector2.Clamp(TransformToBezier(position), Vector2.Zero, Vector2.One);

        if (_selectedPoint == 1)
            _bezierCurve.StartHandle = handle;
        else
            _bezierCurve.EndHandle = handle;

        ValueChanged?.Invoke(this, EventArgs.Empty);
        InvalidateVisual();
    }

    /// <summary>Lets the handle go that is dragged.</summary>
    internal void EndDrag()
    {
        _selectedPoint = -1;
        _isDragging = false;
        InvalidateVisual();
        DragEnded?.Invoke(this, EventArgs.Empty);
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonUp(e);

        ReleaseMouseCapture();
        EndDrag();
    }

    protected override void OnLostMouseCapture(MouseEventArgs e)
    {
        base.OnLostMouseCapture(e);
        EndDrag();
    }
}
