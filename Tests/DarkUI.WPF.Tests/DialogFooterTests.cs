using System.Windows;
using System.Windows.Controls;
using DarkUI.WPF.CustomControls;
using DarkUI.WPF.Tests.Infrastructure;

namespace DarkUI.WPF.Tests;

/// <summary>
/// <see cref="DialogFooter"/> (R8 plan, C7): the buttons sit at the right, 8 px apart and at least 75 px wide, the leading content at the left, the footer has no background and a margin above
/// it, and the dialog keeps <c>IsDefault</c>, <c>IsCancel</c> and the tab order of its buttons.
/// </summary>
[TestClass]
public class DialogFooterTests
{
    [TestMethod]
    public void TheButtons_SitAtTheRight_EightPixelsApart_AndAtLeastSeventyFiveWide()
    {
        DarkUiTestHost.WithTheme(Theme.Dark, () =>
        {
            (DialogFooter footer, Button ok, Button cancel) = Build(withLeading: false);

            Assert.AreEqual(75.0, ok.ActualWidth, "OK is 75 wide");
            Assert.AreEqual(75.0, cancel.ActualWidth, "Cancel is 75 wide");
            Assert.AreEqual(8.0, Left(cancel, footer) - (Left(ok, footer) + ok.ActualWidth), "8 px between the buttons");
            Assert.AreEqual(Width(footer), Left(cancel, footer) + cancel.ActualWidth, 0.5, "The last button is at the right edge.");
        });
    }

    [TestMethod]
    public void AButtonWithALongText_GrowsPastSeventyFive()
    {
        DarkUiTestHost.WithTheme(Theme.Dark, () =>
        {
            var footer = new DialogFooter();
            var wide = new Button { Content = "A button with a long caption" };

            footer.Items.Add(wide);
            Show(footer, 400);

            Assert.IsTrue(wide.ActualWidth > 75.0);
        });
    }

    [TestMethod]
    public void TheLeadingContent_IsALogicalChild_SoItInheritsTheDataContextBeforeTheTemplate()
    {
        DarkUiTestHost.Run(() =>
        {
            var leading = new Button();
            var footer = new DialogFooter { LeadingContent = leading, DataContext = "model" };

            Assert.AreSame(footer, LogicalTreeHelper.GetParent(leading), "logical parent");
            Assert.AreEqual("model", leading.DataContext, "the data context reaches it with no template");
            CollectionAssert.Contains(LogicalTreeHelper.GetChildren(footer).Cast<object>().ToList(), leading);

            var replacement = new Button();

            footer.LeadingContent = replacement;

            Assert.IsNull(LogicalTreeHelper.GetParent(leading), "the old content leaves the logical tree");
            Assert.AreSame(footer, LogicalTreeHelper.GetParent(replacement));

            footer.LeadingContent = null;

            Assert.IsNull(LogicalTreeHelper.GetParent(replacement));
            Assert.AreEqual(0, LogicalTreeHelper.GetChildren(footer).Cast<object>().Count());
        });
    }

    [TestMethod]
    public void TheLeadingContent_KeepsTheItemsAsLogicalChildrenToo()
    {
        DarkUiTestHost.Run(() =>
        {
            var ok = new Button();
            var footer = new DialogFooter { LeadingContent = new TextBlock(), Items = { ok } };

            Assert.AreEqual(2, LogicalTreeHelper.GetChildren(footer).Cast<object>().Count());
            CollectionAssert.Contains(LogicalTreeHelper.GetChildren(footer).Cast<object>().ToList(), ok);
        });
    }

    [TestMethod]
    public void TheLeadingContent_SitsAtTheLeft_AndTheButtonsStayAtTheRight()
    {
        DarkUiTestHost.WithTheme(Theme.Dark, () =>
        {
            (DialogFooter footer, Button ok, Button cancel) = Build(withLeading: true);
            var leading = ElementKit.FindRequiredPart<ContentPresenter>(footer, "Leading");
            var reset = (Button)leading.Content;

            Assert.AreEqual(Visibility.Visible, leading.Visibility);
            Assert.AreEqual(0.0, Left(reset, footer), "The leading content starts at the left edge.");
            Assert.IsTrue(Left(reset, footer) + reset.ActualWidth < Left(ok, footer), "The leading content is before the buttons.");
            Assert.AreEqual(Width(footer), Left(cancel, footer) + cancel.ActualWidth, 0.5);
        });
    }

    [TestMethod]
    public void TheFooter_HasNoBackground_AndAMarginAboveItOnly()
    {
        DarkUiTestHost.Run(() =>
        {
            (DialogFooter footer, _, _) = Build(withLeading: false);

            Assert.AreEqual(new Thickness(0, 8, 0, 0), footer.Margin);
            Assert.IsNull(footer.Background);
            Assert.IsFalse(footer.Focusable);
            Assert.IsFalse(footer.IsTabStop);
            Assert.IsNull(footer.LeadingContent);
            Assert.AreEqual(Visibility.Collapsed, ElementKit.FindRequiredPart(footer, "Leading").Visibility, "no leading content takes no room");
        });
    }

    [TestMethod]
    public void TheDialog_KeepsIsDefaultIsCancelAndTheTabOrder()
    {
        DarkUiTestHost.Run(() =>
        {
            (DialogFooter footer, Button ok, Button cancel) = Build(withLeading: false);

            Assert.IsTrue(ok.IsDefault);
            Assert.IsTrue(cancel.IsCancel);
            Assert.IsFalse(cancel.IsDefault);
            Assert.IsTrue(ok.IsTabStop && cancel.IsTabStop, "The buttons are tab stops.");
            CollectionAssert.AreEqual(new[] { ok, cancel }, ElementKit.Descendants(footer).OfType<Button>().ToArray(), "Tab goes OK, then Cancel.");
        });
    }

    private static (DialogFooter Footer, Button Ok, Button Cancel) Build(bool withLeading)
    {
        var ok = new Button { Content = ElementKit.CreateContent(ContentKind.Rectangle), IsDefault = true };
        var cancel = new Button { Content = ElementKit.CreateContent(ContentKind.Rectangle), IsCancel = true };
        var footer = new DialogFooter();

        if (withLeading)
            footer.LeadingContent = new Button { Content = ElementKit.CreateContent(ContentKind.Rectangle) };

        footer.Items.Add(ok);
        footer.Items.Add(cancel);
        Show(footer, 400);

        return (footer, ok, cancel);
    }

    private static void Show(FrameworkElement element, double width)
    {
        element.BeginInit();
        element.EndInit();

        // The footer is laid out without its margin: the margin is the space above it, and the host here has none.
        var host = new Grid { Width = width, Height = 80 };

        host.Children.Add(element);
        element.VerticalAlignment = VerticalAlignment.Top;
        host.Measure(new Size(width, 80));
        host.Arrange(new Rect(0, 0, width, 80));
        host.UpdateLayout();
        ElementKit.Settle();
        host.UpdateLayout();
    }

    private static double Left(UIElement element, UIElement footer)
        => element.TranslatePoint(default, footer).X;

    private static double Width(FrameworkElement footer)
        => footer.ActualWidth;
}
