using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Media3D;

namespace ViewRender;

/// <summary>One element whose visibility a toggled state flips, and the key that names it.</summary>
/// <param name="Key">The key: the name of the element, or its type, and the position among the elements of that key; <c>Button3</c>, <c>#searchPanel0</c>.</param>
/// <param name="Element">The element.</param>
internal sealed record ToggleTarget(string Key, FrameworkElement Element);

/// <summary>
/// Finds the elements that the toggled states (<c>--states toggle</c>) flip: the children of the panels that the XAML of the view declares, whatever kind of panel they are, and the
/// children of the panels of the templates that a <see cref="ContentPresenter"/> instantiates (the rows of a list, the content of a content control). The key of a target does not
/// name its panel, so the same element has the same key before and after a change that moves it from a <c>StackPanel</c> to a <c>SpacedStackPanel</c>, which is the case that the
/// <c>collapse</c> states, numbered by spaced panel, cannot compare.
/// </summary>
/// <remarks>
/// <para>
/// A key is the name of the element, or the name of its type, and the position of the element among all the elements of the view with the same key, in the order of the visual
/// tree. The families of panels are one type for the key (<c>SpacedGrid</c> is a <c>Grid</c>). Panels without a name do not count and are only a target when their <c>Visibility</c>
/// is not the default (a binding, a setter, a trigger or a local value: a panel that collapses at run time); their key is the key of the first element below them that has one,
/// <c>P(Button3)</c>, so that a panel that is moved or wrapped keeps its key. Elements that a control template made (the parts of a control) are no target and do not count.
/// </para>
/// <para>
/// Known limits. Only one child is flipped at a time: a state that needs two changes at once (the wad tree with its content shown and its empty state hidden is a scenario of its
/// own, <c>ViewFactories.Scenarios</c>) is not drawn unless a scenario makes it. Children of one type that change places in the document swap their keys; <c>compare</c> lists a pair
/// of states of one view whose pictures match crosswise and does not count it.
/// </para>
/// </remarks>
internal static class ToggleStates
{
    /// <summary>Finds the targets of a laid out view, in the order of the visual tree.</summary>
    /// <param name="root">The view.</param>
    /// <returns>The targets: the visible and the collapsed children of the panels of the view.</returns>
    public static List<ToggleTarget> Find(DependencyObject root)
    {
        var keys = new Dictionary<FrameworkElement, string>();
        var positions = new Dictionary<string, int>(StringComparer.Ordinal);
        var panels = new List<Panel>();

        Walk(root);

        var targets = new List<ToggleTarget>();
        var panelPositions = new Dictionary<string, int>(StringComparer.Ordinal);

        foreach (Panel panel in panels)
        {
            foreach (UIElement child in panel.Children)
            {
                if (child is not FrameworkElement element || element.Visibility is not (Visibility.Visible or Visibility.Collapsed))
                    continue;

                if (keys.TryGetValue(element, out string? key))
                {
                    targets.Add(new ToggleTarget(key, element));
                }
                else if (element is Panel { TemplatedParent: null or ContentPresenter } unnamed && HasOwnVisibility(unnamed) && FirstKey(unnamed) is { } inner)
                {
                    string panelKey = "P" + Canonical(unnamed.GetType().Name) + "(" + inner + ")";

                    panelPositions.TryGetValue(panelKey, out int position);
                    panelPositions[panelKey] = position + 1;
                    targets.Add(new ToggleTarget(position == 0 ? panelKey : panelKey + position, unnamed));
                }
            }
        }

        return targets;

        void Walk(DependencyObject node)
        {
            if (node is Panel { TemplatedParent: null or ContentPresenter } authored)
                panels.Add(authored);

            if (node is FrameworkElement { TemplatedParent: null or ContentPresenter } element && !(element is Panel && element.Name.Length == 0))
            {
                string baseKey = element.Name.Length > 0 ? "#" + element.Name : Canonical(element.GetType().Name);

                positions.TryGetValue(baseKey, out int position);
                positions[baseKey] = position + 1;
                keys[element] = baseKey + position;
            }

            int count = node is Visual or Visual3D ? VisualTreeHelper.GetChildrenCount(node) : 0;

            for (int i = 0; i < count; i++)
                Walk(VisualTreeHelper.GetChild(node, i));
        }

        string? FirstKey(DependencyObject node)
        {
            int count = node is Visual or Visual3D ? VisualTreeHelper.GetChildrenCount(node) : 0;

            for (int i = 0; i < count; i++)
            {
                DependencyObject child = VisualTreeHelper.GetChild(node, i);

                if (child is FrameworkElement element && keys.TryGetValue(element, out string? key))
                    return key;

                if (FirstKey(child) is { } found)
                    return found;
            }

            return null;
        }
    }

    /// <summary>Flips the visibility of a target: a visible element is collapsed, a collapsed one is shown.</summary>
    /// <param name="target">The target.</param>
    /// <returns>A short description for the manifest.</returns>
    public static string Toggle(ToggleTarget target)
    {
        FrameworkElement element = target.Element;
        string before = element.Visibility.ToString();

        element.Visibility = element.Visibility == Visibility.Visible ? Visibility.Collapsed : Visibility.Visible;

        return target.Key + " " + before + " to " + element.Visibility + " in " + (element.Parent?.GetType().Name ?? "-");
    }

    /// <summary>Gets the name of a picture for a key: the characters of a file name only.</summary>
    /// <param name="key">The key.</param>
    /// <returns>The text after the <c>~t</c> of the picture name.</returns>
    public static string FileKey(string key)
        => string.Concat(key.Select(static c => char.IsLetterOrDigit(c) || c is '#' or '_' or '-' ? c : '_'));

    // The visibility of a panel that nothing sets is the default; a binding, a setter of a style, a trigger or a local value says that the view changes it.
    private static bool HasOwnVisibility(UIElement panel)
        => DependencyPropertyHelper.GetValueSource(panel, UIElement.VisibilityProperty).BaseValueSource != BaseValueSource.Default;

    private static string Canonical(string typeName)
        => typeName switch
        {
            "SpacedGrid" => "Grid",
            "SpacedStack" or "SpacedStackPanel" => "StackPanel",
            "SpacedDockPanel" => "DockPanel",
            "SpacedWrapPanel" => "WrapPanel",
            "SpacedUniformGrid" => "UniformGrid",
            _ => typeName
        };
}
