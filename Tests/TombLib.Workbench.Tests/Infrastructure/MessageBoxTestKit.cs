using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Nickelony.Toolkit.MessageBox.Wpf;

namespace TombLib.Workbench.Tests.Infrastructure;

/// <summary>Drives the modal message boxes of the tests: the box blocks its caller, so the test schedules what happens once the box is on screen.</summary>
internal static class MessageBoxTestKit
{
    // The box is modal, so the test cannot act after the call: it schedules the action for when the box is on screen.
    public static void WhenBoxOpens(Action<Window> act)
    {
        var timer = new DispatcherTimer(DispatcherPriority.Normal, WpfTestHost.Dispatcher) { Interval = TimeSpan.FromMilliseconds(20) };

        timer.Tick += (_, _) =>
        {
            if (OpenBoxes().FirstOrDefault(static box => box.IsLoaded && box.IsVisible) is not { } box)
                return;

            timer.Stop();
            act(box);
        };

        timer.Start();
    }

    public static List<Window> OpenBoxes()
        => [.. Application.Current.Windows.OfType<Window>().Where(static window => window.Content is MessageBoxContent)];

    public static IEnumerable<Button> ButtonsOf(DependencyObject root)
        => FindDescendants<Button>(root);

    public static void Click(DependencyObject root, string label)
    {
        Button button = ButtonsOf(root).First(candidate => string.Equals(candidate.Content?.ToString()?.Replace("_", string.Empty), label, StringComparison.Ordinal));

        ((IInvokeProvider)new ButtonAutomationPeer(button).GetPattern(PatternInterface.Invoke)).Invoke();
    }

    public static IEnumerable<T> FindDescendants<T>(DependencyObject root)
        where T : DependencyObject
    {
        int count = VisualTreeHelper.GetChildrenCount(root);

        for (int i = 0; i < count; i++)
        {
            DependencyObject child = VisualTreeHelper.GetChild(root, i);

            if (child is T match)
                yield return match;

            foreach (T inner in FindDescendants<T>(child))
                yield return inner;
        }
    }
}
