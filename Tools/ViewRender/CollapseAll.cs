using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Media3D;

namespace ViewRender;

/// <summary>
/// The collapsed states for a change that moves the spacing of siblings from margins to spaced panels (<c>--states collapse-all</c>). The stock states (<c>--states collapse</c>) draw the
/// children of the spaced panels, so a baseline that has none (plain panels and margins) has no such pictures and a compare can only say "only in the changed render". Here the children of
/// every panel that the XAML of the view declares (not the ones of a control template or of an item template) are collapsed, whatever the family of the panel, and a picture is named after
/// the collapsed element and not after the place of its panel: <c>&lt;view&gt;~k&lt;Type&gt;&lt;n&gt;</c>, the element being the n-th of its type in the order of the visual tree, panels
/// not counted. A panel is a target only when the product can collapse it (<c>&lt;view&gt;~kP&lt;Family&gt;(&lt;first named element below it&gt;)</c>), so a panel family that changes and a wrapper panel
/// that is added or removed move no name and take no picture of their own.
/// </summary>
internal static class CollapseAll
{
    // The families of panels that lay out siblings; the spaced ones take the name of the plain panel that they replace.
    private static readonly Dictionary<string, string> s_families = new(StringComparer.Ordinal)
    {
        ["StackPanel"] = "StackPanel",
        ["SpacedStack"] = "StackPanel",
        ["SpacedStackPanel"] = "StackPanel",
        ["Grid"] = "Grid",
        ["SpacedGrid"] = "Grid",
        ["DockPanel"] = "DockPanel",
        ["SpacedDockPanel"] = "DockPanel",
        ["WrapPanel"] = "WrapPanel",
        ["SpacedWrapPanel"] = "WrapPanel",
        ["UniformGrid"] = "UniformGrid",
        ["SpacedUniformGrid"] = "UniformGrid"
    };

    /// <summary>Draws one picture for every visible child of the panels that the view declares, each with that child collapsed.</summary>
    /// <param name="options">The options of the run.</param>
    /// <param name="entry">The view.</param>
    /// <param name="folder">The theme folder.</param>
    /// <returns>One row for each picture.</returns>
    public static List<ManifestRow> Render(RenderOptions options, ViewEntry entry, string folder)
    {
        var rows = new List<ManifestRow>();
        List<string> keys = [];
        FrameworkElement? probe = null;

        try
        {
            probe = ViewCatalog.Create(entry, out _);
            VisualTreeHelper.SetRootDpi(probe, new DpiScale(1.0, 1.0));
            Renderer.Lay(probe, new Size(options.FixedSize.Width, options.FixedSize.Height));
            RenderHost.Settle();

            keys = [.. FindTargets(probe, out int hidden).Select(static target => target.Key)];

            if (hidden > 0)
                Console.WriteLine($"  {entry.Name}: {hidden} children hidden by an ancestor were left out.");
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            Exception reason = exception.GetBaseException();

            rows.Add(ManifestRow.Missing(entry.Name + "~probe", entry.Host, "failed", "the panels could not be listed: " + reason.GetType().Name + ": " + reason.Message));

            return rows;
        }
        finally
        {
            Release(probe);
        }

        foreach (string key in keys)
            rows.Add(RenderOne(options, entry, folder, key));

        return rows;
    }

    // The children of the panels of the view XAML that a picture is drawn for, in the order of the visual tree, with the name of each, and how many visible children were left out because an
    // ancestor is collapsed (a hidden part draws the same picture with or without them). A child that is not a panel is named by its type and its place among the elements of that type (the
    // panels do not count, so adding or removing one moves no name). A panel is a target only when the product can collapse it, and is named after the first element below it that has a name,
    // so a wrapper that has no visibility of its own is no target and cannot be taken for the panel that it holds.
    private static List<(Panel Panel, FrameworkElement Child, string Key)> FindTargets(DependencyObject root, out int hidden)
    {
        var names = new Dictionary<FrameworkElement, string>();
        var counts = new Dictionary<string, int>(StringComparer.Ordinal);
        var panels = new List<Panel>();

        Walk(root);

        var panelCounts = new Dictionary<string, int>(StringComparer.Ordinal);
        var targets = new List<(Panel, FrameworkElement, string)>();
        int hiddenCount = 0;

        foreach (Panel panel in panels)
        {
            foreach (UIElement child in panel.Children)
            {
                if (child is not FrameworkElement { Visibility: Visibility.Visible } element)
                    continue;

                string? key = null;

                if (element is Panel inner && s_families.ContainsKey(element.GetType().Name))
                {
                    if (CanCollapse(inner) && FirstName(inner) is { } first)
                    {
                        string group = "~kP" + Family(element.GetType().Name) + "(" + first + ")";
                        int position = panelCounts.GetValueOrDefault(group);

                        panelCounts[group] = position + 1;
                        key = position == 0 ? group : group + position.ToString(System.Globalization.CultureInfo.InvariantCulture);
                    }
                }
                else
                {
                    key = names.GetValueOrDefault(element);
                }

                if (key is null)
                    continue;

                if (HiddenByAncestor(element))
                    hiddenCount++;
                else
                    targets.Add((panel, element, key));
            }
        }

        hidden = hiddenCount;

        return targets;

        void Walk(DependencyObject node)
        {
            if (node is FrameworkElement { TemplatedParent: null } element)
            {
                if (element is Panel panel && s_families.ContainsKey(element.GetType().Name))
                {
                    panels.Add(panel);
                }
                else
                {
                    string type = element.GetType().Name;
                    int next = counts.GetValueOrDefault(type);

                    counts[type] = next + 1;
                    names[element] = "~k" + type + next.ToString(System.Globalization.CultureInfo.InvariantCulture);
                }
            }

            int count = node is Visual or Visual3D ? VisualTreeHelper.GetChildrenCount(node) : 0;

            for (int i = 0; i < count; i++)
                Walk(VisualTreeHelper.GetChild(node, i));
        }

        // The name of the first element below a panel that is not a panel.
        string? FirstName(DependencyObject node)
        {
            int count = node is Visual or Visual3D ? VisualTreeHelper.GetChildrenCount(node) : 0;

            for (int i = 0; i < count; i++)
            {
                DependencyObject child = VisualTreeHelper.GetChild(node, i);

                if (child is FrameworkElement element && names.TryGetValue(element, out string? name))
                    return name.TrimStart('~', 'k');

                if (FirstName(child) is { } found)
                    return found;
            }

            return null;
        }
    }

    // Whether an element or one of its ancestors is not visible: the picture of a part that is hidden is the same with or without the element.
    private static bool HiddenByAncestor(FrameworkElement element)
    {
        for (DependencyObject? node = element; node is not null; node = VisualTreeHelper.GetParent(node))
        {
            if (node is UIElement { Visibility: not Visibility.Visible } && node != element)
                return true;
        }

        return false;
    }

    /// <summary>Gets the name of the plain panel that a family of panels is (<c>SpacedGrid</c> is a <c>Grid</c>), or the name that was given for a type that is no panel.</summary>
    /// <param name="typeName">The name of the type of an element.</param>
    /// <returns>The name of the family.</returns>
    internal static string Family(string typeName)
        => s_families.GetValueOrDefault(typeName, typeName);

    // Draws a fresh copy of the view with the element of the key collapsed.
    private static ManifestRow RenderOne(RenderOptions options, ViewEntry entry, string folder, string key)
    {
        FrameworkElement? view = null;
        string name = entry.Name + key;

        _ = RenderHost.TakeUnhandled();

        try
        {
            view = ViewCatalog.Create(entry, out string dataContext);

            VisualTreeHelper.SetRootDpi(view, new DpiScale(1.0, 1.0));
            Renderer.Lay(view, new Size(options.FixedSize.Width, options.FixedSize.Height));
            RenderHost.Settle();

            (Panel panel, FrameworkElement child, _) = FindTargets(view, out _).First(target => target.Key == key);
            string note = panel.GetType().Name + " child " + child.GetType().Name + (child.Name.Length > 0 ? "#" + child.Name : string.Empty) + "@" + Grid.GetRow(child) + "," + Grid.GetColumn(child)
                + (CanCollapse(child) ? " collapsible" : " never-collapsed");

            child.Visibility = Visibility.Collapsed;

            Picture picture = Renderer.Capture(view, entry, options);

            return ManifestRow.Save(folder, name, entry.Host, picture, dataContext, note);
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            Exception reason = exception.GetBaseException();

            return ManifestRow.Missing(name, entry.Host, "failed", reason.GetType().Name + ": " + reason.Message);
        }
        finally
        {
            Release(view);
        }
    }

    // Whether the product itself can collapse the element: its Visibility is bound, or a style or a trigger of the style sets it. A collapsed state of any other element is not one that a person reaches.
    private static bool CanCollapse(FrameworkElement element)
    {
        if (DependencyPropertyHelper.GetValueSource(element, UIElement.VisibilityProperty).IsExpression)
            return true;

        for (Style? style = element.Style; style is not null; style = style.BasedOn)
        {
            if (style.Setters.OfType<Setter>().Any(static setter => setter.Property == UIElement.VisibilityProperty))
                return true;

            foreach (TriggerBase trigger in style.Triggers)
            {
                IEnumerable<SetterBase> setters = trigger switch
                {
                    Trigger single => single.Setters,
                    DataTrigger data => data.Setters,
                    MultiDataTrigger multi => multi.Setters,
                    MultiTrigger multiple => multiple.Setters,
                    _ => []
                };

                if (setters.OfType<Setter>().Any(static setter => setter.Property == UIElement.VisibilityProperty))
                    return true;
            }
        }

        return false;
    }

    private static void Release(FrameworkElement? view)
    {
        if (view is not Window window)
            return;

        try
        {
            window.Close();
        }
        catch (InvalidOperationException)
        {
            // A window that was never shown has nothing to close.
        }
    }
}
