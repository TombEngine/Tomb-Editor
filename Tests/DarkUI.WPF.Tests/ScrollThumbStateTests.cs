using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using DarkUI.WPF.CustomControls;
using DarkUI.WPF.Tests.Infrastructure;

namespace DarkUI.WPF.Tests;

/// <summary>
/// The state fill of the scroll bar thumb (rework plan, "R6 template pattern"): the thumb is one ControlChrome whose background is the thumb colour,
/// and a hovered or dragged thumb takes the scroll thumb overlay tokens.
/// </summary>
[TestClass]
public class ScrollThumbStateTests
{
    [TestMethod]
    public void HoverAndDrag_TakeTheThumbOverlayTokens()
    {
        DarkUiTestHost.WithTheme(Theme.Dark, () =>
        {
            var viewer = new ScrollViewer { Width = 100, Height = 100, Content = new Border { Width = 400, Height = 400 } };
            var size = new Size(100, 100);

            viewer.Measure(size);
            viewer.Arrange(new Rect(size));
            viewer.UpdateLayout();
            ElementKit.Settle();

            Thumb thumb = ElementKit.FindRequired<Thumb>(viewer);
            var chrome = ElementKit.FindRequiredPart<ControlChrome>(thumb, "Chrome");

            Assert.IsNull(chrome.OverlayBrush, "at rest");
            Assert.AreEqual(0, chrome.CornerRadius.TopLeft, "the Scroll thumb radius token");

            ElementKit.ForceState(thumb, PrimitiveState.Hover);
            ElementKit.Settle();

            Assert.AreEqual(Color.FromRgb(0xB2, 0xB2, 0xB2), ElementKit.ColorOf(chrome.OverlayBrush), "hovered");

            ElementKit.SetReadOnly(thumb, typeof(Thumb), "IsDraggingPropertyKey", true);
            ElementKit.Settle();

            Assert.AreEqual(Color.FromRgb(0xB2, 0xB2, 0xB2), ElementKit.ColorOf(chrome.OverlayBrush), "dragged");
        });
    }
}
