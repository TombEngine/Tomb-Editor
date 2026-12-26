using System.Windows;
using System.Windows.Automation;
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
        WpfTestHost.Run(() => SurfaceTestKit.WithEmitter((kit, surface, emitter) =>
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
        WpfTestHost.Run(() => SurfaceTestKit.WithEmitter((kit, surface, emitter) =>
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
        WpfTestHost.Run(() => SurfaceTestKit.WithEmitter((kit, surface, emitter) =>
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
        WpfTestHost.Run(() => SurfaceTestKit.WithEmitter((kit, surface, emitter) =>
        {
            Menu menu = emitter.CreateMenu();
            var import = (MenuItem)((MenuItem)menu.Items[0]).Items[0];

            var ran = new List<string>();

            kit.Host.CommandRunCompleted += (_, e) => ran.Add($"{e.Request.CommandId} {e.Result.Outcome}");

            Assert.IsTrue(import.Command.CanExecute(null));

            import.Command.Execute(null);

            CollectionAssert.AreEqual(new[] { "ui.import Completed" }, ran);
        }));
    }

    [TestMethod]
    public void CreateToolbar_WritesIconButtonsAndToggleButtonsWithTooltips()
    {
        WpfTestHost.Run(() => SurfaceTestKit.WithEmitter((kit, surface, emitter) =>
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
    public void CreateToolbar_NamesEachButtonByTheTitleOfItsCommand_AndGivesTheKeysAsTheAccelerator()
    {
        WpfTestHost.Run(() => SurfaceTestKit.WithEmitter((kit, surface, emitter) =>
        {
            ToolBar toolbar = emitter.CreateToolbar("Main");
            var import = (Button)toolbar.Items[0];
            var export = (Button)toolbar.Items[2];

            Assert.AreEqual("Import", AutomationProperties.GetName(import), "The name is the title, without the keys that the tooltip adds.");
            Assert.AreEqual("F10", AutomationProperties.GetAcceleratorKey(import));
            Assert.AreEqual("Export", AutomationProperties.GetName(export));
            Assert.AreEqual(string.Empty, AutomationProperties.GetAcceleratorKey(export), "A command with no key has no accelerator.");
            Assert.AreEqual("Draw objects", AutomationProperties.GetName((ToggleButton)toolbar.Items[3]));
        }));
    }

    [TestMethod]
    public void CreateToolbar_NamesTheButtonOfACommandThatIsRegisteredAfterTheToolbar()
    {
        WpfTestHost.Run(() => SurfaceTestKit.WithEmitter((kit, surface, emitter) =>
        {
            ToolBar toolbar = emitter.CreateToolbar("Main");

            // The surface fills the toolbar again: the buttons are new controls, and the new one must have its name.
            using IDisposable module = kit.Host.Register("late", [SurfaceTestKit.Cmd("late.one", "Late one", "General/Import", "File", "Main")]);

            WpfTestHost.Flush();

            ButtonBase[] buttons = [.. toolbar.Items.OfType<ButtonBase>()];

            Assert.AreEqual(4, buttons.Length, "Import, Export, the toggle and the new one.");
            Assert.IsTrue(buttons.Any(static button => AutomationProperties.GetName(button) == "Late one"), "The button that the refill added has its name.");
            Assert.IsTrue(buttons.All(static button => AutomationProperties.GetName(button).Length > 0), "Every button of the new fill has a name.");
        }));
    }

    [TestMethod]
    public void CreateToolbar_GivesTheReasonOfADisabledCommandAsItsHelpText_AndClearsItWhenTheCommandIsAvailable()
    {
        bool available = false;

        WpfTestHost.Run(() => SurfaceTestKit.WithEmitter((kit, surface, emitter) =>
        {
            ToolBar toolbar = emitter.CreateToolbar("Main");

            using IDisposable module = kit.Host.Register("gate", [SurfaceTestKit.Cmd("gate.one", "Gated", "General/Import", "File", "Main").WithAvailability(() => available ? null : "Not yet.")]);

            WpfTestHost.Flush();

            ButtonBase Gated()
                => toolbar.Items.OfType<ButtonBase>().Single(static button => AutomationProperties.GetName(button) == "Gated");

            Assert.AreEqual("Not yet.", AutomationProperties.GetHelpText(Gated()), "A reader is told why the button is off.");
            Assert.AreEqual(string.Empty, AutomationProperties.GetHelpText(toolbar.Items.OfType<ButtonBase>().First(static button => AutomationProperties.GetName(button) == "Import")), "A command that is available has no help text.");

            available = true;
            kit.Host.RaiseCommandStateChanged("gate.one");
            WpfTestHost.Flush();

            Assert.AreEqual(string.Empty, AutomationProperties.GetHelpText(Gated()), "The reason goes when the command becomes available.");

            available = false;
            kit.Host.RaiseCommandStateChanged("gate.one");
            WpfTestHost.Flush();

            Assert.AreEqual("Not yet.", AutomationProperties.GetHelpText(Gated()));
        }));
    }

    [TestMethod]
    public void CreateToolbar_DoesNotKeepTheButtonsThatARefillReplaced_AliveThroughTheirCommand()
    {
        WpfTestHost.Run(() => SurfaceTestKit.WithEmitter((kit, surface, emitter) =>
        {
            ToolBar toolbar = emitter.CreateToolbar("Main");
            WeakReference oldButton = ReferenceToFirstButton(toolbar);

            // The command of the first button lives on while the test holds it, as the commands of the surface live on while a refill replaces the buttons.
            SurfaceCommand command = surface.Surface.Toolbars.Single(static candidate => candidate.Name == "Main").Entries.OfType<SurfaceCommand>().First();

            // The refill makes new buttons for the commands that stay; the old ones are dropped.
            using IDisposable module = kit.Host.Register("late", [SurfaceTestKit.Cmd("late.one", "Late one", "General/Import", "File", "Main")]);

            WpfTestHost.Flush();

            Assert.IsFalse(IsIn(toolbar, oldButton), "The test needs a toolbar that was filled again.");

            for (int i = 0; i < 5 && oldButton.IsAlive; i++)
            {
                GC.Collect();
                GC.WaitForPendingFinalizers();
            }

            Assert.IsFalse(oldButton.IsAlive, "The command of the surface lives on, and must not hold a button that is gone.");
            GC.KeepAlive(command);
        }));
    }

    // The helpers keep the buttons out of the frame of the test: a debug build keeps every temporary of a method alive until it ends.
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    private static WeakReference ReferenceToFirstButton(ToolBar toolbar)
        => new(toolbar.Items[0]);

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    private static bool IsIn(ToolBar toolbar, WeakReference button)
        => toolbar.Items.Cast<object>().Any(item => ReferenceEquals(item, button.Target));

    [TestMethod]
    public void CreateToolbar_ChangesTheNamesWithALanguageSwitch_AndTheAcceleratorWithARebinding()
    {
        var text = new SwitchableText { Language = "en" };

        WpfTestHost.Run(() => SurfaceTestKit.WithEmitter((kit, surface, emitter) =>
        {
            ToolBar toolbar = emitter.CreateToolbar("Main");
            var import = (Button)toolbar.Items[0];

            Assert.AreEqual("Import (en)", AutomationProperties.GetName(import));

            text.Language = "de";
            surface.RefreshText();

            Assert.AreEqual("Import (de)", AutomationProperties.GetName(import), "A language switch renames the button.");

            WpfTestHost.Await(kit.Keys.Service.ApplyAsync("ui.import", [new KeyChord(KeyTestKit.F9)]));
            WpfTestHost.Flush();

            Assert.AreEqual("F9", AutomationProperties.GetAcceleratorKey(import), "A rebinding changes the accelerator.");
        }, text));
    }

    [TestMethod]
    public void CreateToolbar_UsesTheDarkUiStyleOfEveryControl()
    {
        WpfTestHost.Run(() => SurfaceTestKit.WithEmitter((kit, surface, emitter) =>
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
        WpfTestHost.Run(() => SurfaceTestKit.WithEmitter((kit, surface, emitter) =>
        {
            ToolBar late = emitter.CreateToolbar("Late");

            // A toolbar follows a rebuilt surface while it is loaded, so it stands in a window.
            var window = new Window { Content = late, Width = 200, Height = 60, Left = -10000, Top = -10000, ShowActivated = false, ShowInTaskbar = false };

            try
            {
                window.Show();

                Assert.AreEqual(Visibility.Collapsed, late.Visibility, "An empty group draws no grip.");

                IDisposable module = kit.Host.Register("late", [SurfaceTestKit.Cmd("late.one", "One", null, "Late", "Late")]);

                Assert.AreEqual(1, late.Items.Count);
                Assert.AreEqual(Visibility.Visible, late.Visibility);

                module.Dispose();

                Assert.AreEqual(Visibility.Collapsed, late.Visibility);
            }
            finally
            {
                window.Content = null;
                window.Close();
            }
        }));
    }

    [TestMethod]
    public void CreateToolbar_HidesWhileNoCommandOfItIsSupported_AndShowsAgainWhenOneIs()
    {
        WpfTestHost.Run(() => SurfaceTestKit.WithEmitter((kit, surface, emitter) =>
        {
            bool supported = false;

            _ = kit.Host.Register("doc", [SurfaceTestKit.Cmd("doc.comment", "Comment", null, "Doc", "Doc").WithSupport(() => supported)]);

            ToolBar doc = emitter.CreateToolbar("Doc");

            Assert.AreEqual(1, doc.Items.Count, "A button is written for every command, so one that appears later needs no rebuild.");
            Assert.AreEqual(Visibility.Collapsed, doc.Visibility, "A toolbar whose commands no document supports leaves no empty strip.");
            Assert.AreEqual(Visibility.Collapsed, ((UIElement)doc.Items[0]).Visibility);

            supported = true;
            kit.Host.RaiseCommandStateChanged();

            Assert.AreEqual(Visibility.Visible, doc.Visibility);
            Assert.AreEqual(Visibility.Visible, ((UIElement)doc.Items[0]).Visibility);

            supported = false;
            kit.Host.RaiseCommandStateChanged();

            Assert.AreEqual(Visibility.Collapsed, doc.Visibility);
        }));
    }

    [TestMethod]
    public void CreateMenu_HidesACommandThatTheDocumentCannotRun_WithItsDividerAndItsSubmenu_ButDimsOneThatIsUnavailableNow()
    {
        WpfTestHost.Run(() => SurfaceTestKit.WithEmitter((kit, surface, emitter) =>
        {
            bool supported = false;

            _ = kit.Host.Register(
                "go",
                [
                    SurfaceTestKit.Cmd("go.back", "Back", null, "Go", null),
                    SurfaceTestKit.Cmd("go.type", "Go to Type", null, "Go", null, beginsGroup: true).WithSupport(() => supported),
                    SurfaceTestKit.Cmd("go.line", "Go to Line", null, "Go", null, beginsGroup: true, available: false),
                    SurfaceTestKit.Cmd("go.sub.a", "Sub A", null, "Go/Sub", null).WithSupport(() => supported)
                ]);

            Menu menu = emitter.CreateMenu();
            var go = menu.Items.OfType<MenuItem>().Single(static item => (string)item.Header == "Go");
            UIElement[] items = [.. go.Items.Cast<UIElement>()];

            Assert.AreEqual(Visibility.Visible, items[0].Visibility, "Back");
            Assert.AreEqual(Visibility.Visible, items[1].Visibility, "The divider that stood before the unsupported command now stands before Go to Line.");
            Assert.AreEqual(Visibility.Collapsed, items[2].Visibility, "Go to Type is hidden.");
            Assert.AreEqual(Visibility.Collapsed, items[3].Visibility, "The second divider would stand twice in a row.");
            Assert.AreEqual(Visibility.Visible, items[4].Visibility, "Go to Line stays, dimmed.");
            Assert.IsFalse(((MenuItem)items[4]).IsEnabled);
            Assert.AreEqual(Visibility.Collapsed, items[5].Visibility, "A submenu with no command that shows is hidden.");

            supported = true;
            kit.Host.RaiseCommandStateChanged();

            Assert.AreEqual(Visibility.Visible, items[2].Visibility);
            Assert.AreEqual(Visibility.Visible, items[3].Visibility);
            Assert.AreEqual(Visibility.Visible, items[5].Visibility);
        }));
    }

    [TestMethod]
    public void CreateToolbarTray_WritesOneToolBarPerName()
    {
        WpfTestHost.Run(() => SurfaceTestKit.WithEmitter((kit, surface, emitter) =>
        {
            ToolBarTray tray = emitter.CreateToolbarTray("Main", "Other");

            Assert.AreEqual(2, tray.ToolBars.Count);
            Assert.AreEqual(Orientation.Horizontal, tray.Orientation);
            Assert.AreEqual(4, tray.ToolBars[0].Items.Count);
            Assert.AreEqual(1, tray.ToolBars[1].Items.Count);
        }));
    }

    [TestMethod]
    public void CreateToolbarTray_DrawsADividerBeforeEveryToolbarAfterTheFirst()
    {
        WpfTestHost.Run(() => SurfaceTestKit.WithEmitter((kit, surface, emitter) =>
        {
            ToolBarTray tray = emitter.CreateToolbarTray("Main", "Other", "Third");

            Assert.AreEqual(new Thickness(0.0), tray.ToolBars[0].BorderThickness, "No divider before the first toolbar.");
            Assert.AreEqual(1.0, tray.ToolBars[1].BorderThickness.Left, "A divider before the second toolbar.");
            Assert.AreEqual(1.0, tray.ToolBars[2].BorderThickness.Left, "and before the third.");
            Assert.AreEqual(0.0, tray.ToolBars[1].BorderThickness.Top + tray.ToolBars[1].BorderThickness.Right + tray.ToolBars[1].BorderThickness.Bottom);
            Assert.IsNotNull(tray.ToolBars[1].BorderBrush, "The divider takes the border color of the theme.");
        }));
    }

    [TestMethod]
    public void CreateContextMenu_TakesTheImplicitDarkUiStyleAndListsTheEntriesWhenItOpens()
    {
        WpfTestHost.Run(() => SurfaceTestKit.WithEmitter((kit, surface, emitter) =>
        {
            ContextMenu menu = emitter.CreateContextMenu(() => ["ui.import", ContextMenuEntry.Separator, "ui.export"]);
            var target = new Button { Content = "target", ContextMenu = menu };
            var window = new Window { Content = target, Width = 200, Height = 100, Left = -10000, Top = -10000, ShowActivated = false, ShowInTaskbar = false };

            try
            {
                window.Show();

                menu.PlacementTarget = target;
                menu.IsOpen = true;

                Assert.AreSame(Application.Current.FindResource(typeof(ContextMenu)), menu.Style, "The library applies the implicit style of ContextMenu to its own subclass.");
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
        WpfTestHost.Run(() => SurfaceTestKit.WithEmitter((kit, surface, emitter) =>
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
    public void IconFactory_LogsOneWarningForAKeyThatNamesNothingThroughTheLoggerItIsGiven()
    {
        WpfTestHost.Run(() =>
        {
            var logger = new CapturingLogger<WorkbenchIconFactory>();
            var icons = new WorkbenchIconFactory(logger: logger);

            Assert.IsNull(icons.Create("Actions/DoesNotExist"));
            Assert.IsNull(icons.Create("Actions/DoesNotExist"));

            Assert.AreEqual(1, logger.Warnings.Count, "Once for each key, so a menu that opens again does not repeat it.");
            StringAssert.Contains(logger.Warnings[0], "Actions/DoesNotExist");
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

    private sealed class SwitchableText : ICommandTextProvider
    {
        public string Language { get; set; } = string.Empty;

        public string? GetTitle(CommandDescriptor command)
            => $"{command.Title} ({Language})";

        public string? GetMenuTitle(string menuPath)
            => null;

        public char? GetMenuAccessKey(string menuPath)
            => null;
    }
}
