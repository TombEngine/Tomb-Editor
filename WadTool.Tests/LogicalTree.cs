#nullable enable

using System.Collections.Generic;
using System.Linq;
using System.Windows;

namespace WadTool.Tests;

/// <summary>Walks the logical tree of a view that a test loaded from XAML.</summary>
internal static class LogicalTree
{
    public static IEnumerable<DependencyObject> Descendants(DependencyObject root)
    {
        foreach (var child in LogicalTreeHelper.GetChildren(root).OfType<DependencyObject>())
        {
            yield return child;

            foreach (var descendant in Descendants(child))
                yield return descendant;
        }
    }
}
