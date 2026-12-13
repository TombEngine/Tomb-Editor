using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Media3D;

namespace ViewRender;

/// <summary>
/// The collapsed states for a change that moves the spacing of siblings from margins to spaced panels (<c>--states collapse-all</c>). The stock states (<c>--states collapse</c>) draw the
/// children of the spaced panels, so a baseline that has none (plain panels and margins) has no such pictures and a compare can only say "only in the changed render". Here the children of
/// every panel that the XAML of the view declares (not the ones of a control template or of an item template) are collapsed, whatever the family of the panel, and a picture is named after
/// the collapsed element and not after the place of its panel: <c>&lt;view&gt;~k&lt;Type&gt;&lt;n&gt;</c>, the element being the n-th of its type in the order of the visual tree. A panel family
/// that changes (<c>StackPanel</c> to <c>SpacedStackPanel</c>) and a wrapper panel that is added do not move the names of the elements that are not panels.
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

            keys = [.. FindTargets(probe).Select(static target => target.Key)];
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

    // The children of the panels of the view XAML that are visible, in the order of the visual tree, with the name of each.
    private static List<(Panel Panel, FrameworkElement Child, string Key)> FindTargets(DependencyObject root)
    {
        var ordinals = new Dictionary<FrameworkElement, string>();
        var counts = new Dictionary<string, int>(StringComparer.Ordinal);
        var panels = new List<Panel>();

        Walk(root);

        var targets = new List<(Panel, FrameworkElement, string)>();

        foreach (Panel panel in panels)
        {
            foreach (UIElement child in panel.Children)
            {
                if (child is FrameworkElement { Visibility: Visibility.Visible } element && ordinals.TryGetValue(element, out string? key))
                    targets.Add((panel, element, key));
            }
        }

        return targets;

        void Walk(DependencyObject node)
        {
            if (node is FrameworkElement { TemplatedParent: null } element)
            {
                string type = Family(element.GetType().Name);
                int next = counts.GetValueOrDefault(type);

                counts[type] = next + 1;
                ordinals[element] = "~k" + type + next;

                if (element is Panel panel && s_families.ContainsKey(element.GetType().Name))
                    panels.Add(panel);
            }

            int count = node is Visual or Visual3D ? VisualTreeHelper.GetChildrenCount(node) : 0;

            for (int i = 0; i < count; i++)
                Walk(VisualTreeHelper.GetChild(node, i));
        }
    }

    private static string Family(string typeName)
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

            (Panel panel, FrameworkElement child, _) = FindTargets(view).First(target => target.Key == key);
            string note = panel.GetType().Name + " child " + child.GetType().Name + (child.Name.Length > 0 ? "#" + child.Name : string.Empty) + "@" + Grid.GetRow(child) + "," + Grid.GetColumn(child);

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
