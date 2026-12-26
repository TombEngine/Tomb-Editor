using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using DarkUI.WPF.AvalonDock;
using Nickelony.Toolkit.Dialogs;
using TombLib.WPF.Dialogs;

namespace TestSupport;

/// <summary>
/// Checks the smallest sizes that the dock panels and the dialogs of an application state: at that size every control is whole, and a panel that gets less scrolls to each of them.
/// </summary>
internal static class SmallestSizeKit
{
    // What the window of a dialog draws around its content on Windows: the borders, and the title bar with the borders.
    private static readonly Size s_frame = new(16.0, 39.0);

    /// <summary>Lists what is wrong with the smallest size of a dock panel.</summary>
    /// <param name="panel">The type of the view of the panel.</param>
    /// <returns>One line per fault.</returns>
    public static List<string> CheckPanel(Type panel)
    {
        var view = (FrameworkElement)Activator.CreateInstance(panel)!;

        if (view.MinWidth <= 0.0 || view.MinHeight <= 0.0)
            return [$"{panel.Name} states no smallest size"];

        // A panel is also whole when it is large; the smallest size must not depend on a state that only a small one has.
        List<string> faults = [.. ProblemsOnEveryPage(view, view.MinWidth, view.MinHeight).Select(problem => $"{panel.Name} at {view.MinWidth} x {view.MinHeight}: {problem}")];

        return [.. faults, .. CheckScrolling((FrameworkElement)Activator.CreateInstance(panel)!)];
    }

    /// <summary>Lists the dialogs that can be resized and that do not show every control at their smallest size.</summary>
    /// <param name="assembly">The assembly with the dialogs.</param>
    /// <param name="register">Registers the dialogs of the assembly.</param>
    /// <param name="skipped">The names of the views that a test cannot make.</param>
    /// <returns>One line per fault.</returns>
    public static List<string> CheckDialogs(Assembly assembly, Action<DialogCatalog> register, IReadOnlyCollection<string> skipped)
    {
        var catalog = new DialogCatalog();
        var faults = new List<string>();
        int count = 0;

        register(catalog);

        foreach (Type type in assembly.GetTypes().Where(static type => type is { IsClass: true, IsAbstract: false } && typeof(IDialogViewModel).IsAssignableFrom(type)))
        {
            var viewModel = (IDialogViewModel)RuntimeHelpers.GetUninitializedObject(type);
            DialogOptions options = catalog.OptionsFor(viewModel);

            if (!options.CanResize || options.MinWidth is not > 0.0 || !catalog.Locator.CanLocate(type) || skipped.Contains(type.Name.Replace("ViewModel", string.Empty)))
                continue;

            var view = (FrameworkElement)catalog.Locator.Locate(viewModel);
            double height = options.MinHeight > 0.0 ? options.MinHeight - s_frame.Height : 1000.0;

            view.DataContext = null;
            faults.AddRange(ProblemsOnEveryPage(view, options.MinWidth - s_frame.Width, height).Select(problem => $"{view.GetType().Name} at {options.MinWidth} x {options.MinHeight}: {problem}"));
            count++;
        }

        if (count == 0)
            faults.Add("No dialog was checked.");

        return faults;
    }

    /// <summary>Lists what is not whole in a view of a size, on each page of its tabs.</summary>
    /// <param name="view">The view, which has no parent.</param>
    /// <param name="width">The width.</param>
    /// <param name="height">The height.</param>
    /// <returns>One line per control or text.</returns>
    public static List<string> ProblemsOnEveryPage(FrameworkElement view, double width, double height)
    {
        LayoutFit.Lay(view, width, height);

        List<string> problems = LayoutFit.Problems(view);

        foreach (TabControl tabs in LayoutFit.Descendants(view).OfType<TabControl>().ToList())
        {
            int first = tabs.SelectedIndex;

            for (int page = 0; page < tabs.Items.Count; page++)
            {
                if (page == first)
                    continue;

                tabs.SelectedIndex = page;
                LayoutFit.Lay(view, width, height);
                problems.AddRange(LayoutFit.Problems(view).Select(problem => $"page {page + 1}: {problem}"));
            }

            tabs.SelectedIndex = first;
            LayoutFit.Lay(view, width, height);
        }

        return problems;
    }

    private static List<string> CheckScrolling(FrameworkElement view)
    {
        var host = new DockPanelScrollHost { View = view, Content = view, Style = (Style)Application.Current.FindResource(typeof(ScrollViewer)) };
        var faults = new List<string>();
        (double width, double height) = (view.MinWidth / 2.0, view.MinHeight / 2.0);

        LayoutFit.Lay(host, width, height);

        if (host.ComputedVerticalScrollBarVisibility != Visibility.Visible || host.ComputedHorizontalScrollBarVisibility != Visibility.Visible)
            faults.Add("the bars do not show");

        faults.AddRange(LayoutFit.Unreachable(host));
        host.ScrollToEnd();
        host.ScrollToRightEnd();
        LayoutFit.Lay(host, width, height);

        if (Math.Abs(host.VerticalOffset - host.ScrollableHeight) > 1.0 || Math.Abs(host.HorizontalOffset - host.ScrollableWidth) > 1.0)
            faults.Add("the end cannot be scrolled into view");

        return [.. faults.Select(fault => $"{view.GetType().Name} at half of its smallest size: {fault}")];
    }
}
