using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using TestSupport;
using TombEditor.Features.ContextMenus;
using TombEditor.Tests.Infrastructure;

namespace TombEditor.Tests.Features.ContextMenus;

/// <summary>A context menu opens under the pointer.</summary>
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
                Point asked = view.PointToScreen(new Point(200.0, 150.0));
                Point pointer = default;
                var menu = new ContextMenu { Items = { new MenuItem { Header = "Paste" } } };

                WindowMouse.WhileAt(asked, actual =>
                {
                    pointer = actual;
                    WpfContextMenuHelper.Open(menu, view);
                    ShownView.Pump();
                });

                try
                {
                    Assert.IsTrue(menu.IsOpen);
                    Assert.AreEqual(PlacementMode.MousePoint, menu.Placement);
                    Assert.AreSame(view, menu.PlacementTarget);

                    var source = (HwndSource)PresentationSource.FromVisual(menu);
                    Point corner = source.RootVisual.PointToScreen(default);

                    string places = $"The pointer was sent to {asked} and is at {pointer}, the menu opened at {corner}.";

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
}
