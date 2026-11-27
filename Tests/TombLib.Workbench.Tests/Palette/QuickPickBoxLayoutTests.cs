using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Nickelony.Toolkit.QuickPick;
using Nickelony.Toolkit.QuickPick.Wpf;
using TombLib.Workbench.Tests.Infrastructure;
using TombLib.Workbench.Wpf.Palette;

namespace TombLib.Workbench.Tests.Palette;

[TestClass]
public class QuickPickBoxLayoutTests
{
    [TestMethod]
    public void TheRowsAreAsWideAsTheEntryAboveThemOnlyWithTheLayoutFix()
    {
        WpfTestHost.Run(() =>
        {
            double withoutFix = MeasureEntryMinusRow(static _ => { });
            double withFix = MeasureEntryMinusRow(QuickPickBoxLayout.AlignRowsWithEntry);

            Assert.AreEqual(2.0, withoutFix, 0.01, "The row list of the Toolkit is 1 px narrower than the entry at each side without the fix (an upstream cause).");
            Assert.AreEqual(0.0, withFix, 0.01, "The rows are as wide as the entry.");
        });
    }

    [TestMethod]
    public void TheRowsHaveAHoverFillOnlyWithTheLayoutFix()
    {
        WpfTestHost.Run(() =>
        {
            Assert.IsFalse(HasHoverFill(static _ => { }), "The row style of the Toolkit has no hover look (an upstream cause).");
            Assert.IsTrue(HasHoverFill(QuickPickBoxLayout.AlignRowsWithEntry), "The rows of the fixed box have the hover fill, hidden while the pointer is elsewhere.");
        });
    }

    private static bool HasHoverFill(Action<QuickPickBox> prepare)
    {
        var box = new QuickPickBox { Width = 560, Placeholder = "Type" };

        box.Rows = [new QuickPickRowModel(QuickPickRow.ForItem(new QuickPickItem("a", "Save") { Description = "File" }))];

        prepare(box);

        var window = new Window { Content = new Border { Child = box }, Width = 640, Height = 260, Left = -10000, Top = -10000, WindowStyle = WindowStyle.None, ShowInTaskbar = false, ShowActivated = false };

        window.Show();

        try
        {
            window.UpdateLayout();

            ListBoxItem row = Descendants(box).OfType<ListBoxItem>().First();

            return row.Template.FindName("HoverFill", row) is UIElement { Visibility: Visibility.Hidden };
        }
        finally
        {
            window.Close();
        }
    }

    private static double MeasureEntryMinusRow(Action<QuickPickBox> prepare)
    {
        var box = new QuickPickBox { Width = 560, Placeholder = "Type" };

        box.Rows =
        [
            new QuickPickRowModel(QuickPickRow.ForItem(new QuickPickItem("a", "Save") { Description = "File" })),
            new QuickPickRowModel(QuickPickRow.ForItem(new QuickPickItem("b", "Cut") { Description = "Edit" }))
        ];

        prepare(box);

        var window = new Window { Content = new Border { Child = box }, Width = 640, Height = 260, Left = -10000, Top = -10000, WindowStyle = WindowStyle.None, ShowInTaskbar = false, ShowActivated = false };

        window.Show();

        try
        {
            window.UpdateLayout();

            var input = (TextBox)box.Template.FindName("PART_Input", box);
            ListBoxItem row = Descendants(box).OfType<ListBoxItem>().First();

            return input.ActualWidth - row.ActualWidth;
        }
        finally
        {
            window.Close();
        }
    }

    private static IEnumerable<DependencyObject> Descendants(DependencyObject root)
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            DependencyObject child = VisualTreeHelper.GetChild(root, i);

            yield return child;

            foreach (DependencyObject deeper in Descendants(child))
                yield return deeper;
        }
    }
}
