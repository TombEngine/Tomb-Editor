using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using TestSupport;
using TombEditor.Features.ContextMenus;
using TombEditor.Tests.Infrastructure;

namespace TombEditor.Tests.Features.ContextMenus;

/// <summary>A context menu opens under the pointer, and lets go of the clicked object when it closes.</summary>
[TestClass]
[DoNotParallelize]
public class WpfContextMenuHelperTests
{
    /// <summary>
    /// The system tells WPF the pointer in pixels, so no scale of a window takes part. The scale of the menu is that of the monitor of the view that was clicked, which can stand in a window of its own.
    /// </summary>
    [TestMethod]
    public void AMenuOpensUnderThePointer_WithTheScaleOfTheViewThatWasClicked()
        => StaUiThread.Run(static () =>
        {
            DarkUiTestApplication.Install(Application.Current);
            var view = new Border { Background = System.Windows.Media.Brushes.Gray };

            using (new ShownView(view))
            {
                var clicked = new Point(200.0, 150.0);
                Point pointer = view.PointToScreen(clicked);
                var menu = new ContextMenu { Items = { new MenuItem { Header = "Paste" } } };

                // WPF opens the menu where the mouse was at its last input, so the menu opens in a click, as the menus of the editor do. A pointer that is only moved leaves WPF at the old place.
                view.MouseRightButtonUp += (_, _) =>
                {
                    WpfContextMenuHelper.Open(menu, view);
                    ShownView.Pump();
                };

                WindowMouse.Click(view, new Point(484.0, 333.0));
                WindowMouse.Click(view, clicked, right: true);

                try
                {
                    Assert.IsTrue(menu.IsOpen);
                    Assert.AreEqual(PlacementMode.MousePoint, menu.Placement);
                    Assert.AreSame(view, menu.PlacementTarget);

                    var source = (HwndSource)PresentationSource.FromVisual(menu);
                    Point corner = source.RootVisual.PointToScreen(default);

                    string places = $"The click was at {pointer}, the menu opened at {corner}.";

                    Assert.AreEqual(pointer.X, corner.X, 2.0, places);
                    Assert.AreEqual(pointer.Y, corner.Y, 2.0, places);
                }
                finally
                {
                    menu.IsOpen = false;
                    ShownView.Pump();
                }
            }
        });

    /// <summary>What an item does holds the object or the room that was clicked, and with it the level. WPF can hold a menu longer than it is open, so the menu lets go of that itself.</summary>
    [TestMethod]
    public void AMenuThatHasClosedHoldsNothingOfWhatItsItemsWorkedOn()
        => StaUiThread.Run(static () =>
        {
            DarkUiTestApplication.Install(Application.Current);
            var view = new Border();

            using (new ShownView(view))
            {
                (ContextMenu menu, WeakReference target) = OpenMenu(view);

                Collect();
                Assert.IsTrue(target.IsAlive, "An open menu needs it.");

                CloseAndWait(menu);
                Collect();

                Assert.IsFalse(target.IsAlive);
                GC.KeepAlive(menu);
            }
        });

    /// <summary>A menu of a level that is closed lets go at once, whenever Windows takes its window away.</summary>
    [TestMethod]
    public void AMenuOfAClosedLevelLetsGoAtOnce()
        => StaUiThread.Run(static () =>
        {
            DarkUiTestApplication.Install(Application.Current);
            var view = new Border();

            using (new ShownView(view))
            {
                (ContextMenu menu, WeakReference target) = OpenMenu(view);

                WpfContextMenuHelper.Close(menu);
                Collect();

                Assert.IsFalse(menu.IsOpen);
                Assert.IsFalse(target.IsAlive);
                ShownView.Pump();
                GC.KeepAlive(menu);
            }
        });

    /// <summary>WPF closes the menu first and raises the click after that.</summary>
    [TestMethod]
    public void AClickedItemDoesItsWork_ThoughTheMenuClosesBeforeIt()
        => StaUiThread.Run(static () =>
        {
            DarkUiTestApplication.Install(Application.Current);
            var view = new Border();

            using (new ShownView(view))
            {
                var menu = new ContextMenu();
                var steps = new List<string>();
                MenuItem item = WpfContextMenuHelper.Item("Paste", null, () => steps.Add(menu.IsOpen ? "work, menu open" : "work"));

                menu.Items.Add(item);
                menu.Closed += (_, _) => steps.Add("closed");
                WpfContextMenuHelper.Open(menu, view);
                ShownView.Pump();

                ((IInvokeProvider)new MenuItemAutomationPeer(item)).Invoke();
                WaitUntil(() => steps.Contains("closed"));

                CollectionAssert.AreEqual(new[] { "work", "closed" }, steps);
            }
        });

    // No local of the test may hold the target, so this is a call of its own.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static (ContextMenu Menu, WeakReference Target) OpenMenu(UIElement view)
    {
        var target = new object();
        var menu = new ContextMenu { Items = { WpfContextMenuHelper.Item("Paste", null, () => GC.KeepAlive(target)), WpfContextMenuHelper.Sep() } };

        WpfContextMenuHelper.Open(menu, view);
        ShownView.Pump();

        return (menu, new WeakReference(target));
    }

    // A menu that Windows animates needs a moment to close.
    private static void CloseAndWait(ContextMenu menu)
    {
        bool closed = false;

        menu.Closed += (_, _) => closed = true;
        menu.IsOpen = false;
        WaitUntil(() => closed);
    }

    private static void WaitUntil(Func<bool> condition)
    {
        for (var time = Stopwatch.StartNew(); !condition() && time.Elapsed < TimeSpan.FromSeconds(10);)
        {
            ShownView.Pump();
            Thread.Sleep(10);
        }

        Assert.IsTrue(condition());
    }

    private static void Collect()
    {
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
    }
}
