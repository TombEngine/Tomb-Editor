using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using DarkUI.WPF.CustomControls;

namespace TestSupport;

/// <summary>
/// Finds what a view does not show whole at the size that it has: a control or a text that is cut off, that is squeezed to nothing or that lies on another one.
/// </summary>
/// <remarks>
/// The text under Wine is measured with other fonts than on Windows, so the stated sizes hold a small reserve, and a check here has a small tolerance.
/// </remarks>
internal static class LayoutFit
{
    // An icon of 16 pixels in a button that leaves it 14 loses nothing but its empty edge.
    private const double Tolerance = 2.0;

    // The font that stands in for the one of Windows is wider than that by about this part.
    private const double WiderFont = 0.05;

    /// <summary>Lays a view out in a size, as its window or panel does.</summary>
    /// <param name="view">The view, which has no parent.</param>
    /// <param name="width">The width.</param>
    /// <param name="height">The height.</param>
    public static void Lay(FrameworkElement view, double width, double height)
    {
        // Twice: some controls take the size of their parts from the first pass.
        for (int pass = 0; pass < 2; pass++)
        {
            view.Measure(new Size(width, height));
            view.Arrange(new Rect(0, 0, width, height));
            view.UpdateLayout();
        }
    }

    /// <summary>Lists what is not whole in a view that has been laid out.</summary>
    /// <param name="root">The view.</param>
    /// <returns>One line per control or text, or nothing when all is well.</returns>
    public static List<string> Problems(FrameworkElement root)
    {
        var problems = new List<string>();
        var parts = new List<(FrameworkElement Element, Rect Bounds)>();

        Collect(root, root, problems, parts);

        for (int i = 0; i < parts.Count; i++)
        {
            for (int j = i + 1; j < parts.Count; j++)
            {
                Rect common = Rect.Intersect(parts[i].Bounds, parts[j].Bounds);

                if (!common.IsEmpty && common.Width > 2 * Tolerance && common.Height > 2 * Tolerance && ReferenceEquals(OverlayOf(parts[i].Element, root), OverlayOf(parts[j].Element, root)))
                    problems.Add($"{Name(parts[i].Element)} and {Name(parts[j].Element)} lie on each other");
            }
        }

        return problems;
    }

    /// <summary>Lists the controls of a scrolled view that no scroll position shows.</summary>
    /// <param name="scroller">The scroll viewer, which has been laid out.</param>
    /// <returns>One line per control, or nothing when every control can be reached.</returns>
    public static List<string> Unreachable(ScrollViewer scroller)
    {
        var problems = new List<string>();

        foreach (FrameworkElement part in Parts(scroller).Where(static part => part is not TextBlock))
        {
            Rect bounds = part.TransformToAncestor(scroller).TransformBounds(new Rect(part.RenderSize));

            bounds.Offset(scroller.HorizontalOffset, scroller.VerticalOffset);

            if (bounds.Left < -Tolerance || bounds.Top < -Tolerance
                || bounds.Right > scroller.ViewportWidth + scroller.ScrollableWidth + Tolerance || bounds.Bottom > scroller.ViewportHeight + scroller.ScrollableHeight + Tolerance)
            {
                problems.Add($"{Name(part)} at {Text(bounds)} is outside of {scroller.ViewportWidth + scroller.ScrollableWidth:0} x {scroller.ViewportHeight + scroller.ScrollableHeight:0}");
            }
        }

        return problems;
    }

    /// <summary>Gets the controls and the texts of a view that the user sees or uses.</summary>
    /// <param name="root">The view.</param>
    /// <returns>The parts, in the order of the visual tree.</returns>
    public static IEnumerable<FrameworkElement> Parts(DependencyObject root)
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            if (VisualTreeHelper.GetChild(root, i) is not UIElement { Visibility: Visibility.Visible } child)
                continue;

            if (child is FrameworkElement element && IsPart(element))
                yield return element;

            if (child is ScrollBar || (child is FrameworkElement holder && IsClosed(holder)))
                continue;

            foreach (FrameworkElement inner in Parts(child))
                yield return inner;
        }
    }

    /// <summary>Gets everything below an element in the visual tree.</summary>
    /// <param name="root">The element.</param>
    /// <returns>The elements, parents first.</returns>
    public static IEnumerable<DependencyObject> Descendants(DependencyObject root)
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            DependencyObject child = VisualTreeHelper.GetChild(root, i);

            yield return child;

            foreach (DependencyObject inner in Descendants(child))
                yield return inner;
        }
    }

    private static void Collect(FrameworkElement root, DependencyObject node, List<string> problems, List<(FrameworkElement Element, Rect Bounds)> parts)
    {
        foreach (FrameworkElement part in Parts(node))
        {
            // The text and the picture of a button are part of the button.
            if (!parts.Any(other => other.Element.IsAncestorOf(part)) && part.RenderSize is { Width: > 0, Height: > 0 })
                parts.Add((part, VisibleBounds(part, root)));

            if (WhyNotWhole(part, root) is { } reason)
                problems.Add($"{Name(part)}: {reason}");
        }
    }

    private static bool IsPart(FrameworkElement element)
        => element is ButtonBase or TextBoxBase or PasswordBox or ComboBox or Slider or NumericUpDown or ListBox or TreeView or DataGrid or Image or Label or MenuItem
            || (element is TextBlock text && text.Text.Length > 0);

    // What is in these scrolls, or belongs to the control.
    private static bool IsClosed(FrameworkElement element)
        => element is TextBoxBase or PasswordBox or ComboBox or Slider or NumericUpDown or ListBox or TreeView or DataGrid or MenuItem;

    private static string? WhyNotWhole(FrameworkElement part, FrameworkElement root)
    {
        Size least = Least(part);

        if (part.ActualWidth < least.Width - (part is TextBlock ? Math.Max(least.Width * WiderFont, Tolerance) : Tolerance) || part.ActualHeight < least.Height - Tolerance)
            return $"has {part.ActualWidth:0} x {part.ActualHeight:0} and needs {least.Width:0} x {least.Height:0}";

        var bounds = new Rect(part.RenderSize);
        Visual inner = part;
        double across = part is TextBlock ? Math.Max(part.ActualWidth * WiderFont, Tolerance) : Tolerance;

        for (DependencyObject? parent = VisualTreeHelper.GetParent(part); parent is not null; parent = VisualTreeHelper.GetParent(parent))
        {
            if (parent is not FrameworkElement outer)
                continue;

            bounds = inner.TransformToAncestor(outer).TransformBounds(bounds);
            inner = outer;

            if (outer is ScrollContentPresenter)
            {
                ScrollViewer? scroller = outer.TemplatedParent as ScrollViewer;
                bool scrollsAcross = scroller?.ScrollableWidth > 0;
                bool scrollsDown = scroller?.ScrollableHeight > 0;

                bounds = new Rect(scrollsAcross ? 0 : bounds.X, scrollsDown ? 0 : bounds.Y, scrollsAcross ? 0 : bounds.Width, scrollsDown ? 0 : bounds.Height);
            }

            if (bounds.Left < -Tolerance || bounds.Top < -Tolerance || bounds.Right > outer.ActualWidth + across || bounds.Bottom > outer.ActualHeight + Tolerance)
                return $"{Text(bounds)} is cut off by {Name(outer)} of {outer.ActualWidth:0} x {outer.ActualHeight:0}";

            if (ReferenceEquals(outer, root))
                break;
        }

        return null;
    }

    // The size below which a control cannot be used, or the size that the text needs.
    private static Size Least(FrameworkElement part)
        => part switch
        {
            TextBlock text => TextSize(text),
            NumericUpDown => new Size(40, 18),
            ComboBox => new Size(Math.Min(40, Stated(part.Width)), 18),
            TextBoxBase or PasswordBox => new Size(40, 18),
            Slider => new Size(60, 14),
            ListBox or TreeView or DataGrid => new Size(100, Math.Min(80, Stated(part.Height))),
            Image { Source: not null } => new Size(4, 4),
            ButtonBase => new Size(10, 10),
            _ => default
        };

    private static double Stated(double length)
        => double.IsNaN(length) ? double.PositiveInfinity : length;

    private static Size TextSize(TextBlock text)
    {
        // An ellipsis tells the user that there is more, and the text has a tool tip or a wider place.
        if (text.TextTrimming != TextTrimming.None)
            return default;

        var copy = new TextBlock
        {
            Text = text.Text,
            FontFamily = text.FontFamily,
            FontSize = text.FontSize,
            FontStyle = text.FontStyle,
            FontWeight = text.FontWeight,
            FontStretch = text.FontStretch,
            Padding = text.Padding,
            LineHeight = text.LineHeight,
            TextWrapping = text.TextWrapping
        };

        copy.Measure(new Size(text.TextWrapping == TextWrapping.NoWrap ? double.PositiveInfinity : text.ActualWidth + 0.5, double.PositiveInfinity));

        return copy.DesiredSize;
    }

    // A part that scrolls out of sight does not lie on what is next to the scroll viewer.
    private static Rect VisibleBounds(FrameworkElement part, FrameworkElement root)
    {
        // A check box and a radio button fill their cell, but draw only their text. A text is a little shorter in the font of Windows.
        double width = part is CheckBox or RadioButton ? Math.Min(part.ActualWidth, part.DesiredSize.Width) : part.ActualWidth;
        Rect bounds = part.TransformToAncestor(root).TransformBounds(new Rect(0.0, 0.0, part is TextBlock ? width * (1.0 - WiderFont) : width, part.ActualHeight));

        for (DependencyObject? parent = VisualTreeHelper.GetParent(part); parent is not null && !ReferenceEquals(parent, root); parent = VisualTreeHelper.GetParent(parent))
        {
            if (parent is ScrollContentPresenter presenter)
                bounds.Intersect(presenter.TransformToAncestor(root).TransformBounds(new Rect(presenter.RenderSize)));
        }

        return bounds;
    }

    // An empty state or a busy layer covers what is below it on purpose: such a layer has a panel of its own in the same cell. Two parts are compared within one layer.
    private static DependencyObject? OverlayOf(FrameworkElement part, FrameworkElement root)
    {
        DependencyObject? layer = null;

        for (DependencyObject? node = part; node is not null && !ReferenceEquals(node, root); node = VisualTreeHelper.GetParent(node))
        {
            if (node is EmptyState || (node is UIElement element && Panel.GetZIndex(element) != 0))
                layer = node;
        }

        return layer;
    }

    private static string Name(FrameworkElement element)
    {
        string words = element switch
        {
            TextBlock text => text.Text,
            ContentControl { Content: string text } => text,
            HeaderedItemsControl { Header: string text } => text,
            _ => element.ToolTip as string ?? string.Empty
        };

        return $"{element.GetType().Name} {element.Name}" + (words.Length > 0 ? $" \"{(words.Length > 40 ? words[..40] : words)}\"" : string.Empty);
    }

    private static string Text(Rect bounds)
        => $"({bounds.X:0}, {bounds.Y:0}, {bounds.Width:0} x {bounds.Height:0})";
}
