using System.Windows;
using System.Windows.Controls;

namespace DarkUI.WPF.Tests.Infrastructure;

/// <summary>
/// Measures every primitive of the <see cref="PrimitiveCatalog"/> on the active palette: the size it wants, the size it takes in a fixed
/// slot, the rectangle of its content, its effective border and padding, and the rectangles of its named parts.
/// </summary>
internal static class SizeSnapshot
{
    /// <summary>
    /// Measures the matrix on the palette that is applied now. Run it on the dispatcher thread of <see cref="DarkUiTestHost"/>.
    /// </summary>
    /// <returns>The measured values by cell and metric, such as <c>Button/Text.desired</c>.</returns>
    public static SortedDictionary<string, string> Capture()
    {
        var values = new SortedDictionary<string, string>(StringComparer.Ordinal);

        foreach (Primitive primitive in PrimitiveCatalog.All)
        {
            foreach (ContentKind content in primitive.Contents)
            {
                FrameworkElement element = primitive.Build(content);

                Layout(element, primitive.Slot);

                string cell = $"{primitive.Name}/{content}";

                values[cell + ".desired"] = ElementKit.Format(MeasureDesired(primitive, content));
                values[cell + ".slot"] = ElementKit.Format(element.RenderSize);
                values[cell + ".content"] = DescribePart(element, FindContent(primitive, element));

                if (element is Control control)
                {
                    values[cell + ".border"] = ElementKit.Format(control.BorderThickness);
                    values[cell + ".padding"] = ElementKit.Format(control.Padding);
                }

                foreach ((string name, Func<FrameworkElement, FrameworkElement?> find) in primitive.Parts)
                    values[cell + ".part-" + name] = DescribePart(element, find(element));

                if (primitive.PopupChild is not null)
                    values[cell + ".popup"] = DescribePopup(primitive.PopupChild(element));
            }
        }

        return values;
    }

    /// <summary>Lays an element out the way it is drawn in a fixed slot, twice so that generated items and templates settle.</summary>
    public static void Layout(FrameworkElement element, Size slot)
    {
        element.Measure(slot);
        element.Arrange(new Rect(slot));
        element.UpdateLayout();
        element.Measure(slot);
        element.Arrange(new Rect(slot));
        element.UpdateLayout();

        ElementKit.Settle();

        element.Measure(slot);
        element.Arrange(new Rect(slot));
        element.UpdateLayout();
    }

    private static Size MeasureDesired(Primitive primitive, ContentKind content)
    {
        // A second element, so that the unconstrained measure does not disturb the arranged one.
        FrameworkElement element = primitive.Build(content);

        element.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        element.UpdateLayout();
        element.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));

        return element.DesiredSize;
    }

    private static FrameworkElement? FindContent(Primitive primitive, FrameworkElement element)
    {
        if (primitive.ContentPart is not null)
            return primitive.ContentPart(element);

        return ElementKit.FindPart(element, "PART_ContentHost") ?? ElementKit.FindFirst<ContentPresenter>(element);
    }

    private static string DescribePart(FrameworkElement root, FrameworkElement? part)
    {
        if (part is null)
            return "-";

        if (!part.IsDescendantOf(root))
            return "outside";

        Rect bounds = part.TransformToAncestor(root).TransformBounds(new Rect(0, 0, part.ActualWidth, part.ActualHeight));

        return ElementKit.Format(bounds);
    }

    private static string DescribePopup(FrameworkElement? child)
    {
        if (child is null)
            return "-";

        child.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        child.UpdateLayout();
        child.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));

        return ElementKit.Format(child.DesiredSize);
    }
}
