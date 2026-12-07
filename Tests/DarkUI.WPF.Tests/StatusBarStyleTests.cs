using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using DarkUI.WPF.CustomControls;
using DarkUI.WPF.Tests.Infrastructure;

namespace DarkUI.WPF.Tests;

/// <summary>
/// The status bar (round 3, F45): its top edge is the status bar border of the theme, and the plain text, the buttons and the links on it take the text colour of the bar they sit on, so a theme that
/// paints the bar blue does not leave a blue link on it. The hover of a button or a link is the status bar item fill.
/// </summary>
[TestClass]
public class StatusBarStyleTests
{
    [TestMethod]
    public void TheBar_TakesItsTopEdgeFromTheStatusBarBorder()
    {
        DarkUiTestHost.WithTheme(Theme.Dark, () =>
        {
            (StatusBar bar, _, _, _) = Build(foreground: null);

            Assert.AreEqual(ElementKit.ColorOf((Brush)Application.Current.FindResource("Brush_StatusBar_Border")), ElementKit.ColorOf(bar.BorderBrush));
        });
    }

    [TestMethod]
    public void ATextBlock_AButton_AndALink_TakeTheTextColourOfTheBar_WhateverItIs()
    {
        DarkUiTestHost.WithTheme(Theme.Dark, () =>
        {
            (_, TextBlock text, Button button, Button link) = Build(foreground: Brushes.Orange);

            Assert.AreEqual(Colors.Orange, ElementKit.ColorOf(text.Foreground), "text");
            Assert.AreEqual(Colors.Orange, ElementKit.ColorOf(button.Foreground), "button");
            Assert.AreEqual(Colors.Orange, ElementKit.ColorOf(link.Foreground), "link");
        });
    }

    [TestMethod]
    public void TheHoverOfAButtonAndALink_IsTheStatusBarItemFill()
    {
        DarkUiTestHost.WithTheme(Theme.Dark, () =>
        {
            (_, _, Button button, Button link) = Build(foreground: null);
            Color expected = ElementKit.ColorOf((Brush)Application.Current.FindResource("Brush_StatusBar_Item_Overlay_Hover"));

            foreach (Button candidate in new[] { button, link })
            {
                ControlChrome chrome = ElementKit.FindRequiredPart<ControlChrome>(candidate, "Chrome");

                Assert.IsNull(chrome.OverlayBrush, "at rest");

                ElementKit.ForceState(candidate, PrimitiveState.Hover);
                ElementKit.Settle();

                Assert.AreEqual(expected, ElementKit.ColorOf(chrome.OverlayBrush), "hovered");
            }
        });
    }

    private static (StatusBar Bar, TextBlock Text, Button Button, Button Link) Build(Brush? foreground)
    {
        var text = new TextBlock { Text = "Message" };
        var button = new Button { Content = new TextBlock { Text = "Button" }, Style = ElementKit.FindStyle("StatusBarButton") };
        var link = new Button { Content = "Undo", Style = ElementKit.FindStyle("StatusBarLink") };
        var panel = new StackPanel { Orientation = Orientation.Horizontal };

        panel.Children.Add(text);
        panel.Children.Add(button);
        panel.Children.Add(link);

        var item = new StatusBarItem { Content = panel };
        var bar = new StatusBar { Width = 300, Height = 22 };

        if (foreground is not null)
            bar.Foreground = foreground;

        bar.Items.Add(item);

        var size = new Size(bar.Width, bar.Height);

        bar.Measure(size);
        bar.Arrange(new Rect(size));
        bar.UpdateLayout();
        ElementKit.Settle();

        return (bar, text, button, link);
    }
}
