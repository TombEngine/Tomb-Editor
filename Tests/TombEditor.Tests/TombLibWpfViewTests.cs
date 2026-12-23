using DarkUI.WPF;
using DarkUI.WPF.CustomControls;
using DarkUI.WPF.Theming;
using Nickelony.Toolkit.Modal;
using Nickelony.Toolkit.SpacedPanels.Wpf;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using TestSupport;
using TombEditor.Tests.Infrastructure;
using TombLib.LuaProperties;
using TombLib.Theming.Wpf;
using TombLib.Updates;
using TombLib.Utils;
using TombLib.Wad;
using TombLib.WPF;
using TombLib.WPF.Controls;
using TombLib.WPF.Controls.FileTypes;
using TombLib.WPF.CustomControls;
using TombLib.WPF.Dialogs;
using TombLib.WPF.Features.About;
using TombLib.WPF.Features.AnimatedTextures;
using TombLib.WPF.Features.Pickers;
using TombLib.WPF.Services;
using TombLib.WPF.Theming;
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
    public void TheDialogCatalogLocatesTheSharedViews()
    {
        // The shared views read the DarkUI.WPF metrics, so this lives where a test application has them (TombLib.Tests has none).
        StaUiThread.Run(() =>
        {
            var catalog = new DialogCatalog();

            Assert.IsInstanceOfType(catalog.Locator.Locate(CreateUninitialized<InputBoxWindowViewModel>()), typeof(InputBoxWindow));
            Assert.IsInstanceOfType(catalog.Locator.Locate(CreateUninitialized<GeometryIOSettingsWindowViewModel>()), typeof(GeometryIOSettingsWindow));
        });
    }

    [TestMethod]
    public void EveryDialogViewAndControlOfTheLibraryLoadsItsXaml()
    {
        var failures = new List<string>();

        StaUiThread.Run(() =>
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
    public void TheThemePickerLoadsOnEveryBuiltInTheme_AndShowsTheSelectedOneInItsCombo()
    {
        StaUiThread.Run(() =>
        {
            using var themes = ThemingTestHost.Create();
            using var picker = new ThemePickerViewModel(themes, new LocalizationService()) { PreviewDelay = TimeSpan.Zero };

            var view = new ThemePickerView { DataContext = picker };
            var window = Host(view);

            try
            {
                ComboBox combo = Descendants<ComboBox>(view).Single();
                List<Button> buttons = Descendants<Button>(view);

                // The texts come from the localization, not the keys, and the commands are normal buttons.
                Assert.IsTrue(buttons.Any(button => Equals(button.Content, "Open themes folder")), "the button that opens the themes folder");
                Assert.IsTrue(buttons.Any(button => Equals(button.Content, "Reload")), "the button that reads the folder again");
                Assert.IsTrue(buttons.Where(button => button.Command is not null).All(button => button.Style == (Style)Application.Current.FindResource(typeof(Button))), "the normal button style");

                // The items tell UI Automation their label (the binding of the container style), not the text of the record.
                var nameSetter = combo.ItemContainerStyle.Setters.OfType<Setter>().Single(setter => setter.Property == AutomationProperties.NameProperty);

                Assert.AreEqual("Label", ((Binding)nameSetter.Value).Path.Path);

                foreach (BuiltInTheme theme in BuiltInThemes.All)
                {
                    picker.SelectedItem = picker.Items.Single(item => item.Id == theme.Id);
                    view.UpdateLayout();

                    Assert.AreEqual(theme.Id, ((ThemePickerItem)combo.SelectedItem).Id, theme.Name);
                    Assert.AreEqual(theme.Name, ThemeManager.Current.Name, "the selection is previewed");
                    Assert.AreEqual(Visibility.Collapsed, Descendants<InfoBar>(view).Single().Visibility, theme.Name + ": no problem to show");
                }
            }
            finally
            {
                window.Close();
                ThemeManager.Apply(Theme.Dark);
            }
        });
    }

    [TestMethod]
    public void TheThemePickerControlIndent_MovesTheComboAndTheButtons_ButNotTheProblems()
    {
        StaUiThread.Run(() =>
        {
            using var themes = ThemingTestHost.Create();
            using var picker = new ThemePickerViewModel(themes, new LocalizationService()) { PreviewDelay = TimeSpan.Zero };

            var view = new ThemePickerView { DataContext = picker, ControlIndent = 200.0 };
            var window = Host(view);

            try
            {
                ComboBox combo = Descendants<ComboBox>(view).Single();
                var controls = (FrameworkElement)VisualTreeHelper.GetParent(combo);
                Button reload = Descendants<Button>(view).Single(button => Equals(button.Content, "Reload"));

                Assert.AreEqual(200.0, combo.TranslatePoint(new Point(0.0, 0.0), view).X, 0.5, "the combo box starts in the value column");
                Assert.IsTrue(reload.TranslatePoint(new Point(0.0, 0.0), view).X >= 200.0, "so do the buttons");
                Assert.AreEqual(0, Descendants<InfoBar>(controls).Count, "the problems are outside the indent and use the whole width");
            }
            finally
            {
                window.Close();
                ThemeManager.Apply(Theme.Dark);
            }
        });
    }

    [TestMethod]
    public void TheThemePickerListLayout_ShowsTheGroupsInAList_AndPreviewsTheSelectionAfterTheDelay()
    {
        StaUiThread.Run(() =>
        {
            using var themes = ThemingTestHost.Create(storedId: "user.gone");
            using var picker = new ThemePickerViewModel(themes, new LocalizationService()) { PreviewDelay = TimeSpan.FromMilliseconds(30) };

            var view = new ThemePickerView { DataContext = picker, Layout = ThemePickerLayout.List };
            var window = Host(view);

            try
            {
                ListBox list = Descendants<ListBox>(view).Single(box => box.Name == "ThemesList");

                Assert.AreEqual(Visibility.Visible, list.Visibility, "the list is shown");
                Assert.AreEqual(Visibility.Collapsed, Descendants<ComboBox>(view).Single().Visibility, "the combo box is not");
                Assert.AreEqual("Theme", AutomationProperties.GetName(list));
                Assert.IsTrue(list.Items.Groups?.Count >= 2, "the DarkUI group and the group of the missing line");
                Assert.IsTrue(picker.Items.Any(item => item.IsMissing && list.Items.Contains(item)), "the missing line is in the list");
                Assert.AreEqual(Visibility.Visible, Descendants<InfoBar>(view).Single().Visibility, "the missing theme is a problem to show");

                foreach (BuiltInTheme theme in BuiltInThemes.All)
                {
                    list.SelectedItem = picker.Items.Single(item => item.Id == theme.Id);

                    Assert.AreEqual(theme.Id, picker.SelectedItem?.Id, theme.Name + ": the list selects through the view model");

                    PumpUntil(() => ThemeManager.Current.Name == theme.Name);

                    Assert.AreEqual(theme.Name, ThemeManager.Current.Name, theme.Name + ": previewed after the delay");
                }
            }
            finally
            {
                window.Close();
                ThemeManager.Apply(Theme.Dark);
            }
        });
    }

    [TestMethod]
    public void TheEmptyPropertyGrid_ShowsItsMessageInTheMutedTextColor_AndFollowsTheTheme()
    {
        StaUiThread.Run(() =>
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
    public void TheWheelOverAnEntryOfThePropertyGrid_StepsByOneNotch()
    {
        StaUiThread.Run(() =>
        {
            var viewModel = new LuaPropertyGridViewModel();

            viewModel.Load(
                [new LuaPropertyDefinition { DisplayName = "Kind", InternalName = "kind", Type = LuaPropertyType.Enum, EnumValues = ["A", "B", "C"] }],
                container: null);

            bool requiresFocus = WheelBehavior.RequireFocus;
            var grid = new LuaPropertyGridControl { ViewModel = viewModel };
            var window = Host(grid);

            // As in the programs.
            WheelBehavior.RequireFocus = false;

            try
            {
                ComboBox list = Descendants<ComboBox>(grid).Single();

                void Turn(int delta)
                    => list.RaiseEvent(new MouseWheelEventArgs(Mouse.PrimaryDevice, 0, delta) { RoutedEvent = UIElement.PreviewMouseWheelEvent });

                list.SelectedIndex = 0;
                Turn(-120);
                Assert.AreEqual(1, list.SelectedIndex);

                for (int i = 0; i < 7; i++)
                    Turn(15);

                Assert.AreEqual(1, list.SelectedIndex);

                Turn(15);
                Assert.AreEqual(0, list.SelectedIndex);
            }
            finally
            {
                WheelBehavior.RequireFocus = requiresFocus;
                window.Close();
            }
        });
    }

    [TestMethod]
    public void ACategoryOfThePropertyGrid_HasASectionHeaderWithMutedCaptionText()
    {
        StaUiThread.Run(() =>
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
    public void TheGeometrySettingsWindow_LaysOutItsTwoColumnsWithTheSpacedGridOfTheToolkit()
    {
        StaUiThread.Run(() =>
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
    public void TheGeometrySettingsWindow_KeepsTheTabOrderOfItsDocument_WithThePresetRowAfterTheAxisBoxes()
    {
        StaUiThread.Run(() =>
        {
            var view = new GeometryIOSettingsWindow();

            view.Measure(new Size(400, double.PositiveInfinity));
            view.Arrange(new Rect(0, 0, 400, view.DesiredSize.Height));
            view.UpdateLayout();

            // A TabIndex counts across the whole tab group, which is the window, so one on the preset row would move the row before the check boxes of the dialog.
            // With none, the tab key follows the document: the Axis boxes, the Size box, the preset row (combo box, save, delete), then the footer.
            Control[] authored = [.. Descendants<Control>(view).Where(static control => control.TemplatedParent is null)];

            Assert.IsTrue(authored.All(static control => KeyboardNavigation.GetTabIndex(control) == int.MaxValue), "An authored control sets a tab index.");

            Control[] tabStops = [.. Descendants<Control>(view).Where(static control => control.IsTabStop && control.Focusable)];
            var presetCombo = (ComboBox)view.FindName("presetComboBox");
            Button[] presetButtons = [.. ((Panel)presetCombo.Parent).Children.OfType<Button>()];
            CheckBox firstAxisBox = Descendants<CheckBox>(view).First();

            Assert.AreEqual(2, presetButtons.Length);
            Assert.IsTrue(Array.IndexOf(tabStops, firstAxisBox) < Array.IndexOf(tabStops, presetCombo), "The preset row comes before the Axis boxes.");
            Assert.IsTrue(Array.IndexOf(tabStops, presetCombo) < Array.IndexOf(tabStops, presetButtons[0]), "Save comes before the combo box.");
            Assert.IsTrue(Array.IndexOf(tabStops, presetButtons[0]) < Array.IndexOf(tabStops, presetButtons[1]), "Delete comes before Save.");
        });
    }

    [TestMethod]
    public void TheAboutWindow_HasADialogFooterAndAHeaderOnTheSunkenSurface()
    {
        StaUiThread.Run(() =>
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
        StaUiThread.Run(() =>
        {
            var tree = new WadTreeView();
            var window = Host(tree);

            try
            {
                EmptyState emptyState = Descendants<EmptyState>(tree).Single();
                var search = (TextBox)tree.FindName("tbSearch");

                Assert.AreEqual("Click here to load a WAD file.", emptyState.Message);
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

    [TestMethod]
    public void ATextureMapWithoutItsTexture_ShowsTheSharedEmptyState_AndAClickOnItReachesTheMap()
    {
        StaUiThread.Run(() =>
        {
            var map = new HintedTextureMap();
            var window = Host(map);

            try
            {
                // A hit test passes over an element that is not on the screen (UIElement.IsVisible), so the window is shown, without taking the focus.
                window.ShowActivated = false;
                window.Show();
                Flush();

                EmptyState emptyState = Descendants<EmptyState>(map).Single();
                Point hintCenter = emptyState.TranslatePoint(new Point(emptyState.ActualWidth / 2, emptyState.ActualHeight / 2), map);

                Assert.AreEqual(Visibility.Visible, emptyState.Visibility);
                Assert.AreEqual(HintedTextureMap.Hint, emptyState.Message);
                Assert.IsTrue(emptyState.ActualWidth > 0, "The empty state is laid out over the map.");
                Assert.AreSame(map, map.InputHitTest(hintCenter), "A click on the hint is a click on the map, which loads a texture.");

                map.VisibleTexture = new WadTexture(ImageC.CreateNew(4, 4));
                map.UpdateLayout();

                Assert.AreEqual(Visibility.Collapsed, emptyState.Visibility, "A texture that can be shown hides the hint.");
            }
            finally
            {
                window.Close();
            }
        });
    }

    [TestMethod]
    public void TheScrollBarsOfATextureMap_MoveTheView_AndFollowIt()
        => StaUiThread.Run(() =>
        {
            var map = new HintedTextureMap();
            var window = Host(map);

            window.ShowActivated = false;
            window.Show();
            Flush();

            try
            {
                ScrollBar[] bars = [.. Descendants<ScrollBar>(map)];
                ScrollBar horizontal = bars.Single(static bar => bar.Orientation == Orientation.Horizontal);
                ScrollBar vertical = bars.Single(static bar => bar.Orientation == Orientation.Vertical);

                Assert.IsTrue(bars.All(static bar => !bar.IsVisible), "The hint of an empty map has the whole map.");
                Assert.AreEqual(map.ActualWidth / 2, map.ToVisualCoord(map.ViewPosition).X, 0.01);

                map.VisibleTexture = new WadTexture(ImageC.CreateNew(1000, 2000));
                Flush();

                double viewWidth = map.ActualWidth - vertical.ActualWidth;
                double viewHeight = map.ActualHeight - horizontal.ActualHeight;

                Assert.IsTrue(bars.All(static bar => bar.IsVisible && bar.IsEnabled));
                Assert.AreEqual(viewWidth, horizontal.ActualWidth, 0.01);
                Assert.AreEqual(viewHeight, vertical.ActualHeight, 0.01);
                Assert.AreEqual(viewWidth / 2, map.ToVisualCoord(map.ViewPosition).X, 0.01, "The texture is centered beside the bar, not below it.");
                Assert.AreEqual(viewHeight / 2, map.ToVisualCoord(map.ViewPosition).Y, 0.01);
                Assert.AreEqual(map.ViewPosition.Y, vertical.Value + viewHeight / 2, 0.01);

                float x = map.ViewPosition.X;
                ScrollBar.LineDownCommand.Execute(null, vertical);
                Assert.IsTrue(map.ViewPosition.Y > viewHeight / 2 + 1);
                Assert.AreEqual(x, map.ViewPosition.X);

                vertical.Value = vertical.Maximum;
                Assert.AreEqual(2010.0, map.FromVisualCoord(new Point(0, viewHeight), false).Y, 0.01, "The end of the bar is the end of the texture and its margin.");

                horizontal.Value = horizontal.Minimum;
                Assert.AreEqual(-10.0, map.FromVisualCoord(new Point(0, 0), false).X, 0.01);

                map.ViewScale = 2.0f;
                map.ViewPosition = new System.Numerics.Vector2(500.0f, 700.0f);
                Assert.AreEqual(500.0, horizontal.Value + viewWidth / 4, 0.01);
                Assert.AreEqual(700.0, vertical.Value + viewHeight / 4, 0.01);

                map.VisibleTexture = new WadTexture(ImageC.CreateNew(4, 4));
                Flush();
                Assert.IsTrue(bars.All(static bar => bar.IsVisible && !bar.IsEnabled), "Nothing to scroll.");

                map.VisibleTexture = null;
                Flush();
                Assert.IsTrue(bars.All(static bar => !bar.IsVisible));
            }
            finally
            {
                window.Close();
            }
        });

    [TestMethod]
    public void AClickOnAScrollBarOfATextureMap_DoesNotReachTheMap()
        => StaUiThread.Run(() =>
        {
            var map = new HintedTextureMap { VisibleTexture = new WadTexture(ImageC.CreateNew(1000, 2000)) };
            var window = Host(map);

            window.ShowActivated = false;
            window.Show();
            Flush();

            try
            {
                int clicks = 0;
                map.MouseDown += (_, _) => clicks++;
                map.SelectedTexture = default;

                // The end of the vertical bar, the corner between the bars, and the middle of the map.
                WindowMouse.Click(map, new Point(map.ActualWidth - 4, map.ActualHeight / 2));
                WindowMouse.Click(map, new Point(map.ActualWidth - 4, map.ActualHeight - 4));
                WindowMouse.Click(map, new Point(map.ActualWidth - 4, map.ActualHeight / 2), right: true);
                Assert.AreEqual(0, clicks);

                WindowMouse.Click(map, new Point(map.ActualWidth / 2, map.ActualHeight / 2));
                Assert.AreEqual(1, clicks);

                // A bar with nothing to scroll is disabled.
                map.VisibleTexture = new WadTexture(ImageC.CreateNew(4, 4));
                Flush();
                WindowMouse.Click(map, new Point(map.ActualWidth - 4, map.ActualHeight / 2));
                Assert.AreEqual(1, clicks);
            }
            finally
            {
                window.Close();
            }
        });

    [TestMethod]
    public void TheAnimationTrackBar_DrawsTheSurfaceOfTheTheme_AndFollowsAThemeChange()
    {
        StaUiThread.Run(() =>
        {
            var timeline = new AnimationTrackBar { Width = 200, Height = 40 };
            var window = new Window { Content = timeline, ShowActivated = false, Width = 300, Height = 200 };

            try
            {
                window.Show();
                Flush();

                Assert.AreEqual(TokenColor("Color_Surface"), PixelOf(timeline, 2, 2));

                ThemeManager.Apply(Theme.Light);
                Flush();

                Assert.AreEqual(TokenColor("Color_Surface"), PixelOf(timeline, 2, 2));
                Assert.AreNotEqual(Color.FromRgb(0x3C, 0x3F, 0x41), PixelOf(timeline, 2, 2));
            }
            finally
            {
                ThemeManager.Apply(Theme.Dark);
                window.Close();
            }
        });
    }

    [TestMethod]
    public void TheAnimationTrackBar_IsCollectedAfterItsWindowCloses()
    {
        WeakReference reference = UiThreadTimelineWindowClosed();

        // The dispatcher runs the pending Unloaded work at its own priorities, so it is drained between the collections.
        for (int i = 0; i < 5 && reference.IsAlive; i++)
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
            StaUiThread.Run(Flush);
        }

        Assert.IsFalse(reference.IsAlive, "The theme event keeps a closed timeline alive.");
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference UiThreadTimelineWindowClosed()
    {
        WeakReference? reference = null;

        StaUiThread.Run(() =>
        {
            var timeline = new AnimationTrackBar { Width = 200, Height = 40 };
            var window = new Window { Content = timeline, ShowActivated = false, Width = 300, Height = 200 };

            window.Show();
            timeline.UpdateLayout();
            window.Close();

            reference = new WeakReference(timeline);
        });

        return reference ?? throw new InvalidOperationException("The timeline was not created.");
    }

    // Lets the dispatcher lay out and render what is pending; OnRender does not run before.
    private static void Flush()
    {
        var frame = new DispatcherFrame();

        Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() => frame.Continue = false));
        Dispatcher.PushFrame(frame);
    }

    // Runs the dispatcher until the condition holds (the preview timer of the theme picker ticks on it), for at most two seconds.
    private static void PumpUntil(Func<bool> condition)
    {
        var deadline = DateTime.UtcNow.AddSeconds(2.0);

        while (!condition() && DateTime.UtcNow < deadline)
        {
            var frame = new DispatcherFrame();

            Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() => frame.Continue = false));
            Dispatcher.PushFrame(frame);
            Thread.Sleep(5);
        }
    }

    private static Color TokenColor(string key)
        => (Color)Application.Current.FindResource(key);

    private static Color PixelOf(FrameworkElement element, int x, int y)
    {
        var bitmap = new RenderTargetBitmap((int)element.ActualWidth, (int)element.ActualHeight, 96, 96, PixelFormats.Pbgra32);

        // A visual brush draws the element at the origin of the bitmap; Render(element) keeps its offset inside the window.
        var visual = new DrawingVisual();

        using (DrawingContext context = visual.RenderOpen())
            context.DrawRectangle(new VisualBrush(element), null, new Rect(0, 0, element.ActualWidth, element.ActualHeight));

        bitmap.Render(visual);

        var pixel = new byte[4];

        bitmap.CopyPixels(new Int32Rect(x, y, 1, 1), pixel, 4, 0);

        return Color.FromRgb(pixel[2], pixel[1], pixel[0]);
    }

    [TestMethod]
    public void TheComboPicker_OpensWithItsComboBoxFocused_SoThatTheArrowKeysChoose()
    {
        StaUiThread.Run(() =>
        {
            var view = new ComboPickerDialog();
            var window = new Window { Content = view, Left = -10000, Top = -10000, ShowInTaskbar = false };

            try
            {
                window.Show();
                _ = ((IModalContent)view).TryFocusInitial();

                Assert.AreSame(Descendants<ComboBox>(view).Single(), FocusManager.GetFocusedElement(window));
            }
            finally
            {
                window.Close();
            }
        });
    }

    [TestMethod]
    public void TheDialogsOfTheLibrary_EndInADialogFooterWithADefaultAndACancelButton()
    {
        Type[] dialogs =
        [
            typeof(ComboPickerDialog),
            typeof(InputBoxWindow),
            typeof(AnimatedTexturesWindow),
            typeof(MaterialEditorWindow),
            typeof(GeometryIOSettingsWindow)
        ];

        StaUiThread.Run(() =>
        {
            foreach (Type type in dialogs)
            {
                var view = (FrameworkElement)(Activator.CreateInstance(type) ?? throw new InvalidOperationException(type.Name));

                view.Measure(new Size(600, double.PositiveInfinity));
                view.Arrange(new Rect(0, 0, 600, view.DesiredSize.Height));
                view.UpdateLayout();

                DialogFooter footer = Descendants<DialogFooter>(view).Single();
                var buttons = Descendants<Button>(footer);

                Assert.AreEqual(1, buttons.Count(button => button.IsDefault), type.Name + " has no single default button.");
                Assert.AreEqual(1, buttons.Count(button => button.IsCancel), type.Name + " has no single cancel button.");
                Assert.IsTrue(buttons.All(button => button.ActualWidth >= 75.0), type.Name + " has a button under 75 px.");
                Assert.IsTrue(footer.ActualWidth > 0.0 && footer.TransformToAncestor(view).Transform(new Point(footer.ActualWidth, 0)).X <= view.ActualWidth + 0.5, type.Name + " has a footer that leaves the dialog.");
            }
        });
    }

    [TestMethod]
    public void ThePathBoxOfAMaterialMap_ReportsAnErrorThroughStatusSeverity_AndOnlyWhileThereIsOne()
    {
        StaUiThread.Run(() =>
        {
            var view = new MaterialEditorWindow
            {
                DataContext = new MapsHost
                {
                    Maps =
                    [
                        new MaterialMapViewModel("NormalMap", Path.Combine(Path.GetTempPath(), "no-such-folder-" + Guid.NewGuid().ToString("N"), "missing.png")),
                        new MaterialMapViewModel("RoughnessMap", string.Empty)
                    ]
                }
            };

            view.Measure(new Size(600, 800));
            view.Arrange(new Rect(0, 0, 600, 800));
            view.UpdateLayout();

            var boxes = Descendants<TextBox>(view).Where(box => box.Style is not null && box.GetBindingExpression(TextBox.TextProperty)?.ParentBinding.Path.Path == "Path").ToList();

            Assert.AreEqual(2, boxes.Count);
            Assert.AreEqual(StatusSeverity.Error, Status.GetSeverity(boxes[0]), "A map with an error reports it.");
            Assert.AreEqual(StatusSeverity.None, Status.GetSeverity(boxes[1]), "A map without an error reports nothing.");
        });
    }

    [TestMethod]
    public void TheFileTypesPageReadsTheProgramsWhenItIsShown_AndGivesTheTickedTypesToThisCopy()
    {
        StaUiThread.Run(() =>
        {
            var service = new FakeFileTypes();
            var view = new FileTypesView { DataContext = new FileTypesViewModel(service, new LocalizationService()) };
            var window = Host(view);

            try
            {
                Assert.AreEqual(0, service.Reads, "A page that was not shown reads nothing.");

                view.RaiseEvent(new RoutedEventArgs(FrameworkElement.LoadedEvent));
                view.UpdateLayout();

                string[] extensions = [.. Descendants<CheckBox>(view).Select(box => (string)box.Content)];
                string[] expected = [.. SuiteShellIntegration.FileTypes.Select(type => type.Extension)];
                Button use = Descendants<Button>(view).Single(button => Equals(button.Content, "Use this copy"));

                Assert.AreEqual(1, service.Reads);
                CollectionAssert.AreEqual(expected, extensions);
                Assert.IsTrue(use.IsEnabled, "A type that another program opens is ticked, so the action is offered.");
                Assert.AreEqual(Visibility.Collapsed, Descendants<InfoBar>(view).Single().Visibility);

                use.Command.Execute(use.CommandParameter);
                view.UpdateLayout();

                CollectionAssert.AreEquivalent(expected, service.Registered.ToArray());
                Assert.AreEqual(Visibility.Visible, Descendants<InfoBar>(view).Single().Visibility, "The page says what became of the types.");
                Assert.IsFalse(use.IsEnabled, "Nothing is ticked once this copy opens every type.");
            }
            finally
            {
                window.Close();
            }
        });
    }

    // The view models of the shared dialogs resolve services in their constructors, which a unit test has not registered.
    private static T CreateUninitialized<T>()
        where T : class
        => (T)RuntimeHelpers.GetUninitializedObject(typeof(T));

    private sealed class MapsHost
    {
        public List<MaterialMapViewModel> Maps { get; init; } = [];
    }

    // Three file types that another program opens, until they are registered.
    private sealed class FakeFileTypes : IFileTypesService
    {
        private readonly HashSet<string> _mine = [];

        public int Reads { get; private set; }

        public List<string> Registered { get; } = [];

        public IReadOnlyList<SuiteFileTypeStatus> GetStatuses()
        {
            Reads++;

            return
            [
                .. SuiteShellIntegration.FileTypes.Select(type => new SuiteFileTypeStatus(
                    type.Extension,
                    type.Description,
                    type.App,
                    @"C:\somewhere\" + type.App.ExecutableName,
                    _mine.Contains(type.Extension),
                    true))
            ];
        }

        public IReadOnlyList<SuiteFileTypeOutcome> Register(IEnumerable<string> extensions)
        {
            string[] registered = [.. extensions];

            Registered.AddRange(registered);
            _mine.UnionWith(registered);

            return [.. registered.Select(extension => new SuiteFileTypeOutcome(extension, SuiteFileTypeResult.Registered))];
        }
    }

    // A texture map with the empty-state text of a panel that loads textures.
    private sealed class HintedTextureMap : TextureMapBase
    {
        public const string Hint = "Load a texture";

        protected override float TileSelectionSize => 32.0f;
        protected override bool ResetAttributesOnNewSelection => false;
        protected override bool MouseWheelMovesTheTextureInsteadOfZooming => false;
        protected override float NavigationSpeedKeyMove => 100.0f;
        protected override float NavigationSpeedKeyZoom => 0.15f;
        protected override float NavigationSpeedMouseZoom => 0.002f;
        protected override float NavigationSpeedMouseWheelZoom => 0.0003f;
        protected override float NavigationMaxZoom => 2000.0f;
        protected override float NavigationMinZoom => 0.5f;
        protected override bool DrawSelectionDirectionIndicators => false;

        protected override string GetMissingTextureMessage()
            => Hint;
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
