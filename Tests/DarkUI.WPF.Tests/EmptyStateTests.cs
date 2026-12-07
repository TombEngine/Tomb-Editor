using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using DarkUI.WPF.CustomControls;
using DarkUI.WPF.Tests.Infrastructure;

namespace DarkUI.WPF.Tests;

/// <summary>
/// <see cref="EmptyState"/>, <c>MutedText</c> and <c>CaptionText</c> (R8 plan, C4): the message, the icon, the action under the message, the alignment, and the
/// muted text color on every theme.
/// </summary>
[TestClass]
public class EmptyStateTests
{
    [TestMethod]
    public void TheMessage_IsMutedWrappedAndCentered()
    {
        DarkUiTestHost.WithTheme(Theme.Dark, () =>
        {
            EmptyState state = Show(new EmptyState { Message = "Nothing here" });
            var text = ElementKit.FindRequiredPart<TextBlock>(state, "MessageText");

            Assert.AreEqual("Nothing here", text.Text);
            Assert.AreEqual(TextAlignment.Center, text.TextAlignment);
            Assert.AreEqual(TextWrapping.Wrap, text.TextWrapping);
            Assert.AreEqual(ElementKit.ColorOf((Brush)Application.Current.FindResource("Brush_Text_Muted")), ElementKit.ColorOf(text.Foreground));
            Assert.AreEqual(Visibility.Collapsed, ElementKit.FindRequiredPart(state, "IconHost").Visibility, "no icon");
            Assert.AreEqual(Visibility.Collapsed, ElementKit.FindRequiredPart(state, "ActionHost").Visibility, "no action");
        });
    }

    [TestMethod]
    public void AnEmptyState_WithNothing_TakesOnlyItsMargin()
    {
        DarkUiTestHost.Run(() =>
        {
            var state = new EmptyState();

            state.BeginInit();
            state.EndInit();
            state.ApplyTemplate();
            state.Measure(new Size(400, 400));

            Assert.AreEqual(new Size(32, 32), state.DesiredSize, "A margin of 16 on every side, and no part.");
        });
    }

    [TestMethod]
    public void TheIcon_IsDrawnAt24Px_FromAnImageAGeometryOrAnElement()
    {
        DarkUiTestHost.WithTheme(Theme.Dark, () =>
        {
            var bitmap = BitmapSource.Create(4, 4, 96, 96, PixelFormats.Bgra32, null, new byte[64], 16);
            EmptyState fromImage = Show(new EmptyState { Icon = bitmap });
            Image image = ElementKit.FindRequired<Image>(fromImage);

            Assert.AreEqual(24.0, image.ActualWidth);
            Assert.AreEqual(24.0, image.ActualHeight);
            Assert.AreSame(bitmap, image.Source);

            EmptyState fromGeometry = Show(new EmptyState { Icon = Geometry.Parse("M 0,0 L 10,10") });
            Path path = ElementKit.FindRequired<Path>(fromGeometry);

            Assert.AreEqual(24.0, path.ActualWidth);
            Assert.AreEqual(ElementKit.ColorOf((Brush)Application.Current.FindResource("Brush_Glyph")), ElementKit.ColorOf(path.Fill), "the glyph colour");

            var element = new Rectangle { Width = 10, Height = 10, Fill = Brushes.Gray };
            EmptyState fromElement = Show(new EmptyState { Icon = element });

            Assert.IsTrue(ElementKit.Descendants(fromElement).Contains(element), "An element is shown as it is.");
        });
    }

    [TestMethod]
    public void TheContent_IsTheActionUnderTheMessage()
    {
        DarkUiTestHost.WithTheme(Theme.Dark, () =>
        {
            var action = new Button { Style = ElementKit.FindStyle("ButtonLink"), Content = ElementKit.CreateRectangle() };
            EmptyState state = Show(new EmptyState { Message = "Nothing here", Icon = ElementKit.CreateRectangle(), Content = action });
            var text = ElementKit.FindRequiredPart<TextBlock>(state, "MessageText");
            var icon = ElementKit.FindRequiredPart(state, "IconHost");

            double iconTop = icon.TranslatePoint(default, state).Y;
            double textTop = text.TranslatePoint(default, state).Y;
            double actionTop = action.TranslatePoint(default, state).Y;

            Assert.IsTrue(iconTop < textTop, "The icon is above the message.");
            Assert.IsTrue(textTop < actionTop, "The action is under the message.");
            Assert.AreEqual(Visibility.Visible, ElementKit.FindRequiredPart(state, "ActionHost").Visibility);
        });
    }

    [TestMethod]
    public void TheEmptyState_IsCenteredUntilTheCallerAlignsItAtTheTop()
    {
        DarkUiTestHost.Run(() =>
        {
            var centered = new EmptyState { Message = "Nothing here" };
            var top = new EmptyState { Message = "Nothing here", VerticalAlignment = VerticalAlignment.Top };

            foreach (EmptyState state in new[] { centered, top })
                Arrange(state, 300, 200);

            Assert.AreEqual(HorizontalAlignment.Center, centered.HorizontalAlignment);
            Assert.AreEqual(VerticalAlignment.Center, centered.VerticalAlignment);

            Assert.IsTrue(centered.TranslatePoint(default, (UIElement)centered.Parent).Y > 20, "centred: room above");
            Assert.AreEqual(0.0, top.TranslatePoint(default, (UIElement)top.Parent).Y, "top: no room above");
            Assert.AreEqual((300 - centered.ActualWidth) / 2, centered.TranslatePoint(default, (UIElement)centered.Parent).X, 1.0, "centred across");
            Assert.IsFalse(centered.Focusable);
        });
    }

    [TestMethod]
    public void TheEmptyState_NamesItselfWithItsMessageForAutomation()
    {
        DarkUiTestHost.Run(() =>
        {
            var peer = System.Windows.Automation.Peers.UIElementAutomationPeer.CreatePeerForElement(new EmptyState { Message = "Nothing here" });

            Assert.AreEqual("Nothing here", peer.GetName());
            Assert.AreEqual(System.Windows.Automation.Peers.AutomationControlType.Group, peer.GetAutomationControlType());
        });
    }

    [TestMethod]
    public void MutedText_TakesTheMutedTextColor_OnEveryTheme()
    {
        foreach (Theme theme in DarkUiTestHost.Themes)
        {
            DarkUiTestHost.WithTheme(theme, () =>
            {
                Color muted = ElementKit.ColorOf((Brush)Application.Current.FindResource("Brush_Text_Muted"));
                Color text = ElementKit.ColorOf((Brush)Application.Current.FindResource("Brush_Text"));

                foreach (string key in new[] { "MutedText", "CaptionText" })
                {
                    var block = new TextBlock { Style = ElementKit.FindStyle(key), Text = "Ag" };

                    Show(block);

                    Assert.AreEqual(muted, ElementKit.ColorOf(block.Foreground), $"{theme} {key}");
                    Assert.AreNotEqual(text, ElementKit.ColorOf(block.Foreground), $"{theme} {key} is not the text colour");
                    Assert.AreEqual(1.0, block.Opacity, $"{theme} {key} is not faked with opacity");
                }
            });
        }
    }

    [TestMethod]
    public void CaptionText_HasTheCaptionFontSize_AndMutedTextIsTheDefaultSize()
    {
        DarkUiTestHost.Run(() =>
        {
            var caption = new TextBlock { Style = ElementKit.FindStyle("CaptionText"), Text = "Ag" };
            var muted = new TextBlock { Style = ElementKit.FindStyle("MutedText"), Text = "Ag" };

            Show(caption);
            Show(muted);

            Assert.AreEqual((double)Application.Current.FindResource("Metric_CaptionFontSize"), caption.FontSize);
            Assert.AreEqual(11.0, caption.FontSize);
            Assert.AreEqual((double)Application.Current.FindResource("Metric_DefaultFontSize"), muted.FontSize);
        });
    }

    private static T Show<T>(T element)
        where T : FrameworkElement
    {
        Arrange(element, 300, 200);

        return element;
    }

    private static void Arrange(FrameworkElement element, double width, double height)
    {
        element.BeginInit();
        element.EndInit();

        var host = new Border { Width = width, Height = height, Child = element };

        host.Measure(new Size(width, height));
        host.Arrange(new Rect(0, 0, width, height));
        host.UpdateLayout();
        ElementKit.Settle();
        host.UpdateLayout();
    }
}
