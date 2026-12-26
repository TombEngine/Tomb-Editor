using AvalonDock;
using AvalonDock.Layout;
using DarkUI.WPF.AvalonDock;
using System.Windows;
using System.Windows.Controls;
using TestSupport;
using TombEditor.Features.Dialogs;
using TombEditor.Tests.Infrastructure;
using TombEditor.Tests.Surfaces;
using TombLib.WPF.Dialogs;

namespace TombEditor.Tests;

/// <summary>The smallest sizes of the panels and the dialogs of Tomb Editor show every control, and a panel that is smaller scrolls.</summary>
[TestClass]
[DoNotParallelize]
public class SmallestSizeTests
{
    [TestMethod]
    public void EveryDockPanelShowsAllItsControlsAtItsSmallestSizeAndScrollsBelowIt()
        => StaUiThread.Run(() =>
        {
            using var rig = SurfaceRig.Create();

            Type[] panels =
            [
                .. rig.Window.dockManager.Layout.Descendents().OfType<LayoutAnchorable>()
                    .Select(static panel => panel.Content).OfType<UserControl>().Select(static view => view.GetType()).Distinct()
            ];

            string[] faults = [.. panels.SelectMany(SmallestSizeKit.CheckPanel)];

            Assert.IsTrue(panels.Length >= 13, $"Only {panels.Length} panels were found.");
            Assert.AreEqual(0, faults.Length, string.Join(Environment.NewLine, faults));
        });

    [TestMethod]
    public void TheDefaultLayoutOnASmallScreenLeavesEveryPanelWholeOrScrolling()
        => StaUiThread.Run(() =>
        {
            using var rig = SurfaceRig.Create();
            using var shown = new ShownContent(rig.Window, 1264, 681);
            DockingManager manager = rig.Window.dockManager;
            var area = new Rect(manager.RenderSize);
            DockPanelScrollHost[] hosts = [.. LayoutFit.Descendants(manager).OfType<DockPanelScrollHost>().Where(static host => host.IsVisible)];

            Assert.IsTrue(hosts.Length >= 8, $"Only {hosts.Length} panels are shown.");

            foreach (DockPanelScrollHost host in hosts)
            {
                var view = (FrameworkElement)host.View!;
                Rect bounds = host.TransformToAncestor(manager).TransformBounds(new Rect(host.RenderSize));
                string name = $"{view.GetType().Name} at {bounds}";

                Assert.IsTrue(area.Contains(Rect.Inflate(bounds, -1.0, -1.0)), $"{name} is inside of {area}");
                Assert.AreEqual(0.0, host.ScrollableWidth, 1.0, $"{name} is wide enough");
                Assert.IsTrue(view.ActualHeight >= view.MinHeight - 1.0, $"{name} has {view.ActualHeight} of {view.MinHeight}");
                Assert.IsTrue(host.ActualHeight >= view.MinHeight - 1.0 || host.ComputedVerticalScrollBarVisibility == Visibility.Visible, $"{name} scrolls");
            }
        });

    [TestMethod]
    public void EveryDialogShowsAllItsControlsAtItsSmallestSize()
        => StaUiThread.Run(() =>
        {
            using var rig = SurfaceRig.Create();

            // The action and the condition of an event take turns in one place, which the view model of this window decides.
            List<string> faults = SmallestSizeKit.CheckDialogs(typeof(MainWindow).Assembly, EditorDialogCatalog.Register, ["EventSetEditorWindow"]);

            Assert.AreEqual(0, faults.Count, string.Join(Environment.NewLine, faults));
        });

    [TestMethod]
    public void EverySharedDialogShowsAllItsControlsAtItsSmallestSize()
        => StaUiThread.Run(() =>
        {
            using var rig = SurfaceRig.Create();

            // The fields of an animation type take turns in one place, which the view model decides.
            string[] faults = [.. SmallestSizeKit.CheckDialogs(typeof(DialogView).Assembly, static _ => { }, []).Where(static fault => !fault.StartsWith("AnimatedTexturesWindow", StringComparison.Ordinal) || !fault.Contains("lie on each other"))];

            Assert.AreEqual(0, faults.Length, string.Join(Environment.NewLine, faults));
        });
}
