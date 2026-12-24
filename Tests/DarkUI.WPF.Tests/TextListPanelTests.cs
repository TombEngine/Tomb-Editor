using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using DarkUI.WPF.CustomControls;
using DarkUI.WPF.Tests.Infrastructure;
using TestSupport;

namespace DarkUI.WPF.Tests;

/// <summary>
/// <see cref="TextListPanel"/>: a long drop-down list makes only the entries in view, and looks and takes the keys as a list that makes all of them.
/// </summary>
[TestClass]
[DoNotParallelize]
public class TextListPanelTests
{
    [TestMethod]
    public void ALongList_MakesOnlyTheEntriesInView()
        => DarkUiTestHost.Run(() =>
        {
            using var list = new ShownList(true, [.. Enumerable.Range(0, 9998).Select(static i => $"Entry {i}")], 5000);

            list.Open();

            Assert.IsTrue(list.Entries.Length is > 5 and < 100, $"{list.Entries.Length} entries were made.");
            CollectionAssert.Contains(list.EntriesInView, "Entry 5000", "The selected entry is in view.");

            list.Press(Key.Escape);
            Assert.IsFalse(list.Box.IsDropDownOpen);
            Assert.AreEqual(5000, list.Box.SelectedIndex);
        });

    [TestMethod]
    [DataRow(200, 137, "The widest entry of all of them, far below the others", 0)]
    [DataRow(200, 137, "The widest entry of all of them, far below the others", 137)]
    [DataRow(200, 20, "iiiiiiiiiiiiiiiiiiiiiiiiiiiiiiiiiiiiiiiiiiiiiii", 199)]
    [DataRow(200, 20, "WWWWWWWWWWWWWWWWWWWW", 0)]
    [DataRow(200, 20, "\u0416\u4e2d\u6587 fallback fonts \u4e2d\u6587\u4e2d\u6587\u4e2d\u6587", 0)]
    [DataRow(3, 1, "A short list with one long entry in it", 0)]
    [DataRow(3, 1, "x", 2)]
    public void TheDropDown_HasTheSizeOfAListThatMakesEveryEntry_AndKeepsIt(int count, int widestIndex, string widest, int selected)
        => DarkUiTestHost.Run(() =>
        {
            string[] items = [.. Enumerable.Range(0, count).Select(i => i == widestIndex ? widest : $"Entry {i}, {"abcdefgh"[..(i % 8)]}")];

            using var plain = new ShownList(false, items, selected);
            plain.Open();
            Size size = plain.DropDownSize;
            string[] inView = plain.EntriesInView;
            plain.Press(Key.Escape);

            using var list = new ShownList(true, items, selected);
            list.Open();

            Assert.AreEqual(size, list.DropDownSize, "open");
            CollectionAssert.AreEqual(inView, list.EntriesInView, "The entries in view.");

            foreach (Key key in new[] { Key.End, Key.Home, Key.PageDown })
            {
                list.Press(key);
                Assert.AreEqual(size, list.DropDownSize, $"after {key}");
            }
        });

    [TestMethod]
    public void ADropDownOfTheseTests_StaysOpen_WhenAnotherWindowIsActivated()
        => DarkUiTestHost.Run(() =>
        {
            using var list = new ShownList(true, [.. Enumerable.Range(0, 200).Select(static i => $"Entry {i}")], 0);

            list.Open();

            Size size = list.DropDownSize;
            var other = new Window { Width = 100, Height = 100, WindowStartupLocation = WindowStartupLocation.Manual, Left = 400, Top = 40, ShowInTaskbar = false };

            other.Show();
            other.Activate();
            ElementKit.Settle();

            list.Press(Key.End);

            Assert.AreEqual("Entry 199", list.Marked);
            Assert.AreEqual(size, list.DropDownSize);

            list.Press(Key.Escape);
            Assert.IsFalse(list.Box.IsDropDownOpen);

            other.Close();
            ElementKit.Settle();
        });

    [TestMethod]
    public void TheKeys_GoWhereTheyGoInAListThatMakesEveryEntry()
        => DarkUiTestHost.Run(() =>
        {
            string[] items = [.. Enumerable.Range(0, 300).Select(static i => $"Entry {i}")];
            Key[] keys = [Key.Down, Key.Down, Key.PageDown, Key.PageDown, Key.Up, Key.End, Key.Up, Key.PageUp, Key.Home, Key.Down, Key.End, Key.PageUp, Key.PageUp];

            string[] Walk(bool isVirtualizing)
            {
                using var list = new ShownList(isVirtualizing, items, 150);
                var places = new List<string>();

                list.Open();

                foreach (Key key in keys)
                {
                    list.Press(key);
                    places.Add($"{key}: {list.Marked}");
                }

                list.Press(Key.Enter);
                places.Add($"Enter: {list.Box.SelectedItem}");

                return [.. places];
            }

            Assert.AreEqual(string.Join(Environment.NewLine, Walk(false)), string.Join(Environment.NewLine, Walk(true)));
        });

    [TestMethod]
    public void AfterASearch_TheWholeListShowsTheItemThatWasSelectedMeanwhile()
        => DarkUiTestHost.Run(() =>
        {
            using var list = new ShownList(true, [.. Enumerable.Range(0, 9998).Select(static i => $"Entry {i}")], 0);

            list.Open();
            list.Box.SearchText = "Entry 7777";
            list.Box.SelectedIndex = 7777;
            ElementKit.Settle();
            list.Box.SearchText = string.Empty;
            ElementKit.Settle();

            Assert.AreEqual(7777, list.Box.SelectedIndex);
            Assert.IsFalse(list.Box.IsPerformingSearch);
            CollectionAssert.Contains(list.EntriesInView, "Entry 7777");
        });

    [TestMethod]
    public void NewItems_GiveTheDropDownTheirWidth()
        => DarkUiTestHost.Run(() =>
        {
            using var list = new ShownList(true, ["a", "b"], 0);

            list.Open();

            double narrow = list.DropDownSize.Width;

            list.Press(Key.Escape);
            list.Box.ItemsSource = new[] { "a", "An entry that is much wider than the ones before it" };
            list.Open();

            Assert.IsTrue(list.DropDownSize.Width > narrow + 50, $"{narrow} became {list.DropDownSize.Width}.");
        });

    /// <summary>A narrow drop-down list in a shown window, whose panel makes all entries or only the ones in view.</summary>
    private sealed class ShownList : IDisposable
    {
        private readonly Window _window;

        public ShownList(bool isVirtualizing, string[] items, int selected)
        {
            Box = new LastingComboBox { ItemsSource = items, SelectedIndex = selected, Width = 60 };

            if (isVirtualizing)
                Box.ItemsPanel = new ItemsPanelTemplate(new FrameworkElementFactory(typeof(TextListPanel)));

            _window = new Window
            {
                Content = new StackPanel { Children = { Box } },
                Width = 300,
                Height = 200,
                WindowStartupLocation = WindowStartupLocation.Manual,
                Left = 40,
                Top = 40,
                ShowInTaskbar = false
            };

            _window.Show();
            _window.Activate();
            ElementKit.Settle();
        }

        public SearchableComboBox Box { get; }

        public Size DropDownSize => DropDown.RenderSize;

        public ComboBoxItem[] Entries => [.. ElementKit.Descendants(DropDown).OfType<ComboBoxItem>()];

        public string? Marked => (string?)Entries.SingleOrDefault(static entry => entry.IsHighlighted)?.Content;

        // The entries that are not cut off, from the top down.
        public string[] EntriesInView
        {
            get
            {
                ScrollViewer viewer = ElementKit.Descendants(DropDown).OfType<ScrollViewer>().First(static viewer => viewer.Name == "wholeList");
                var area = new Rect(viewer.RenderSize);

                area.Inflate(0.5, 0.5);

                return [.. Entries.Select(entry => (Text: (string)entry.Content, Area: entry.TransformToAncestor(viewer).TransformBounds(new Rect(entry.RenderSize))))
                    .Where(entry => entry.Area.Top >= area.Top && entry.Area.Bottom <= area.Bottom)
                    .OrderBy(static entry => entry.Area.Top)
                    .Select(static entry => entry.Text)];
            }
        }

        private FrameworkElement DropDown => (FrameworkElement)ElementKit.Descendants(Box).OfType<Popup>().First().Child;

        public void Open()
        {
            Assert.IsTrue(Box.Focus(), "The list takes the focus.");
            Box.IsDropDownOpen = true;
            ElementKit.Settle();
        }

        public void Press(Key key)
        {
            // While another window is active the list has no focus. The key goes then to the search box, which takes the focus of the open list.
            UIElement target = Box.IsKeyboardFocusWithin && Keyboard.FocusedElement is UIElement focused
                ? focused
                : Box.SearchTextBox ?? throw new InvalidOperationException("The list has a search box.");

            SyntheticKeyEvents.Press(target, key);
            ElementKit.Settle();
        }

        public void Dispose()
        {
            _window.Close();
            ElementKit.Settle();
        }
    }

    /// <summary>
    /// A list that stays open until it is closed by a key or by the test. WPF closes a drop-down when its window loses the activation, the keyboard focus or the mouse capture, and on a real desktop
    /// every other window that opens or closes can take them at any time.
    /// </summary>
    private sealed class LastingComboBox : SearchableComboBox
    {
        // The handler of a class runs before the ones of its base classes.
        static LastingComboBox()
            => EventManager.RegisterClassHandler(typeof(LastingComboBox), Mouse.LostMouseCaptureEvent, new MouseEventHandler(static (_, e) => e.Handled = true));

        public LastingComboBox()
            => SetResourceReference(StyleProperty, typeof(SearchableComboBox));

        // The base class closes the list here.
        protected override void OnIsKeyboardFocusWithinChanged(DependencyPropertyChangedEventArgs e)
        { }
    }
}
