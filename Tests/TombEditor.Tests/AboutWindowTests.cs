using DarkUI.WPF;
using DarkUI.WPF.CustomControls;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using TestSupport;
using TombLib.Updates;
using TombLib.WPF.Dialogs.Licenses;
using TombLib.WPF.Features.About;

namespace TombEditor.Tests;

/// <summary>The About window lists the components that the program uses, and the full text of each license can be read, in both themes and on a small screen.</summary>
[TestClass]
[DoNotParallelize]
public class AboutWindowTests
{
    [TestMethod]
    [DataRow(Theme.Dark)]
    [DataRow(Theme.Light)]
    public void TheTableHasTheComponentsOfTheProgram(Theme theme)
        => WithTheme(theme, static () =>
        {
            foreach (SuiteApp app in SuiteApp.All)
            {
                var window = new AboutWindow(new DrawingImage(), app);

                try
                {
                    window.Show();
                    window.UpdateLayout();

                    DataGrid grid = Descendants<DataGrid>(window).Single();
                    string[] expected = [.. ShippedComponentList.Load(ShippedComponentList.ProgramFolder).GetComponentsOf(app).Select(static component => component.Name)];
                    string[] rows = [.. grid.Items.Cast<ShippedComponentItemViewModel>().Select(static item => item.Component.Name)];

                    CollectionAssert.AreEqual(expected, rows, app.DisplayName);
                    Assert.IsTrue(grid.ActualHeight is > 60 and <= 220, $"The table is {grid.ActualHeight} high.");
                    Assert.IsTrue(Descendants<DataGridRow>(grid).Count() < expected.Length, "The table makes only the rows that are shown.");

                    DataGridRow first = Descendants<DataGridRow>(grid).First();

                    StringAssert.StartsWith(AutomationProperties.GetName(first), expected[0]);
                    Assert.AreEqual("Components and licenses", UIElementAutomationPeer.CreatePeerForElement(grid).GetName());
                }
                finally
                {
                    window.Close();
                }
            }
        });

    [TestMethod]
    [DataRow(Theme.Dark)]
    [DataRow(Theme.Light)]
    public void TheLongestTextOpens(Theme theme)
        => WithTheme(theme, static () =>
        {
            ShippedComponentList list = ShippedComponentList.Load(ShippedComponentList.ProgramFolder);
            ShippedComponent longest = list.Components.MaxBy(component => list.ReadText(component).Length)!;
            string text = list.ReadText(longest);
            var window = new LicenseTextWindow(new ShippedComponentItemViewModel(longest, "Not stated"), text);

            try
            {
                window.Show();
                window.UpdateLayout();

                var box = (TextBox)window.FindName("licenseText");

                Assert.IsTrue(text.Length > 100_000);
                Assert.AreEqual(text, box.Text);
                Assert.IsTrue(box.IsReadOnly);
                Assert.IsTrue(box.IsKeyboardFocusWithin || !window.IsActive, "The keyboard scrolls the text at once.");
                Assert.IsTrue(box.ActualHeight > window.ActualHeight / 2, $"The text is {box.ActualHeight} high in a window of {window.ActualHeight}.");
                Assert.IsTrue(box.ExtentHeight > box.ViewportHeight);
                Assert.AreEqual(((SolidColorBrush)window.FindResource("Brush_Surface")).Color, ((SolidColorBrush)window.Background).Color);

                Button close = Descendants<Button>(Descendants<DialogFooter>(window).Single()).Single();

                Assert.IsTrue(close.IsCancel);
            }
            finally
            {
                window.Close();
            }
        });

    [TestMethod]
    public void ASmallScreenTakesTheHeightFromTheTable()
        => StaUiThread.Run(static () =>
        {
            var window = new AboutWindow(new DrawingImage(), SuiteApp.TombEditor);

            try
            {
                window.Show();
                window.MaxHeight = window.ActualHeight - 90;
                window.UpdateLayout();

                foreach (ButtonBase button in Descendants<ButtonBase>((DependencyObject)window.Content).Where(static button => button is Button && button.TemplatedParent is null))
                {
                    double bottom = button.TranslatePoint(new Point(0, button.ActualHeight), window).Y;

                    Assert.IsTrue(bottom <= window.ActualHeight, $"\"{button.Content}\" ends at {bottom} in a window of {window.ActualHeight}.");
                }

                Assert.IsTrue(Descendants<DataGrid>(window).Single().ActualHeight >= 60);
            }
            finally
            {
                window.Close();
            }
        });

    private static void WithTheme(Theme theme, Action action)
        => StaUiThread.Run(() =>
        {
            ThemeManager.Apply(theme);

            try
            {
                action();
            }
            finally
            {
                ThemeManager.Apply(Theme.Dark);
            }
        });

    private static IEnumerable<T> Descendants<T>(DependencyObject root) where T : DependencyObject
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            DependencyObject child = VisualTreeHelper.GetChild(root, i);

            if (child is T match)
                yield return match;

            foreach (T descendant in Descendants<T>(child))
                yield return descendant;
        }
    }
}
