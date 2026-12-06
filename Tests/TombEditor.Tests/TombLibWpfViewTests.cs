using DarkUI.WPF;
using DarkUI.WPF.CustomControls;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using TombLib.LuaProperties;
using TombLib.WPF;
using TombLib.WPF.CustomControls;
using TombLib.WPF.Dialogs;
using TombLib.WPF.Features.About;
using TombLib.WPF.ViewModels;
using TombLib.WPF.Views;

namespace TombEditor.Tests;

/// <summary>
/// The views of TombLib.WPF, which Tomb Editor and WadTool share. They load on a test application that has the DarkUI.WPF resources, and the
/// parts that read the theme follow a change of it.
/// </summary>
[TestClass]
[DoNotParallelize]
public class TombLibWpfViewTests
{
    // These views read the running editor or a wad, which a unit test has not started.
    private static readonly HashSet<string> s_viewsThatNeedTheEditor = [];

    [TestMethod]
    public void EveryDialogViewAndControlOfTheLibraryLoadsItsXaml()
    {
        var failures = new List<string>();

        UiThread.Run(() =>
        {
            var candidates = typeof(WPFInitializer).Assembly.GetTypes()
                .Where(type => !type.IsAbstract && type.IsPublic && (type.IsSubclassOf(typeof(DialogView)) || type.IsSubclassOf(typeof(UserControl))))
                .Where(type => type.GetConstructor(Type.EmptyTypes) is not null && !s_viewsThatNeedTheEditor.Contains(type.Name));

            foreach (var type in candidates)
            {
                try
                {
                    Assert.IsNotNull(Activator.CreateInstance(type));
                }
                catch (Exception exception)
                {
                    failures.Add(type.Name + ": " + exception.GetBaseException().Message);
                }
            }
        });

        Assert.AreEqual(0, failures.Count, string.Join("; ", failures));
    }

    [TestMethod]
    public void TheEmptyPropertyGrid_ShowsItsMessageInTheMutedTextColour_AndFollowsTheTheme()
    {
        UiThread.Run(() =>
        {
            var viewModel = new LuaPropertyGridViewModel { StatusMessage = "Nothing here." };
            var grid = new LuaPropertyGridControl { ViewModel = viewModel };
            var window = Host(grid);

            try
            {
                EmptyState emptyState = Descendants<EmptyState>(grid).Single();
                TextBlock message = Descendants<TextBlock>(emptyState).Single(text => text.Text == "Nothing here.");

                Assert.AreEqual(Visibility.Visible, emptyState.Visibility);
                AssertBrushIs("Brush_Text_Muted", message.Foreground);

                ThemeManager.Apply(Theme.Light);
                grid.UpdateLayout();

                AssertBrushIs("Brush_Text_Muted", message.Foreground);
            }
            finally
            {
                ThemeManager.Apply(Theme.Dark);
                window.Close();
            }
        });
    }

    [TestMethod]
    public void ACategoryOfThePropertyGrid_HasASectionHeaderWithMutedCaptionText()
    {
        UiThread.Run(() =>
        {
            var viewModel = new LuaPropertyGridViewModel();

            viewModel.Load(
                [new LuaPropertyDefinition { DisplayName = "Damage", InternalName = "damage", Category = "Battle", Type = LuaPropertyType.Float }],
                container: null);

            var grid = new LuaPropertyGridControl { ViewModel = viewModel };
            var window = Host(grid);

            try
            {
                SectionHeader header = Descendants<SectionHeader>(grid).Single();
                TextBlock caption = Descendants<TextBlock>(header).Single(text => text.Text == "Battle");

                Assert.AreEqual(Visibility.Visible, header.Visibility);
                AssertBrushIs("Brush_Text_Muted", caption.Foreground);
                Assert.AreEqual(Application.Current.Resources["Metric_CaptionFontSize"], caption.FontSize);
            }
            finally
            {
                window.Close();
            }
        });
    }

    [TestMethod]
    public void TheGeometrySettingsWindow_LaysOutItsTwoColumnsWithTheSpacedGridOfDarkUI()
    {
        UiThread.Run(() =>
        {
            var view = new GeometryIOSettingsWindow();

            view.Measure(new Size(400, double.PositiveInfinity));
            view.Arrange(new Rect(0, 0, 400, view.DesiredSize.Height));
            view.UpdateLayout();

            SpacedGrid twoColumns = Descendants<SpacedGrid>(view).First(grid => grid.ColumnDefinitions.Count == 2);

            Assert.AreEqual(twoColumns.ColumnDefinitions[0].ActualWidth, twoColumns.ColumnDefinitions[1].ActualWidth, 1.0);
            Assert.IsTrue(twoColumns.ColumnDefinitions[0].ActualWidth > 100.0, "A column of the settings has no room.");
        });
    }

    [TestMethod]
    public void TheAboutWindow_HasADialogFooterAndAHeaderOnTheSunkenSurface()
    {
        UiThread.Run(() =>
        {
            var window = new AboutWindow(new DrawingImage());

            try
            {
                var content = (FrameworkElement)window.Content;

                content.Measure(new Size(700, double.PositiveInfinity));
                content.Arrange(new Rect(0, 0, 700, content.DesiredSize.Height));
                content.UpdateLayout();

                DialogFooter footer = Descendants<DialogFooter>(content).Single();
                Button ok = Descendants<Button>(footer).Single(button => Equals(button.Content, "OK"));
                Grid header = Descendants<Grid>(content).First(grid => DockPanel.GetDock(grid) == Dock.Top);

                Assert.IsTrue(ok.IsDefault);
                Assert.IsTrue(ok.IsCancel);
                Assert.IsInstanceOfType(footer.LeadingContent, typeof(TextBlock));
                AssertBrushIs("Brush_Surface_Sunken", header.Background);
            }
            finally
            {
                window.Close();
            }
        });
    }

    [TestMethod]
    public void TheWadTreeViewWithoutAWad_ShowsAnEmptyState_AndAFailedSearchFlashesTheStatusError()
    {
        UiThread.Run(() =>
        {
            var tree = new WadTreeView();
            var window = Host(tree);

            try
            {
                EmptyState emptyState = Descendants<EmptyState>(tree).Single();
                var search = (TextBox)tree.FindName("tbSearch");

                Assert.AreEqual("Click here to load new wad file.", emptyState.Message);
                Assert.AreEqual(Visibility.Visible, ((Border)tree.FindName("emptyPanel")).Visibility);
                Assert.AreEqual(StatusSeverity.None, Status.GetSeverity(search));

                MethodInfo flash = typeof(WadTreeView).GetMethod("FlashSearchFailure", BindingFlags.Instance | BindingFlags.NonPublic)
                    ?? throw new InvalidOperationException("WadTreeView has no FlashSearchFailure.");

                flash.Invoke(tree, null);

                Assert.AreEqual(StatusSeverity.Error, Status.GetSeverity(search));
            }
            finally
            {
                window.Close();
            }
        });
    }

    private static Window Host(FrameworkElement content)
    {
        var window = new Window { Content = content, Width = 400, Height = 300 };

        // The window is never shown: it makes the content a part of the tree that a change of the application resources reaches.
        content.Measure(new Size(400, 300));
        content.Arrange(new Rect(0, 0, 400, 300));
        content.UpdateLayout();

        return window;
    }

    private static void AssertBrushIs(string key, Brush? actual)
    {
        var expected = (SolidColorBrush)Application.Current.FindResource(key);

        Assert.IsInstanceOfType(actual, typeof(SolidColorBrush));
        Assert.AreEqual(expected.Color, ((SolidColorBrush)actual).Color, "The brush is not " + key + ".");
    }

    private static List<T> Descendants<T>(DependencyObject root)
        where T : DependencyObject
    {
        var found = new List<T>();

        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            DependencyObject child = VisualTreeHelper.GetChild(root, i);

            if (child is T match)
                found.Add(match);

            found.AddRange(Descendants<T>(child));
        }

        return found;
    }
}
