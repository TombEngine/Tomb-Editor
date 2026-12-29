using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using TombLib.Workbench.StatusBars;

namespace TombLib.Workbench.Wpf.StatusBars;

/// <summary>
/// The panel of a status bar with the items of the extensions: the texts of the program from both edges, the items beside those at the right, and maybe a text in the middle.
/// </summary>
/// <remarks>
/// <para>
/// When the bar gets short, first the text in the middle gives way (unless it is urgent, <see cref="IsUrgentProperty"/>), then the items, down to their button, and then the texts at the left, the last one first. Items that an urgent text sent behind the button stay there until it is gone or the bar gets wider, also where the text itself has no room. The parts at the right share the room as in a <see cref="DockPanel"/>.
/// </para>
/// <para>A text at the left that gets shorter keeps its room for a moment, and as long as the user drags something, so that nothing beside it moves with every number.</para>
/// </remarks>
public sealed class StatusBarPanel : Panel
{
    /// <summary>The place of a part in the bar.</summary>
    public static readonly DependencyProperty PlaceProperty = DependencyProperty.RegisterAttached(
        "Place", typeof(StatusBarPlace), typeof(StatusBarPanel), new FrameworkPropertyMetadata(StatusBarPlace.Left, FrameworkPropertyMetadataOptions.AffectsParentMeasure));

    /// <summary>Tells whether the text in the middle keeps its room before the items of the extensions, as a failure of the program does.</summary>
    public static readonly DependencyProperty IsUrgentProperty = DependencyProperty.RegisterAttached(
        "IsUrgent", typeof(bool), typeof(StatusBarPanel), new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsParentMeasure));

    // The space on both sides of the text in the middle.
    private const double CenterGap = 16.0;

    // The items always keep the room of their button, with its symbol and the space before it.
    private const double SmallestItemsWidth = 56.0;

    private readonly HeldWidth _left = new();
    private readonly CalmTimer _calm;

    /// <summary>
    /// Initializes a new instance of the <see cref="StatusBarPanel"/> class.
    /// </summary>
    public StatusBarPanel()
        => _calm = new CalmTimer(() =>
        {
            _left.Release();
            InvalidateMeasure();
        });

    /// <summary>Gets the timer that gives the held room back.</summary>
    internal CalmTimer Calm => _calm;

    /// <summary>
    /// Gets the place of a part.
    /// </summary>
    /// <param name="element">The part.</param>
    /// <returns>The place.</returns>
    public static StatusBarPlace GetPlace(DependencyObject element)
        => (StatusBarPlace)element.GetValue(PlaceProperty);

    /// <summary>
    /// Sets the place of a part.
    /// </summary>
    /// <param name="element">The part.</param>
    /// <param name="value">The place.</param>
    public static void SetPlace(DependencyObject element, StatusBarPlace value)
        => element.SetValue(PlaceProperty, value);

    /// <summary>
    /// Gets whether the text in the middle keeps its room before the items.
    /// </summary>
    /// <param name="element">The text.</param>
    /// <returns><see langword="true"/> when it does.</returns>
    public static bool GetIsUrgent(DependencyObject element)
        => (bool)element.GetValue(IsUrgentProperty);

    /// <summary>
    /// Sets whether the text in the middle keeps its room before the items.
    /// </summary>
    /// <param name="element">The text.</param>
    /// <param name="value">Whether it does.</param>
    public static void SetIsUrgent(DependencyObject element, bool value)
        => element.SetValue(IsUrgentProperty, value);

    /// <inheritdoc/>
    protected override Size MeasureOverride(Size availableSize)
    {
        double width = availableSize.Width;
        double height = availableSize.Height;

        double right = MeasureInTurn(StatusBarPlace.Right, width, height);
        double natural = MeasureInTurn(StatusBarPlace.Left, double.PositiveInfinity, height);
        double left = _left.Hold(natural);
        double itemsRoom = width - right - left;

        // Where an urgent text finds no room beside the button of the items, they do not come out of it again. Items as narrow as the button stay in the bar.
        if (HasUrgentText())
            itemsRoom = MeasureUrgent(itemsRoom - SmallestItemsWidth, height) is > 0.0 and double urgent ? itemsRoom - urgent : SmallestItemsWidth;

        double items = MeasureInTurn(StatusBarPlace.Items, Math.Max(SmallestItemsWidth, itemsRoom), height);
        double leftRoom = Math.Max(0.0, width - right - items);

        if (natural > leftRoom)
            natural = MeasureInTurn(StatusBarPlace.Left, leftRoom, height);

        double center = MeasureInTurn(StatusBarPlace.Center, Math.Max(0.0, leftRoom - left - (2.0 * CenterGap)), height);

        // Only what moves with the texts at the left needs the room again.
        if (_left.IsHeld && Children.Cast<UIElement>().Any(static child => child.Visibility != Visibility.Collapsed && GetPlace(child) is StatusBarPlace.Center or StatusBarPlace.Items))
            _calm.Restart();

        return new Size(Math.Min(width, right + natural + items + center), Children.Cast<UIElement>().Max(static child => (double?)child.DesiredSize.Height) ?? 0.0);
    }

    /// <inheritdoc/>
    protected override Size ArrangeOverride(Size finalSize)
    {
        double left = 0.0;
        double right = finalSize.Width;

        foreach (UIElement child in Children)
        {
            double width = child.DesiredSize.Width;

            switch (GetPlace(child))
            {
                case StatusBarPlace.Left:
                    child.Arrange(new Rect(left, 0.0, width, finalSize.Height));
                    left += width;
                    break;

                case StatusBarPlace.Right or StatusBarPlace.Items:
                    right = Math.Max(0.0, right - width);
                    child.Arrange(new Rect(right, 0.0, width, finalSize.Height));
                    break;
            }
        }

        foreach (UIElement child in Children)
        {
            if (GetPlace(child) is not StatusBarPlace.Center)
                continue;

            double width = child.DesiredSize.Width;

            if (StatusBarArrangement.FindCenter(width, finalSize.Width, _left.Width + CenterGap, right - CenterGap) is { } start)
                child.Arrange(new Rect(start, 0.0, width, finalSize.Height));
            else
                child.Arrange(default);
        }

        return finalSize;
    }

    private bool HasUrgentText()
        => Children.Cast<UIElement>().Any(static child => child.Visibility != Visibility.Collapsed && GetPlace(child) is StatusBarPlace.Center && GetIsUrgent(child));

    // The room of an urgent text in the middle with the space on both sides, or 0 when it does not fit.
    private double MeasureUrgent(double room, double height)
    {
        double text = MeasureInTurn(StatusBarPlace.Center, Math.Max(0.0, room - (2.0 * CenterGap)), height);

        return text > 0.0 ? text + (2.0 * CenterGap) : 0.0;
    }

    // Measures the parts of a place one after the other, each in the room that the ones before it left.
    private double MeasureInTurn(StatusBarPlace place, double room, double height)
    {
        double used = 0.0;

        foreach (UIElement child in Children)
        {
            if (GetPlace(child) != place)
                continue;

            child.Measure(new Size(Math.Max(0.0, room - used), height));
            used += child.DesiredSize.Width;
        }

        return used;
    }
}
