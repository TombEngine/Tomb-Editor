using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Nickelony.Toolkit.QuickPick;
using Nickelony.Toolkit.QuickPick.Wpf;
using TombLib.Workbench.Tests.Infrastructure;
using TombLib.Workbench.Wpf.Theming;

namespace TombLib.Workbench.Tests.Palette;

[TestClass]
public class QuickPickBoxLookTests
{
    [TestMethod]
    public void TheRowsAreAsWideAsTheEntryAboveThemWithTheDarkUIListBoxStyleInTheApplication()
    {
        WpfTestHost.Run(() =>
        {
            NickelonyThemeBridge.Install();

            try
            {
                var box = new QuickPickBox { Width = 560, Placeholder = "Type" };

                box.Rows =
                [
                    new QuickPickRowModel(QuickPickRow.ForItem(new QuickPickItem("a", "Save") { Description = "File" })),
                    new QuickPickRowModel(QuickPickRow.ForItem(new QuickPickItem("b", "Cut") { Description = "Edit" }))
                ];

                var window = new Window { Content = new Border { Child = box }, Width = 640, Height = 260, Left = -10000, Top = -10000, WindowStyle = WindowStyle.None, ShowInTaskbar = false, ShowActivated = false };

                window.Show();

                try
                {
                    window.UpdateLayout();

                    var input = (TextBox)box.Template.FindName("PART_Input", box);
                    ListBoxItem row = Descendants(box).OfType<ListBoxItem>().First();

                    Assert.AreEqual(input.ActualWidth, row.ActualWidth, 0.01, "The row list of the Toolkit has a style of its own, so the DarkUI list box style leaves no padding around the rows.");
                }
                finally
                {
                    window.Close();
                }
            }
            finally
            {
                NickelonyThemeBridge.Uninstall();
            }
        });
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
