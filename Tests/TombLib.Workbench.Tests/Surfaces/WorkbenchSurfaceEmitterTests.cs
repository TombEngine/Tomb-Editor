using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using DarkUI.WPF;
using Nickelony.Toolkit.AsyncCoordination.Wpf;
using Nickelony.Toolkit.Commands;
using Nickelony.Toolkit.Commands.Surface;
using Nickelony.Toolkit.KeyBindings;
using TombLib.Icons;
using TombLib.Workbench.Keys;
using TombLib.Workbench.Surfaces;
using TombLib.Workbench.Tests.Infrastructure;
using TombLib.Workbench.Wpf.Surfaces;

namespace TombLib.Workbench.Tests.Surfaces;

[TestClass]
public class WorkbenchSurfaceEmitterTests
{
    [TestMethod]
    public void CreateMenu_WritesTheMenuWithShortcutsIconsAndAccessKeys()
    {
        WpfTestHost.Run(() => WithEmitter((kit, surface, emitter) =>
        {
            Menu menu = emitter.CreateMenu();

            Assert.AreEqual(1, menu.Items.Count);

            var file = (MenuItem)menu.Items[0];
            var import = (MenuItem)file.Items[0];

            Assert.AreEqual("File", file.Header);
            Assert.AreEqual("_Import", import.Header);
            Assert.AreEqual("F10", import.InputGestureText, "The shortcut text comes from the key bindings.");
            Assert.IsInstanceOfType(import.Icon, typeof(Image));
            Assert.IsInstanceOfType(((Image)import.Icon).Source, typeof(DrawingImage), "TombLib.Icons are vector images.");
            Assert.IsInstanceOfType(file.Items[1], typeof(Separator), "A command that begins a group puts a separator before it.");
            Assert.IsNull(((MenuItem)file.Items[5]).Icon, "A command with no icon key shows none.");
        }));
    }

    [TestMethod]
    public void CreateMenu_ShowsTheNewShortcutAfterARebinding()
    {
        WpfTestHost.Run(() => WithEmitter((kit, surface, emitter) =>
        {
            Menu menu = emitter.CreateMenu();
            var import = (MenuItem)((MenuItem)menu.Items[0]).Items[0];

            Assert.AreEqual("F10", import.InputGestureText);

            WpfTestHost.Await(kit.Keys.Service.ApplyAsync("ui.import", [new KeyChord(KeyTestKit.F9)]));
            WpfTestHost.Flush();

            Assert.AreEqual("F9", import.InputGestureText, "BindingsChanged refreshes the surface, and the control follows it.");
        }));
    }

    [TestMethod]
    public void CreateMenu_DisablesACommandThatIsUnavailableAndSaysWhy()
    {
        WpfTestHost.Run(() => WithEmitter((kit, surface, emitter) =>
        {
            Menu menu = emitter.CreateMenu();
            var disabled = (MenuItem)((MenuItem)menu.Items[0]).Items[3];

            Assert.IsFalse(disabled.IsEnabled);
            Assert.AreEqual("Not now.", disabled.ToolTip);
        }));
    }

    [TestMethod]
    public void CreateMenu_RunsTheCommandOfAClickedItem()
    {
        WpfTestHost.Run(() => WithEmitter((kit, surface, emitter) =>
        {
            Menu menu = emitter.CreateMenu();
            var import = (MenuItem)((MenuItem)menu.Items[0]).Items[0];

            var ran = new List<string>();

            kit.Host.Ran += (_, e) => ran.Add($"{e.Request.CommandId} {e.Result.Outcome}");

            Assert.IsTrue(import.Command.CanExecute(null));

            import.Command.Execute(null);

            CollectionAssert.AreEqual(new[] { "ui.import Completed" }, ran);
        }));
    }

    [TestMethod]
    public void CreateToolbar_WritesIconButtonsAndToggleButtonsWithTooltips()
    {
        WpfTestHost.Run(() => WithEmitter((kit, surface, emitter) =>
        {
            ToolBar toolbar = emitter.CreateToolbar("Main");

            Assert.AreEqual(4, toolbar.Items.Count);

            var import = (Button)toolbar.Items[0];
            var toggle = (ToggleButton)toolbar.Items[3];

            Assert.IsInstanceOfType(import.Content, typeof(Image), "The toolbar shows the icon, as the editors do.");
            Assert.AreEqual("Import (F10)", import.ToolTip, "The tooltip names the command and its shortcut.");
            Assert.IsInstanceOfType(toolbar.Items[1], typeof(Separator), "A group break is a separator.");
            Assert.IsInstanceOfType(toolbar.Items[2], typeof(Button));
            Assert.IsTrue(toggle.IsChecked == true, "A checked command shows as a pressed toggle.");
        }));
    }

    [TestMethod]
    public void CreateToolbar_UsesTheDarkUiStyleOfEveryControl()
    {
        WpfTestHost.Run(() => WithEmitter((kit, surface, emitter) =>
        {
            Menu menu = emitter.CreateMenu();
            ToolBarTray tray = emitter.CreateToolbarTray("Main");
            var host = new StackPanel();

            host.Children.Add(menu);
            host.Children.Add(tray);

            var window = new Window { Content = host, Width = 400, Height = 150, Left = -10000, Top = -10000, ShowActivated = false, ShowInTaskbar = false };

            try
            {
                window.Show();
                window.UpdateLayout();

                var backgroundOfTray = (SolidColorBrush)tray.Background;
                var expected = (SolidColorBrush)Application.Current.FindResource("Brush_Background");

                Assert.AreEqual(expected.Color, backgroundOfTray.Color, "The tray takes the DarkUI tray style.");
                Assert.AreEqual(typeof(Menu), menu.GetType(), "A subclass would escape the implicit style.");
                Assert.AreEqual(typeof(ToolBar), tray.ToolBars[0].GetType(), "A subclass would escape the implicit style.");
                Assert.IsTrue(tray.ToolBars[0].ActualWidth > 0 && menu.ActualHeight > 0, "The controls are laid out.");
            }
            finally
            {
                window.Close();
            }
        }));
    }

    [TestMethod]
    public void CreateToolbar_CollapsesWhileItHasNoCommandAndAppearsWhenOneIsPlaced()
    {
        WpfTestHost.Run(() => WithEmitter((kit, surface, emitter) =>
        {
            ToolBar late = emitter.CreateToolbar("Late");

            Assert.AreEqual(Visibility.Collapsed, late.Visibility, "An empty group draws no grip.");

            IDisposable module = kit.Host.Register("late", [Cmd("late.one", "One", null, "Late", "Late")]);

            Assert.AreEqual(1, late.Items.Count);
            Assert.AreEqual(Visibility.Visible, late.Visibility);

            module.Dispose();

            Assert.AreEqual(Visibility.Collapsed, late.Visibility);
        }));
    }

    [TestMethod]
    public void CreateToolbarTray_WritesOneToolBarPerName()
    {
        WpfTestHost.Run(() => WithEmitter((kit, surface, emitter) =>
        {
            ToolBarTray tray = emitter.CreateToolbarTray("Main", "Other");

            Assert.AreEqual(2, tray.ToolBars.Count);
            Assert.AreEqual(Orientation.Horizontal, tray.Orientation);
            Assert.AreEqual(4, tray.ToolBars[0].Items.Count);
            Assert.AreEqual(1, tray.ToolBars[1].Items.Count);
        }));
    }

    [TestMethod]
    public void CreateContextMenu_AppliesTheDarkUiStyleAndListsTheEntriesWhenItOpens()
    {
        WpfTestHost.Run(() => WithEmitter((kit, surface, emitter) =>
        {
            ContextMenu menu = emitter.CreateContextMenu(() => ["ui.import", ContextMenuEntry.Separator, "ui.export"]);
            var target = new Button { Content = "target", ContextMenu = menu };
            var window = new Window { Content = target, Width = 200, Height = 100, Left = -10000, Top = -10000, ShowActivated = false, ShowInTaskbar = false };

            try
            {
                window.Show();

                Assert.IsNotNull(menu.Style, "The style of ContextMenu is applied by reference, because the emitted menu is a subclass.");
                Assert.AreEqual(typeof(ContextMenu), menu.Style.TargetType);
                Assert.AreSame(Application.Current.FindResource(typeof(ContextMenu)), menu.Style);

                menu.PlacementTarget = target;
                menu.IsOpen = true;

                Assert.AreEqual(3, menu.Items.Count);
                Assert.AreEqual("F10", ((MenuItem)menu.Items[0]).InputGestureText);
                Assert.IsInstanceOfType(menu.Items[1], typeof(Separator));

                menu.IsOpen = false;
            }
            finally
            {
                window.Close();
            }
        }));
    }

    [TestMethod]
    public void CreateContextMenu_StaysClosedWhenThereIsNothingToList()
    {
        WpfTestHost.Run(() => WithEmitter((kit, surface, emitter) =>
        {
            ContextMenu menu = emitter.CreateContextMenu(() => []);
            var target = new Button { ContextMenu = menu };
            var window = new Window { Content = target, Width = 200, Height = 100, Left = -10000, Top = -10000, ShowActivated = false, ShowInTaskbar = false };

            try
            {
                window.Show();

                menu.PlacementTarget = target;
                menu.IsOpen = true;
                WpfTestHost.Flush();

                Assert.IsFalse(menu.IsOpen, "An empty list does not open the menu.");
            }
            finally
            {
                window.Close();
            }
        }));
    }

    [TestMethod]
    public void IconFactory_LoadsTombLibIconsAndAnswersNullForAKeyThatNamesNothing()
    {
        WpfTestHost.Run(() =>
        {
            var icons = new WorkbenchIconFactory();

            var found = icons.Create("Actions/Merge") as Image;

            Assert.IsNotNull(found);
            Assert.IsInstanceOfType(found.Source, typeof(DrawingImage));
            Assert.IsNull(icons.Create("Actions/DoesNotExist"), "A missing icon never stops a menu from opening.");
            Assert.IsNull(icons.Create("not a path"));
            Assert.IsNull(icons.Create(string.Empty));
            Assert.IsNull(icons.Create("pack://application:,,,/DarkUI.WPF;component/Resources/missing.png"));
        });
    }

    [TestMethod]
    public void IconFactory_LoadsAPngResourceByUri()
    {
        WpfTestHost.Run(() =>
        {
            var icons = new WorkbenchIconFactory();

            var image = icons.Create("pack://application:,,,/DarkUI.WPF;component/Resources/search-16.png") as Image;

            Assert.IsNotNull(image, "The PNG resources of the studio are named by their pack URI.");
            Assert.IsInstanceOfType(image.Source, typeof(System.Windows.Media.Imaging.BitmapSource));
            Assert.IsTrue(image.Source.IsFrozen);
        });
    }

    [TestMethod]
    public void IconFactory_AsksTheHostResolverFirst()
    {
        WpfTestHost.Run(() =>
        {
            var replacement = new System.Windows.Media.Imaging.WriteableBitmap(1, 1, 96, 96, PixelFormats.Bgra32, null);
            var icons = new WorkbenchIconFactory(key => key == "studio/custom" ? replacement : null);

            var custom = icons.Create("studio/custom") as Image;

            Assert.IsNotNull(custom);
            Assert.AreSame(replacement, custom.Source);
            Assert.IsNotNull(icons.Create("Actions/Merge"), "A key the resolver leaves alone goes to the built-in rules.");
        });
    }

    [TestMethod]
    public void IconFactory_ReloadsAnIconInAWindowWhenTheThemeInvertsTheGlyphs()
    {
        WpfTestHost.Run(() =>
        {
            ThemeManager.Apply(Theme.Dark);

            var icons = new WorkbenchIconFactory();
            var icon = (Image)icons.Create("Actions/Merge")!;
            var window = new Window { Content = icon, Width = 100, Height = 100, Left = -10000, Top = -10000, ShowActivated = false, ShowInTaskbar = false };

            try
            {
                window.Show();

                ImageSource dark = icon.Source;

                ThemeManager.Apply(Theme.Light);
                WpfTestHost.Flush();

                Assert.AreNotSame(dark, icon.Source, "Light palettes need dark glyphs, so the icon is loaded again.");

                ThemeManager.Apply(Theme.Dark);
                WpfTestHost.Flush();

                Assert.AreSame(dark, icon.Source, "The loaded images are cached per inversion.");
            }
            finally
            {
                window.Close();
                ThemeManager.Apply(Theme.Dark);
            }
        });
    }

    private static CommandDescriptor Cmd(
        string id,
        string title,
        string? icon,
        string menu,
        string? toolbar,
        bool beginsGroup = false,
        bool toolbarBeginsGroup = false,
        bool isChecked = false,
        bool available = true)
    {
        CommandDescriptor descriptor = CommandDescriptor
            .CreateWithoutResult(id, CommandKind.Action, (_, _) => Task.CompletedTask)
            .WithTitle(title)
            .WithAccessKey(title[0])
            .WithMenuPlacement(menu, beginsGroup);

        if (icon is not null)
            descriptor = descriptor.WithIcon(icon);

        if (toolbar is not null)
            descriptor = descriptor.WithToolbarPlacement(toolbar, toolbarBeginsGroup);

        if (isChecked)
            descriptor = descriptor.WithChecked(() => true);

        if (!available)
            descriptor = descriptor.WithAvailability(() => "Not now.");

        return descriptor;
    }

    private static void WithEmitter(Action<KeyTestKit, WorkbenchSurface, WorkbenchSurfaceEmitter> test)
    {
        var kit = new KeyTestKit();

        kit.CreateAsync().GetAwaiter().GetResult();

        // Commands are never registered twice, and the key bindings of the test commands come with a service created after them.
        kit.Host.Register(
            "ui",
            [
                Cmd("ui.import", "Import", "General/Import", "File", "Main"),
                Cmd("ui.export", "Export", "General/Export", "File", "Main", beginsGroup: true, toolbarBeginsGroup: true),
                Cmd("ui.disabled", "Disabled one", "Actions/Slide", "File", "Other", available: false),
                Cmd("ui.draw", "Draw objects", "Actions/DrawObjects", "File", "Main", isChecked: true),
                Cmd("ui.plain", "Plain", null, "File", null)
            ]);

        // The toolbar of the test has the import button, the export button, the checked toggle and a group break before it.
        WorkbenchKeyBindings keys = WorkbenchKeyBindings.CreateAsync(
            kit.Host,
            [WorkbenchKeyBinding.Create("ui.import", KeyScope.Global, KeyTestKit.F10), WorkbenchKeyBinding.Create("ui.export", KeyScope.Global)],
            new MemoryOverrideStore(),
            kit.Focus,
            new WorkbenchKeyBindingsOptions { Dispatcher = UiDispatcher.FromCurrent() }).GetAwaiter().GetResult();

        kit.Keys = keys;

        using var surface = new WorkbenchSurface(kit.Host, keys);

        test(kit, surface, new WorkbenchSurfaceEmitter(surface, new WorkbenchIconFactory()));
    }
}
