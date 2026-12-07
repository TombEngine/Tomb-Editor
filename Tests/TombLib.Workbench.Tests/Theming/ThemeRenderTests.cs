using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using DarkUI.WPF;
using ICSharpCode.AvalonEdit;
using Nickelony.CodeKit.Editor.Wpf.FindReplace;
using Nickelony.Toolkit.MessageBox;
using Nickelony.Toolkit.QuickPick;
using Nickelony.Toolkit.QuickPick.Wpf;
using Nickelony.Toolkit.TreeList;
using Nickelony.Toolkit.TreeList.Wpf;
using TestSupport;
using TombLib.Workbench.Commands;
using TombLib.Workbench.Palette;
using TombLib.Workbench.Tests.Infrastructure;
using TombLib.Workbench.Wpf.Dialogs;
using TombLib.Workbench.Wpf.Palette;
using TombLib.Workbench.Wpf.Theming;
using LanguageFeaturesKeys = Nickelony.CodeKit.LanguageFeatures.Wpf.LanguageFeaturesResourceKeys;

namespace TombLib.Workbench.Tests.Theming;

/// <summary>
/// Renders the Nickelony controls offscreen on Dark, Black, Light and Classic (the PNGs land in
/// <see cref="ThemeTestKit.RenderFolder"/> for a person to look at) and checks what a render can prove: that the ink of a control is
/// readable on its background.
/// </summary>
[TestClass]
public class ThemeRenderTests
{
    [TestMethod]
    public void TheQuickPickBoxReadsOnEveryTheme()
    {
        OnEveryTheme(theme =>
        {
            var box = new QuickPickBox { Width = 560, Placeholder = "Type the name of a command to run" };

            box.Rows =
            [
                new QuickPickRowModel(QuickPickRow.ForSeparator("recently used")),
                new QuickPickRowModel(QuickPickRow.ForItem(new QuickPickItem("file.save", "Save") { Description = "File", TrailingText = "Ctrl+S" })),
                new QuickPickRowModel(QuickPickRow.ForItem(new QuickPickItem("edit.cut", "Cut") { Description = "Edit", Detail = "Nothing is selected.", IsEnabled = false })),
                new QuickPickRowModel(QuickPickRow.ForItem(new QuickPickItem("build.run", "Build Project") { Description = "Build", TrailingText = "F5" }))
            ];

            var host = new Border { Child = box, Background = (Brush)Application.Current.FindResource("Brush_Background"), Padding = new Thickness(8) };

            RenderInWindow(host, 600, 220, "quickpick", theme);
        });
    }

    [TestMethod]
    public void ThePaletteWithAnActiveRowReadsOnEveryTheme()
    {
        OnEveryTheme(theme =>
        {
            using var commands = new CommandHost();

            commands.Register(
                "ui",
                [
                    SurfaceTestKit.Cmd("file.save", "Save", null, "File", null),
                    SurfaceTestKit.Cmd("file.saveAll", "Save All", null, "File", null),
                    SurfaceTestKit.Cmd("build.run", "Build Project", null, "Build", null)
                ]);

            using var palette = new PaletteHost(commands) { GetShortcutText = static id => id == "file.save" ? "Ctrl+S" : null };
            var content = new Grid { Background = (Brush)Application.Current.FindResource("Brush_Background") };
            var window = new Window { Content = content, Width = 640, Height = 260, Left = -10000, Top = -10000, WindowStyle = WindowStyle.None, ShowInTaskbar = false, ShowActivated = false };

            window.Show();

            try
            {
                using var presenter = new WorkbenchPalettePresenter(palette, content);

                palette.Open(PaletteModes.Commands);
                WpfTestHost.WaitUntil(() => palette.Controller.State.Rows.Any(static row => row.Item is not null), "the palette to list");
                palette.Controller.MoveActiveRow(1, wrap: false);
                WpfTestHost.Flush();

                var bitmap = ThemeTestKit.Render(presenter.Box, presenter.Box.ActualWidth, presenter.Box.ActualHeight, "palette", theme);

                Assert.IsTrue(presenter.IsOpen);

                // The active row is the second command, Save: its text must read on the selection.
                TextBlock save = MessageBoxTestKit.FindDescendants<TextBlock>(presenter.Box).FirstOrDefault(static text => TextOf(text) == "Save")
                    ?? throw new AssertFailedException("No text \"Save\" in: " + string.Join(" | ", MessageBoxTestKit.FindDescendants<TextBlock>(presenter.Box).Select(static text => TextOf(text))));
                Rect bounds = save.TransformToAncestor(presenter.Box).TransformBounds(new Rect(0, 0, save.ActualWidth, save.ActualHeight));
                double contrast = ThemeTestKit.InkContrast(bitmap, new Int32Rect((int)bounds.X, (int)bounds.Y, (int)bounds.Width, (int)bounds.Height));

                ContrastReport.Record("ThemeRender", "palette active row text on the selection", theme.ToString(), "ink contrast of the render", contrast, ContrastReport.Secondary);
            }
            finally
            {
                window.Close();
            }
        });
    }

    [TestMethod]
    public void TheTreeListReadsOnEveryTheme()
    {
        OnEveryTheme(theme =>
        {
            Item[] roots = [new("src", [new("main.lua", []), new("util.lua", [])]), new("Script.txt", []), new("README.md", [])];
            var source = new DelegateTreeListSource<Item, string>(item => item.Name, () => roots, item => item.Children);

            using var controller = new TreeListController<Item, string>(source, new TreeListControllerHooks<Item> { DescribeItem = item => new TreeListItemDescriptor(item.Name) });

            WpfTestHost.Await(controller.ExpandAsync("src").ContinueWith(static _ => 0, TaskScheduler.Default));
            controller.SelectKeys(["main.lua"]);

            using var view = new TreeListView(controller) { Width = 320, Height = 160 };

            RenderInWindow(view, 320, 160, "treelist", theme);
        });
    }

    [TestMethod]
    public void TheFindBarReadsOnEveryTheme()
    {
        OnEveryTheme(theme =>
        {
            var editor = new TextEditor { Text = "a line of text", Width = 560, Height = 120 };
            var bar = new FindBar(editor);
            var grid = new Grid { Width = 560, Height = 120 };

            grid.Children.Add(editor);
            grid.Children.Add(bar);
            bar.Open(true);
            bar.Query = bar.Query with { Text = "nothing like this" };

            RenderInWindow(grid, 560, 120, "findbar", theme, bitmap =>
            {
                // The replace toggle is checked while the replace row is open: its glyph must read on the checked background.
                var toggle = (System.Windows.Controls.Primitives.ToggleButton)bar.Template.FindName("PART_ReplaceToggle", bar);
                Rect bounds = toggle.TransformToAncestor(grid).TransformBounds(new Rect(0, 0, toggle.ActualWidth, toggle.ActualHeight));
                double contrast = ThemeTestKit.InkContrast(bitmap, new Int32Rect((int)bounds.X + 2, (int)bounds.Y + 2, (int)bounds.Width - 4, (int)bounds.Height - 4));

                ContrastReport.Record("ThemeRender", "checked replace toggle glyph", theme.ToString(), "ink contrast of the render", contrast, ContrastReport.Secondary);
            });
        });
    }

    [TestMethod]
    public void TheFindBarHasNoRoundedPrimitiveOnEveryTheme()
    {
        OnEveryTheme(theme =>
        {
            var editor = new TextEditor { Text = "a line of text", Width = 560, Height = 120 };
            var bar = new FindBar(editor);
            var grid = new Grid { Width = 560, Height = 120 };

            grid.Children.Add(editor);
            grid.Children.Add(bar);
            bar.Open(true);

            RenderInWindow(grid, 560, 120, "findbar-square", theme, _ =>
            {
                var rounded = Descendants(bar).OfType<Border>().Where(static border => border.CornerRadius != default).ToList();

                // The frame of the whole bar is the one rounded element; every button, switch, box and the list of scopes is square on the palette.
                Assert.AreEqual(1, rounded.Count, $"{theme}: {string.Join(", ", rounded.Select(static border => border.GetType().Name + border.CornerRadius))}.");
                Assert.AreEqual(bar.CornerRadius, rounded[0].CornerRadius, $"{theme}.");

                foreach (string part in new[] { "PART_Next", "PART_NextMenu", "PART_Close", "PART_MatchCase", "PART_FindInput", "PART_Scope" })
                {
                    var element = (FrameworkElement)bar.Template.FindName(part, bar);

                    Assert.IsTrue(element.ActualHeight >= 20 && element.ActualHeight <= 26, $"{theme}: {part} is {element.ActualHeight} high.");
                }
            });
        });
    }

    private static IEnumerable<DependencyObject> Descendants(DependencyObject root)
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            DependencyObject child = VisualTreeHelper.GetChild(root, i);

            yield return child;

            foreach (DependencyObject descendant in Descendants(child))
                yield return descendant;
        }
    }

    [TestMethod]
    public void TheCompletionPopupAndItsTooltipReadOnEveryTheme()
    {
        OnEveryTheme(theme =>
        {
            var list = new ListBox { Width = 260, Height = 90, BorderThickness = new Thickness(0) };

            foreach (string name in new[] { "AddLevel", "AddItem", "AddTrigger" })
                list.Items.Add(name);

            list.SelectedIndex = 1;

            var popup = new Border { Child = list, Style = (Style)Application.Current.FindResource(LanguageFeaturesKeys.CompletionPresenterPopupStyle), Width = 270 };
            var panel = new StackPanel { Background = (Brush)Application.Current.FindResource("Brush_Background_Low"), Margin = new Thickness(8) };

            panel.Children.Add(popup);

            // A tooltip is a root of its own: it cannot be a child.
            var tooltip = new ToolTip { Content = "Adds a level to the project", Style = (Style)Application.Current.FindResource(LanguageFeaturesKeys.CompletionPresenterTooltipStyle) };

            ThemeTestKit.Render(panel, 300, 110, "completion", theme);
            ThemeTestKit.Render(tooltip, 220, 40, "completion-tooltip", theme);
        });
    }

    [TestMethod]
    public void AnOpenTopLevelMenuHeaderReadsOnEveryTheme()
    {
        OnEveryTheme(theme =>
        {
            var menu = new Menu();
            var file = new MenuItem { Header = "_File" };

            file.Items.Add(new MenuItem { Header = "_Save" });
            menu.Items.Add(file);
            menu.Items.Add(new MenuItem { Header = "_Edit" });

            var window = new Window { Content = menu, Width = 300, Height = 120, Left = -10000, Top = -10000, WindowStyle = WindowStyle.None, ShowInTaskbar = false, ShowActivated = false };

            window.Show();

            try
            {
                file.IsSubmenuOpen = true;
                WpfTestHost.Flush();

                var bitmap = ThemeTestKit.Render(menu, 300, 28, "menu-open", theme);

                // The header of File is the first item: sample its box, with a margin that keeps the edges out.
                double contrast = ThemeTestKit.InkContrast(bitmap, new Int32Rect(4, 4, (int)Math.Max(8, file.ActualWidth - 8), 18));

                ContrastReport.Record("ThemeRender", "open File header text on its highlight", theme.ToString(), "ink contrast of the render", contrast, ContrastReport.Secondary);
            }
            finally
            {
                window.Close();
            }
        });
    }

    [TestMethod]
    public void TheMessageBoxReadsOnEveryTheme()
    {
        OnEveryTheme(theme =>
        {
            var service = new WorkbenchMessageBoxService();
            double contrast = 0;

            MessageBoxTestKit.WhenBoxOpens(box =>
            {
                WpfTestHost.Flush();

                var bitmap = ThemeTestKit.Render(box, box.ActualWidth, box.ActualHeight, "messagebox", theme);

                // The message text sits in the upper part of the content, clear of the title bar and the buttons panel.
                contrast = ThemeTestKit.InkContrast(bitmap, new Int32Rect(94, 58, 110, 20));

                MessageBoxTestKit.Click(box, "Yes");
            });

            WpfTestHost.Await(service.ShowAsync("Replace the existing file?", "Replace", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2));

            ContrastReport.Record("ThemeRender", "message box text", theme.ToString(), "ink contrast of the render", contrast, ContrastReport.Secondary);
        });
    }

    [TestMethod]
    public void TheEmittedMenuAndToolbarReadOnEveryTheme()
    {
        OnEveryTheme(theme => SurfaceTestKit.WithEmitter((kit, surface, emitter) =>
        {
            Menu menu = emitter.CreateMenu();
            ToolBarTray tray = emitter.CreateToolbarTray("Main", "Other");
            var panel = new StackPanel { Background = (Brush)Application.Current.FindResource("Brush_Background") };

            panel.Children.Add(menu);
            panel.Children.Add(tray);

            var window = new Window { Content = panel, Width = 360, Height = 120, Left = -10000, Top = -10000, WindowStyle = WindowStyle.None, ShowInTaskbar = false, ShowActivated = false };

            window.Show();

            try
            {
                var file = (MenuItem)menu.Items[0];

                file.IsSubmenuOpen = true;
                WpfTestHost.Flush();

                var bitmap = ThemeTestKit.Render(panel, 360, 90, "emitted-menu-open", theme);
                double contrast = ThemeTestKit.InkContrast(bitmap, new Int32Rect(4, 4, (int)Math.Max(8, file.ActualWidth - 8), 18));

                ContrastReport.Record("ThemeRender", "emitted menu open File header text", theme.ToString(), "ink contrast of the render", contrast, ContrastReport.Secondary);

                file.IsSubmenuOpen = false;
                WpfTestHost.Flush();

                // The divider between the two toolbars is drawn for a person to look at.
                _ = ThemeTestKit.Render(panel, 360, 90, "emitted-toolbars", theme);
            }
            finally
            {
                window.Close();
            }
        }));
    }

    // The rows of the palette fill the text of a TextBlock as runs, which its Text property does not report.
    private static string TextOf(TextBlock text)
        => string.Concat(text.Inlines.OfType<System.Windows.Documents.Run>().Select(static run => run.Text));

    // Controls that draw by themselves, such as the tree list, need a window to lay out and load.
    private static void RenderInWindow(FrameworkElement content, double width, double height, string name, Theme theme, Action<System.Windows.Media.Imaging.BitmapSource>? check = null)
    {
        var window = new Window { Content = content, Width = width, Height = height, Left = -10000, Top = -10000, WindowStyle = WindowStyle.None, ShowInTaskbar = false, ShowActivated = false, Background = (Brush)Application.Current.FindResource("Brush_Background") };

        window.Show();

        try
        {
            WpfTestHost.Flush();
            check?.Invoke(ThemeTestKit.Render(content, width, height, name, theme));
        }
        finally
        {
            window.Content = null;
            window.Close();
        }
    }

    private static void OnEveryTheme(Action<Theme> render)
    {
        WpfTestHost.Run(() =>
        {
            try
            {
                foreach (Theme theme in ThemeTestKit.Themes)
                {
                    ThemeManager.Apply(theme);
                    render(theme);
                }
            }
            finally
            {
                ThemeManager.Apply(Theme.Dark);
            }
        });
    }

    private sealed record Item(string Name, IReadOnlyList<Item> Children);
}
