using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using DarkUI.WPF;
using DarkUI.WPF.CustomControls;
using TombLib.Workbench.Tests.Infrastructure;
using TombLib.WPF.Theming;

namespace TombLib.Workbench.Tests.Theming;

/// <summary>
/// The keyboard model of the DarkUI styles: a toolbar is one tab stop and the arrow keys move inside it, as the default style of WPF has it; a style that replaces
/// the template must keep that, or Tab walks every button and never leaves (the Explorer toolbar held the focus in the real exe, so its tree could not be reached by Tab).
/// </summary>
[TestClass]
public class KeyboardNavigationTests
{
    private static T Show<T>(Func<Panel, T> build, out Window window, out TextBox after)
        where T : UIElement
    {
        var panel = new StackPanel();
        T element = build(panel);

        after = new TextBox { Text = "after" };
        panel.Children.Add(after);

        window = new Window { Content = panel, Width = 400, Height = 300, Left = -10000, Top = -10000, ShowActivated = false, ShowInTaskbar = false };
        window.Show();
        window.UpdateLayout();

        return element;
    }

    [TestMethod]
    public void ATabInAToolbar_GoesOnToTheNextControl_NotToTheNextButton()
    {
        WpfTestHost.Run(() =>
        {
            Button[] buttons = [new() { Content = "one" }, new() { Content = "two" }, new() { Content = "three" }];
            ToolBar toolbar = Show(
                panel =>
                {
                    var bar = new ToolBar();

                    foreach (Button button in buttons)
                        _ = bar.Items.Add(button);

                    panel.Children.Add(bar);

                    return bar;
                },
                out Window window,
                out TextBox after);

            try
            {
                Assert.IsTrue(buttons[0].Focus());
                Assert.IsTrue(buttons[0].MoveFocus(new TraversalRequest(FocusNavigationDirection.Next)));
                Assert.AreSame(after, Keyboard.FocusedElement, "The toolbar is one tab stop.");

                // The arrow keys move inside it.
                Assert.IsTrue(buttons[0].Focus());
                Assert.IsTrue(buttons[0].MoveFocus(new TraversalRequest(FocusNavigationDirection.Right)));
                Assert.AreSame(buttons[1], Keyboard.FocusedElement);
                Assert.IsNotNull(toolbar);
            }
            finally
            {
                window.Close();
            }
        });
    }

    [TestMethod]
    [DataRow(FocusNavigationDirection.Next)]
    [DataRow(FocusNavigationDirection.Previous)]
    public void TheListOfThePagesOfADialog_IsOneTabStop_AndTabGoesFromThePageToTheButtons(FocusNavigationDirection direction)
    {
        WpfTestHost.Run(() =>
        {
            var tabs = new TabControl();
            var fields = new TextBox[3];

            for (int i = 0; i < fields.Length; i++)
            {
                fields[i] = new TextBox();
                _ = tabs.Items.Add(new TabItem { Header = "Page " + i, Content = fields[i] });
            }

            tabs.SetResourceReference(FrameworkElement.StyleProperty, "SidebarTabControlStyle");
            tabs.SelectedIndex = 1;

            // The buttons are docked first, so they come before the pages in the tree.
            var ok = new Button { Content = "OK" };
            Show(
                panel =>
                {
                    panel.Children.Add(ok);
                    panel.Children.Add(tabs);

                    return tabs;
                },
                out Window window,
                out TextBox after);

            after.Visibility = Visibility.Collapsed;

            try
            {
                IInputElement[] order = [ok, (TabItem)tabs.Items[1], fields[1]];

                if (direction == FocusNavigationDirection.Previous)
                    order = [ok, fields[1], (TabItem)tabs.Items[1]];

                Assert.IsTrue(ok.Focus());

                for (int i = 1; i <= 2 * order.Length; i++)
                {
                    Assert.IsTrue(((UIElement)Keyboard.FocusedElement).MoveFocus(new TraversalRequest(direction)));
                    Assert.AreSame(order[i % order.Length], Keyboard.FocusedElement, "Step " + i);
                }

                Assert.AreEqual(1, tabs.SelectedIndex, "The page stays.");

                // The arrow keys change the page.
                var item = (TabItem)tabs.Items[1];

                Assert.IsTrue(item.Focus());
                Assert.IsTrue(item.MoveFocus(new TraversalRequest(FocusNavigationDirection.Down)));
                Assert.AreSame(tabs.Items[2], Keyboard.FocusedElement);
            }
            finally
            {
                window.Close();
            }
        });
    }

    private static readonly Theme[] s_palettes = [Theme.Dark, Theme.Black, Theme.Light];

    private static void Press(UIElement target, Key key)
    {
        PresentationSource source = PresentationSource.FromVisual(target)!;

        target.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, source, Environment.TickCount, key) { RoutedEvent = Keyboard.KeyDownEvent });
    }

    [TestMethod]
    public void EveryComboBox_IsOneTabStop_AndASearchableOneIsNotSkipped()
    {
        WpfTestHost.Run(() =>
        {
            try
            {
                foreach (Theme palette in s_palettes)
                {
                    ThemeManager.Apply(palette);

                    var before = new TextBox { Text = "before" };
                    var searchable = new SearchableComboBox { ItemsSource = new[] { "one", "two", "three" }, SelectedIndex = 0 };
                    var plain = new ComboBox { ItemsSource = new[] { "one", "two", "three" }, SelectedIndex = 0 };

                    Show(
                        panel =>
                        {
                            panel.Children.Add(before);
                            panel.Children.Add(searchable);
                            panel.Children.Add(plain);

                            return before;
                        },
                        out Window window,
                        out TextBox after);

                    try
                    {
                        Assert.IsTrue(before.Focus());

                        List<IInputElement> stops = [];

                        for (int i = 0; i < 8 && !ReferenceEquals(Keyboard.FocusedElement, after); i++)
                        {
                            Assert.IsTrue(((UIElement)Keyboard.FocusedElement).MoveFocus(new TraversalRequest(FocusNavigationDirection.Next)));
                            stops.Add(Keyboard.FocusedElement);
                        }

                        // The control is the stop, the arrow button inside it is not: a second Tab goes on, it does not stop on the toggle.
                        CollectionAssert.AreEqual(new object[] { searchable, plain, after }, stops, palette + ": one Tab stop per combo box, the searchable one included.");
                    }
                    finally
                    {
                        window.Close();
                    }
                }
            }
            finally
            {
                ThemeManager.Apply(Theme.Dark);
            }
        });
    }

    [TestMethod]
    public void ASearchableComboBox_OpensByTheKeyboard_AndItsSearchBoxTakesTheFocus()
    {
        WpfTestHost.Run(() =>
        {
            try
            {
                foreach (Theme palette in s_palettes)
                {
                    ThemeManager.Apply(palette);

                    var searchable = new SearchableComboBox { ItemsSource = new[] { "alpha", "beta", "gamma" }, SelectedIndex = 0 };

                    Show(
                        panel =>
                        {
                            panel.Children.Add(searchable);

                            return searchable;
                        },
                        out Window window,
                        out TextBox _);

                    try
                    {
                        foreach (Key key in new[] { Key.F4, Key.Space })
                        {
                            Assert.IsTrue(searchable.Focus());
                            Assert.IsFalse(searchable.IsDropDownOpen);

                            Press(searchable, key);
                            WpfTestHost.Flush();

                            Assert.IsTrue(searchable.IsDropDownOpen, palette + ": " + key + " opens the drop-down.");

                            WpfTestHost.WaitUntil(() => searchable.SearchTextBox is { IsKeyboardFocused: true }, palette + ": the search box takes the focus after " + key);

                            // The inner search box still works: the typed text filters the list.
                            searchable.SearchTextBox!.Text = "bet";
                            searchable.SearchTextBox.ApplySearchText();
                            WpfTestHost.Flush();

                            Assert.AreEqual("bet", searchable.SearchText);
                            CollectionAssert.AreEqual(new[] { "beta" }, searchable.Matches.Cast<string>().ToArray());

                            searchable.IsDropDownOpen = false;
                            WpfTestHost.Flush();

                            Assert.AreEqual(string.Empty, searchable.SearchText, "Closing clears the search.");
                        }
                    }
                    finally
                    {
                        window.Close();
                    }
                }
            }
            finally
            {
                ThemeManager.Apply(Theme.Dark);
            }
        });
    }
}
