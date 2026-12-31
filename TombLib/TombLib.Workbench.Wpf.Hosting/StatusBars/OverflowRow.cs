using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using TombLib.Workbench.StatusBars;

namespace TombLib.Workbench.Wpf.StatusBars;

/// <summary>
/// A row whose first child is a button that stands for the ones that do not fit. The others are the items, from left to right, and the ones at the left are the first that have no room.
/// </summary>
/// <remarks>An item that gets shorter keeps its room for a moment, and as long as the user drags something, so that the items beside it do not move with every number.</remarks>
public sealed class OverflowRow : Panel
{
    // The space between two items.
    private const double Gap = 4.0;

    private readonly CalmTimer _calm;
    private Dictionary<UIElement, HeldWidth> _widths = [];
    private int _shown;

    /// <summary>
    /// Initializes a new instance of the <see cref="OverflowRow"/> class.
    /// </summary>
    public OverflowRow()
        => _calm = new CalmTimer(() =>
        {
            foreach (HeldWidth width in _widths.Values)
                width.Release();

            InvalidateMeasure();
        });

    /// <summary>Raised while the row is laid out, when other items have no room than before.</summary>
    public event Action? HiddenChanged;

    /// <summary>Gets the items that have no room, from left to right.</summary>
    public IReadOnlyList<UIElement> HiddenItems { get; private set; } = [];

    /// <summary>Gets the timer that gives the held room back.</summary>
    internal CalmTimer Calm => _calm;

    private UIElement[] Items => [.. Children.Cast<UIElement>().Skip(1)];

    /// <inheritdoc/>
    protected override Size MeasureOverride(Size availableSize)
    {
        if (Children.Count < 2)
        {
            _widths = [];
            return default;
        }

        var unlimited = new Size(double.PositiveInfinity, availableSize.Height);
        UIElement[] items = Items;

        foreach (UIElement child in Children)
            child.Measure(unlimited);

        _widths = items.ToDictionary(static item => item, item => _widths.GetValueOrDefault(item) ?? new HeldWidth());

        double[] widths = [.. items.Select(item => _widths[item].Hold(item.DesiredSize.Width) + Gap)];

        if (_widths.Values.Any(static width => width.IsHeld))
            _calm.Restart();

        double button = Children[0].DesiredSize.Width;

        _shown = StatusBarArrangement.CountShown(widths, button, availableSize.Width);

        // A bar that is not shown yet gives no height; the button has the one of an item.
        return new Size(widths.TakeLast(_shown).Sum() + (_shown < items.Length ? button : 0.0), Children.Cast<UIElement>().Max(static child => child.DesiredSize.Height));
    }

    /// <inheritdoc/>
    protected override Size ArrangeOverride(Size finalSize)
    {
        if (Children.Count == 0)
            return finalSize;

        UIElement[] items = Items;
        UIElement[] hidden = [.. items.SkipLast(_shown)];
        double left = 0.0;

        Place(Children[0], hidden.Length > 0, Children[0].DesiredSize.Width);

        foreach (UIElement item in items)
        {
            bool isShown = Array.IndexOf(hidden, item) < 0;

            Place(item, isShown, isShown ? _widths[item].Width : 0.0, Gap);
        }

        if (!hidden.SequenceEqual(HiddenItems))
        {
            HiddenItems = hidden;
            HiddenChanged?.Invoke();
        }

        return finalSize;

        // A hidden child keeps its size but has no place for the mouse, the Tab key and a screen reader.
        void Place(UIElement child, bool isShown, double width, double gap = 0.0)
        {
            child.Visibility = isShown ? Visibility.Visible : Visibility.Hidden;

            if (!isShown)
            {
                child.Arrange(new Rect(child.DesiredSize));
                return;
            }

            child.Arrange(new Rect(left + gap, 0.0, width, finalSize.Height));
            left += gap + width;
        }
    }
}
