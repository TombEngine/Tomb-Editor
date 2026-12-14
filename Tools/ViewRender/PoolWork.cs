using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Media.Media3D;
using TombIDE.Wpf.Controls;
using TombIDE.Wpf.Imaging;

namespace ViewRender;

/// <summary>
/// Waits for the work that the views of the IDE start on the thread pool after their first layout, so that a picture does not depend on whether it has finished. Today that is the
/// icon of a program (<see cref="ExecutableIconImage"/> reads it on a pool thread and shows it when it is done); the shell view models are waited for by <see cref="ShellScenarios"/>.
/// </summary>
internal static class PoolWork
{
    private const int MaxPasses = 4;

    /// <summary>Reads the icons that the views of a laid out tree ask for, and lets the views take them.</summary>
    /// <param name="root">The view.</param>
    public static void Wait(DependencyObject root)
    {
        for (int pass = 0; pass < MaxPasses; pass++)
        {
            List<ExecutableIconImage> images = [.. Descendants(root).OfType<ExecutableIconImage>().Where(static image => image.LauncherPath is { Length: > 0 })];
            List<Task<BitmapSource?>> reads = [];

            foreach (ExecutableIconImage image in images)
            {
                string path = image.LauncherPath ?? string.Empty;
                int pixels = Math.Max(16, (int)Math.Ceiling(image.IconSize));

                if (!ExecutableIconConverter.TryGetCached(path, pixels, out _))
                    reads.Add(ExecutableIconConverter.LoadAsync(path, pixels));
            }

            if (reads.Count > 0)
                RenderHost.Await(Task.WhenAll(reads));

            // The image takes the icon on the dispatcher, after a read of its own.
            RenderHost.Quiesce();

            if (images.All(static image => image.Source is not null))
                return;
        }
    }

    private static IEnumerable<DependencyObject> Descendants(DependencyObject root)
    {
        var pending = new Stack<DependencyObject>();

        pending.Push(root);

        while (pending.Count > 0)
        {
            DependencyObject node = pending.Pop();

            yield return node;

            if (node is Visual or Visual3D)
            {
                for (int i = 0; i < VisualTreeHelper.GetChildrenCount(node); i++)
                    pending.Push(VisualTreeHelper.GetChild(node, i));
            }
        }
    }
}
