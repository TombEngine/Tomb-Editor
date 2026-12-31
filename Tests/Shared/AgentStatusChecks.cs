#nullable enable

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TombLib.Workbench.AgentBridge;
using TombLib.Workbench.Commands;
using TombLib.Workbench.DependencyInjection;
using TombLib.Workbench.Wpf.AgentBridge;
using TombLib.Workbench.Wpf.DependencyInjection;
using TombLib.WPF.Services;
using TombLib.WPF.Services.Abstract;

namespace TestSupport;

/// <summary>
/// What the status of a connected agent has to keep in the status bar of every tool: it makes no bar taller, it never pushes its Stop out, and there is a clear gap between the text and the Stop.
/// </summary>
internal static class AgentStatusChecks
{
    private const string LongText = "Agent working: Import the geometry of a room from a file and place it at the selected sector of the room (Ask before every edit)";

    /// <summary>Makes the services of a tool with an agent bridge that is off, over a settings file of its own: the status and the controller resolve from them.</summary>
    /// <param name="folder">A folder that the test deletes.</param>
    /// <returns>The services, which the test disposes. Make them on the UI thread.</returns>
    public static ServiceProvider CreateTool(string folder)
    {
        var services = new ServiceCollection();

        services.AddSingleton(_ => new SuiteAgentSettingsStore(Path.Combine(folder, Guid.NewGuid().ToString("N") + ".json")));
        services.AddSingleton(static provider => new AgentToolSwitch(
            provider.GetRequiredService<SuiteAgentSettingsStore>(),
            AgentTools.TombIdeProjects,
            () => AgentPermissionSet.FromCatalog(provider.GetRequiredService<CommandHost>().Catalog.Descriptors, [], [])));
        services.AddSingleton<ILocalizationService, LocalizationService>();
        services.AddWorkbenchCommands();
        services.AddAgentBridge(static _ => AgentAllowRule.None, static _ => new AgentBridgeOptions { Name = "t" + Guid.NewGuid().ToString("N")[..20] });
        services.AddWorkbenchWpf();
        services.AddAgentToolController();

        return services.BuildServiceProvider();
    }

    /// <summary>Checks the status of a bar at a width, with a text that is longer than its room, in the normal color and in the one of Full control.</summary>
    /// <param name="content">The content of the window, or the bar alone.</param>
    /// <param name="bar">The status bar in it.</param>
    /// <param name="width">The width of the window.</param>
    /// <param name="statuses">The statuses that the bar shows; the check connects and disconnects their agents.</param>
    public static void FitTheBar(FrameworkElement content, StatusBar bar, double width, params AgentStatusViewModel[] statuses)
    {
        foreach (AgentStatusViewModel status in statuses)
            status.IsVisible = false;

        Arrange(content, width);

        Assert.AreEqual(0, Statuses(bar).Length, "No agent is connected, so nothing shows.");

        // A bar that is there only for the agent is as high as the status bar of TombIDE.
        double expectedHeight = bar.Visibility == Visibility.Visible ? bar.ActualHeight : 22.0;

        foreach (bool isFullControl in new[] { false, true })
        {
            // The texts come last: the names that several statuses get write them again.
            foreach (AgentStatusViewModel status in statuses)
                status.IsVisible = true;

            foreach (AgentStatusViewModel status in statuses)
            {
                status.IsFullControl = isFullControl;
                status.Text = LongText;
            }

            Arrange(content, width);

            AgentStatusIndicator[] shown = Statuses(bar);

            Assert.AreEqual(statuses.Length, shown.Length, "Each connected agent has its status.");
            Assert.AreEqual(expectedHeight, bar.ActualHeight, "The status makes the bar no taller.");

            foreach (AgentStatusIndicator indicator in shown)
            {
                TextBlock text = Descendants<TextBlock>(indicator).First();
                Button stop = Descendants<Button>(indicator).Single();
                Rect stopBounds = stop.TransformToAncestor(bar).TransformBounds(new Rect(stop.RenderSize));
                Rect textBounds = text.TransformToAncestor(bar).TransformBounds(new Rect(text.RenderSize));

                Assert.AreEqual(LongText, text.Text);
                Assert.IsTrue(textBounds.Width is > 0.0 and <= 320.0, $"The text is trimmed, {textBounds.Width} px wide.");
                Assert.IsTrue(stopBounds.Left - textBounds.Right >= 8.0, $"The gap between the text and the Stop is {stopBounds.Left - textBounds.Right} px.");
                Assert.IsTrue(stop.ActualWidth >= stop.DesiredSize.Width && stopBounds.Right <= bar.ActualWidth, $"The Stop is whole and in the bar: {stopBounds} of {bar.ActualWidth} px.");
                Assert.IsTrue(stopBounds.Top >= 0.0 && stopBounds.Bottom <= bar.ActualHeight, $"The Stop is as high as the bar allows: {stopBounds} of {bar.ActualHeight} px.");
                Assert.IsTrue(Math.Abs(Center(textBounds) - Center(stopBounds)) <= 1.0, $"The text and the Stop are on one line: {textBounds}, {stopBounds}.");
            }
        }
    }

    /// <summary>Finds the elements of a type below an element, in the order of the visual tree.</summary>
    /// <typeparam name="T">The type.</typeparam>
    /// <param name="root">The element.</param>
    /// <returns>The elements.</returns>
    public static IEnumerable<T> Descendants<T>(DependencyObject root)
        where T : DependencyObject
    {
        for (int index = 0; index < VisualTreeHelper.GetChildrenCount(root); index++)
        {
            DependencyObject child = VisualTreeHelper.GetChild(root, index);

            if (child is T match)
                yield return match;

            foreach (T nested in Descendants<T>(child))
                yield return nested;
        }
    }

    private static AgentStatusIndicator[] Statuses(StatusBar bar)
        => bar.Visibility == Visibility.Visible ? [.. Descendants<AgentStatusIndicator>(bar).Where(static indicator => indicator.Visibility == Visibility.Visible)] : [];

    private static double Center(Rect bounds)
        => bounds.Top + (bounds.Height / 2.0);

    // Twice, with the queued work between: the items of a list and the bindings to a window settle on the dispatcher.
    private static void Arrange(FrameworkElement content, double width)
    {
        for (int pass = 0; pass < 2; pass++)
        {
            var frame = new DispatcherFrame();

            Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ContextIdle, new Action(() => frame.Continue = false));
            Dispatcher.PushFrame(frame);

            content.Measure(new Size(width, 600.0));
            content.Arrange(new Rect(0.0, 0.0, width, 600.0));
            content.UpdateLayout();
        }
    }
}
