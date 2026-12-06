using System.ComponentModel;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using DarkUI.WPF.CustomControls;
using DarkUI.WPF.Tests.Infrastructure;

namespace DarkUI.WPF.Tests;

/// <summary>
/// <see cref="SearchBox"/> (R8 plan, C3): the watermark, the clear button, the keys (Enter submits, Escape clears and otherwise lets a dialog cancel), the content at the
/// right, the status text, the size of a text box, and the status severity of the input family.
/// </summary>
[TestClass]
public class SearchBoxTests
{
    [TestMethod]
    public void TheWatermark_ShowsWhileTheBoxIsEmpty_AndOnlyWhenThereIsOne()
    {
        DarkUiTestHost.WithTheme(Theme.Dark, () =>
        {
            SearchBox box = Show(new SearchBox { Watermark = "Search" });
            TextBlock watermark = Part<TextBlock>(box, "PART_Watermark");

            Assert.AreEqual(Visibility.Visible, watermark.Visibility, "empty");
            Assert.AreEqual("Search", watermark.Text);
            Assert.AreEqual(ElementKit.ColorOf((Brush)Application.Current.FindResource("Brush_Text_Muted")), ElementKit.ColorOf(watermark.Foreground), "muted");

            box.Text = "a";
            Update(box);

            Assert.IsTrue(box.HasText);
            Assert.AreEqual(Visibility.Collapsed, watermark.Visibility, "with text");

            box.Text = string.Empty;
            Update(box);

            Assert.IsFalse(box.HasText);
            Assert.AreEqual(Visibility.Visible, watermark.Visibility, "empty again");

            box.Watermark = null;
            Update(box);

            Assert.AreEqual(Visibility.Collapsed, watermark.Visibility, "no watermark");
        });
    }

    [TestMethod]
    public void TheClearButton_ShowsWhileThereIsText_ClearsIt_AndHasTheCallersName()
    {
        DarkUiTestHost.WithTheme(Theme.Dark, () =>
        {
            SearchBox box = Show(new SearchBox { ClearButtonToolTip = "Clear" });
            var button = Part<Button>(box, "PART_ClearButton");

            Assert.AreEqual(Visibility.Collapsed, button.Visibility, "empty");

            box.Text = "abc";
            Update(box);

            Assert.AreEqual(Visibility.Visible, button.Visibility, "with text");
            Assert.AreEqual("Clear", button.ToolTip);
            Assert.AreEqual("Clear", System.Windows.Automation.AutomationProperties.GetName(button));

            button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            Update(box);

            Assert.AreEqual(string.Empty, box.Text);
            Assert.AreEqual(Visibility.Collapsed, button.Visibility, "cleared");

            box.Text = "abc";
            box.IsClearButtonEnabled = false;
            Update(box);

            Assert.AreEqual(Visibility.Collapsed, button.Visibility, "disabled");
        });
    }

    [TestMethod]
    public void TheClearButton_FitsTheBoxAndKeepsItsHeightOfAnInput()
    {
        DarkUiTestHost.WithTheme(Theme.Dark, () =>
        {
            SearchBox box = Show(new SearchBox { Text = "abc" });
            var button = Part<Button>(box, "PART_ClearButton");

            Assert.AreEqual(24.0, box.ActualHeight, "the height of a text box");
            Assert.IsTrue(button.ActualHeight <= box.ActualHeight - 2, "The clear button fits inside the frame.");
            Assert.IsFalse(button.Focusable, "The clear button is not a tab stop.");
        });
    }

    [TestMethod]
    public void Escape_ClearsTheText_ButIsNotHandledWithoutText_SoADialogStillCancels()
    {
        DarkUiTestHost.Run(() =>
        {
            var box = new SearchBox();

            InWindow(box, _ =>
            {
                box.Text = "abc";

                Assert.IsTrue(Press(box, Key.Escape), "with text");
                Assert.AreEqual(string.Empty, box.Text);
                Assert.IsFalse(Press(box, Key.Escape), "without text, Escape stays unhandled");

                box.ClearsOnEscape = false;
                box.Text = "abc";

                Assert.IsFalse(Press(box, Key.Escape), "when it does not clear");
                Assert.AreEqual("abc", box.Text);
            });
        });
    }

    [TestMethod]
    public void ADefaultBinding_IsTwoWay_SeesTheTypingAndBothClearsAtOnce()
    {
        DarkUiTestHost.Run(() =>
        {
            var model = new QueryModel();
            var box = new SearchBox { DataContext = model };

            box.SetBinding(TextBox.TextProperty, new Binding(nameof(QueryModel.Query)));

            InWindow(box, _ =>
            {
                // The text that a person types is a current value, which is what the text box does with the keys.
                box.SetCurrentValue(TextBox.TextProperty, "needle");

                Assert.AreEqual("needle", model.Query, "the typing reaches the source while the box still has the focus");

                Press(box, Key.Escape);

                Assert.AreEqual(string.Empty, model.Query, "Escape");

                box.SetCurrentValue(TextBox.TextProperty, "again");
                Part<Button>(box, "PART_ClearButton").RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));

                Assert.AreEqual(string.Empty, model.Query, "the clear button");
                Assert.IsTrue(BindingOperations.IsDataBound(box, TextBox.TextProperty), "the binding is still there");
            });
        });
    }

    [TestMethod]
    public void AOneWayBinding_SurvivesAClear_AndGoesOnFollowingItsSource()
    {
        DarkUiTestHost.Run(() =>
        {
            var model = new QueryModel { Query = "start" };
            var box = new SearchBox { DataContext = model };

            box.SetBinding(TextBox.TextProperty, new Binding(nameof(QueryModel.Query)) { Mode = BindingMode.OneWay });

            InWindow(box, _ =>
            {
                Assert.AreEqual("start", box.Text);

                Press(box, Key.Escape);

                Assert.AreEqual(string.Empty, box.Text, "cleared");
                Assert.AreEqual("start", model.Query, "a one-way binding does not write back");
                Assert.IsTrue(BindingOperations.IsDataBound(box, TextBox.TextProperty), "a clear does not replace the binding with a value");

                model.Query = "next";

                Assert.AreEqual("next", box.Text, "the box follows the view model again");

                Part<Button>(box, "PART_ClearButton").RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
                model.Query = "last";

                Assert.AreEqual("last", box.Text, "also after the clear button");
            });
        });
    }

    [TestMethod]
    public void EscapeAndEnterOnAnInlineToggle_AreTheTogglesOwn_AndLeaveTheQueryAlone()
    {
        DarkUiTestHost.Run(() =>
        {
            var received = new List<string?>();
            var toggle = new ToggleButton { Content = "Aa" };
            var box = new SearchBox { InlineContent = toggle, Text = "a long expression", SubmitCommand = new TestCommand(received.Add) };

            InWindow(box, _ =>
            {
                Assert.IsFalse(PressOn(toggle, Key.Escape), "Escape on the toggle is not handled by the box");
                Assert.AreEqual("a long expression", box.Text, "the query stays");

                PressOn(toggle, Key.Enter);
                Assert.AreEqual(0, received.Count, "Enter on the toggle does not submit the query");

                Assert.IsTrue(Press(box, Key.Escape), "Escape in the box still clears");
                Assert.AreEqual(string.Empty, box.Text);
            });
        });
    }

    [TestMethod]
    public void TheStatusText_IsTheItemStatusOfTheBox_ForAScreenReader()
    {
        DarkUiTestHost.Run(() =>
        {
            var box = new SearchBox();

            Assert.AreEqual(string.Empty, AutomationProperties.GetItemStatus(box));

            box.StatusText = "1 of 4";

            Assert.AreEqual("1 of 4", AutomationProperties.GetItemStatus(box));

            box.StatusText = null;

            Assert.AreEqual(string.Empty, AutomationProperties.GetItemStatus(box));
        });
    }

    [TestMethod]
    public void Enter_RunsTheSubmitCommandWithTheText_AndIsNotHandledWithoutOne()
    {
        DarkUiTestHost.Run(() =>
        {
            var received = new List<string?>();
            var box = new SearchBox { Text = "needle" };

            InWindow(box, _ =>
            {
                Assert.IsFalse(Press(box, Key.Enter), "no command");

                box.SubmitCommand = new TestCommand(received.Add);

                Assert.IsTrue(Press(box, Key.Enter));
                CollectionAssert.AreEqual(new string?[] { "needle" }, received);

                box.SubmitCommand = new TestCommand(received.Add, canExecute: false);

                Assert.IsFalse(Press(box, Key.Enter), "a command that cannot run leaves Enter to the dialog");
                Assert.AreEqual(1, received.Count);
            });
        });
    }

    [TestMethod]
    public void TheInlineContent_SitsAfterTheTextInTheFocusOrder_AndTheStatusTextShows()
    {
        DarkUiTestHost.WithTheme(Theme.Dark, () =>
        {
            var toggle = new ToggleButton { Content = "Aa" };
            var box = new SearchBox { InlineContent = toggle, StatusText = "3 of 10", Text = "abc" };

            InWindow(box, _ =>
            {
                Assert.AreEqual(Visibility.Visible, Part<ContentPresenter>(box, "InlineHost").Visibility);
                Assert.AreSame(toggle, ElementKit.FindRequired<ToggleButton>(box));
                Assert.AreEqual(Visibility.Visible, Part<TextBlock>(box, "StatusLabel").Visibility);
                Assert.AreEqual("3 of 10", Part<TextBlock>(box, "StatusLabel").Text);

                // The box is the first tab stop and its inline toggle the next one; the clear button, the glyph and the labels are none, so Tab does not stop on them.
                Control[] tabStops = [.. ElementKit.Descendants(box).OfType<Control>().Where(static control => control.Focusable && control.IsTabStop)];

                CollectionAssert.AreEqual(new Control[] { toggle }, tabStops, "The inline toggle is the only tab stop inside the box.");
                Assert.IsTrue(box.Focusable && box.IsTabStop, "The text is a tab stop before the toggle.");

                box.InlineContent = null;
                box.StatusText = null;
                Update(box);

                Assert.AreEqual(Visibility.Collapsed, Part<ContentPresenter>(box, "InlineHost").Visibility);
                Assert.AreEqual(Visibility.Collapsed, Part<TextBlock>(box, "StatusLabel").Visibility);
            });
        });
    }

    [TestMethod]
    public void TheSearchGlyph_ShowsUnlessTheCallerHidesIt()
    {
        DarkUiTestHost.WithTheme(Theme.Dark, () =>
        {
            SearchBox box = Show(new SearchBox());
            var icon = Part<System.Windows.Shapes.Path>(box, "SearchIcon");

            Assert.AreEqual(Visibility.Visible, icon.Visibility);
            Assert.AreEqual(ElementKit.ColorOf((Brush)Application.Current.FindResource("Brush_Text_Muted")), ElementKit.ColorOf(icon.Stroke));

            box.IsSearchIconVisible = false;
            Update(box);

            Assert.AreEqual(Visibility.Collapsed, icon.Visibility);
        });
    }

    [TestMethod]
    public void TheSearchBox_HasTheHeightOfATextBox_OnEveryTheme()
    {
        foreach (Theme theme in DarkUiTestHost.Themes)
        {
            DarkUiTestHost.WithTheme(theme, () =>
            {
                SearchBox search = Show(new SearchBox());
                TextBox text = Show(new TextBox());

                Assert.AreEqual(text.ActualHeight, search.ActualHeight, theme.ToString());
                Assert.AreEqual(24.0, search.ActualHeight, theme.ToString());
            });
        }
    }

    [TestMethod]
    public void TheFrame_TakesTheFocusColourWhileFocused_AndTheStatusFrameWinsOverIt()
    {
        DarkUiTestHost.WithTheme(Theme.Dark, () =>
        {
            SearchBox box = Show(new SearchBox());
            var chrome = Part<ControlChrome>(box, "Chrome");
            Color normal = ElementKit.ColorOf(chrome.BorderBrush);

            ElementKit.ForceState(box, PrimitiveState.Focused);
            Update(box);

            Assert.AreEqual(ElementKit.ColorOf((Brush)Application.Current.FindResource("Brush_Focus")), ElementKit.ColorOf(chrome.BorderBrush), "focused");
            Assert.AreNotEqual(normal, ElementKit.ColorOf(chrome.BorderBrush));

            Status.SetSeverity(box, StatusSeverity.Error);
            Update(box);

            Assert.AreEqual(ElementKit.ColorOf((Brush)Application.Current.FindResource("Brush_Status_Error_Border")), ElementKit.ColorOf(chrome.BorderBrush), "status over focus");
            Assert.AreEqual(ElementKit.ColorOf((Brush)Application.Current.FindResource("Brush_Status_Error_Background")), ElementKit.ColorOf(chrome.Background));
        });
    }

    [TestMethod]
    public void TheDisabledBox_DrawsTheDisabledFace()
    {
        DarkUiTestHost.WithTheme(Theme.Dark, () =>
        {
            SearchBox box = Show(new SearchBox { IsEnabled = false });
            var chrome = Part<ControlChrome>(box, "Chrome");

            Assert.AreEqual(ElementKit.ColorOf((Brush)Application.Current.FindResource("Brush_Control_Background_Disabled")), ElementKit.ColorOf(chrome.Background));
        });
    }

    [TestMethod]
    public void TheSearchGlyphAndTheClearMark_ReachThreeToOneOverTheInputFace_OnEveryTheme()
    {
        var low = new List<string>();

        foreach (Theme theme in DarkUiTestHost.Themes)
        {
            DarkUiTestHost.WithTheme(theme, () =>
            {
                SearchBox box = Show(new SearchBox { Text = "a" });
                Color face = ElementKit.ColorOf(Part<ControlChrome>(box, "Chrome").Background);
                Color muted = ElementKit.ColorOf((Brush)Application.Current.FindResource("Brush_Text_Muted"));

                foreach ((string name, Path path) in new[] { ("search glyph", Part<Path>(box, "SearchIcon")), ("clear mark", ElementKit.FindRequired<Path>(Part<Button>(box, "PART_ClearButton"))) })
                {
                    Assert.AreEqual(muted, ElementKit.ColorOf(path.Stroke), $"{theme} {name}");

                    double ratio = WcagContrast.Ratio(ElementKit.ColorOf(path.Stroke), face);

                    if (ratio < 3.0)
                        low.Add($"{theme} {name}: {ratio.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)}");
                }
            });
        }

        Assert.AreEqual(0, low.Count, "A glyph needs 3:1 over the face: " + string.Join(", ", low));
    }

    [TestMethod]
    public void TheBox_KeepsTheTextBoxBehaviour_BindingsAndSelection()
    {
        DarkUiTestHost.Run(() =>
        {
            SearchBox box = Show(new SearchBox { Text = "hello" });

            box.SelectAll();

            Assert.AreEqual("hello", box.SelectedText);
            Assert.IsNotNull(Part<ScrollViewer>(box, "PART_ContentHost"));
        });
    }

    private static bool PressOn(UIElement element, Key key)
    {
        var source = PresentationSource.FromVisual(element) ?? throw new InvalidOperationException("The element is not in a window.");
        var args = new KeyEventArgs(Keyboard.PrimaryDevice, source, 0, key) { RoutedEvent = Keyboard.KeyDownEvent };

        element.RaiseEvent(args);

        return args.Handled;
    }

    private static bool Press(SearchBox box, Key key)
    {
        var source = PresentationSource.FromVisual(box) ?? throw new InvalidOperationException("The box is not in a window.");
        var args = new KeyEventArgs(Keyboard.PrimaryDevice, source, 0, key) { RoutedEvent = Keyboard.KeyDownEvent };

        box.RaiseEvent(args);

        return args.Handled;
    }

    // A key event needs a presentation source, so the key tests show the box in a window that is off the screen.
    private static void InWindow(SearchBox box, Action<Window> body)
    {
        var window = new Window
        {
            Content = box,
            Width = 240,
            Height = 80,
            WindowStartupLocation = WindowStartupLocation.Manual,
            Left = -10000,
            Top = -10000,
            ShowInTaskbar = false,
            ShowActivated = false
        };

        try
        {
            window.Show();
            window.UpdateLayout();
            body(window);
        }
        finally
        {
            window.Close();
        }
    }

    private static SearchBox Show(SearchBox box)
        => Show<SearchBox>(box);

    private static T Show<T>(T element)
        where T : FrameworkElement
    {
        element.BeginInit();
        element.EndInit();

        var surface = new Border { Width = 220, Height = 40, Padding = new Thickness(8), Child = element };

        surface.Measure(new Size(220, 40));
        surface.Arrange(new Rect(0, 0, 220, 40));
        surface.UpdateLayout();
        ElementKit.Settle();

        return element;
    }

    private static void Update(FrameworkElement element)
    {
        (element.Parent as FrameworkElement ?? element).UpdateLayout();
        ElementKit.Settle();
        (element.Parent as FrameworkElement ?? element).UpdateLayout();
    }

    private static T Part<T>(FrameworkElement root, string name)
        where T : FrameworkElement
        => ElementKit.FindRequiredPart<T>(root, name);

    private sealed class QueryModel : INotifyPropertyChanged
    {
        private string _query = string.Empty;

        public event PropertyChangedEventHandler? PropertyChanged;

        public string Query
        {
            get => _query;
            set
            {
                _query = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Query)));
            }
        }
    }

    private sealed class TestCommand(Action<string?> execute, bool canExecute = true) : ICommand
    {
        public event EventHandler? CanExecuteChanged
        {
            add { }
            remove { }
        }

        public bool CanExecute(object? parameter)
            => canExecute;

        public void Execute(object? parameter)
            => execute(parameter as string);
    }
}
