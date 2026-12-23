using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Threading;
using DarkUI.WPF.CustomControls;
using DarkUI.WPF.Tests.Infrastructure;
using TestSupport;

namespace DarkUI.WPF.Tests;

/// <summary>
/// The search of <see cref="SearchableComboBox"/>: it only looks. Nothing is selected and nothing is written to a binding until the user takes a match, and then in one step from the old item to
/// the new one. Typing on the list starts the search with the typed character.
/// </summary>
[TestClass]
[DoNotParallelize]
public class SearchableComboBoxTests
{
    private static readonly string[] s_names = ["Lara", "Wolf", "Bear", "Bat", "Lion", "Lioness", "Crocodile", "Rat"];

    private sealed record Named(string Name, int Number);

    /// <summary>A view model that writes down everything that a binding puts into it.</summary>
    private sealed class Model : INotifyPropertyChanged
    {
        private object? _item;
        private int _index;

        public event PropertyChangedEventHandler? PropertyChanged;

        public List<string> Writes { get; } = [];

        public object? Item
        {
            get => _item;
            set
            {
                Writes.Add(value?.ToString() ?? "null");
                _item = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Item)));
            }
        }

        public int Index
        {
            get => _index;
            set
            {
                Writes.Add(value.ToString());
                _index = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Index)));
            }
        }
    }

    /// <summary>A view model that uses an entry and clears its value at once, as a list that only fills another field does.</summary>
    private sealed class ClearingModel : INotifyPropertyChanged
    {
        private object? _item;
        private int _index = -1;

        public event PropertyChangedEventHandler? PropertyChanged;

        public List<string> Used { get; } = [];

        public object? Item
        {
            get => _item;
            set
            {
                if (Equals(_item, value))
                    return;

                _item = value;

                if (value is not null)
                {
                    Used.Add(value.ToString()!);
                    Item = null;
                }

                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Item)));
            }
        }

        public int Index
        {
            get => _index;
            set
            {
                if (_index == value)
                    return;

                _index = value;

                if (value >= 0)
                {
                    Used.Add(s_names[value]);
                    Index = -1;
                }

                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Index)));
            }
        }
    }

    /// <summary>A list in a shown window, with the counts of what it reported.</summary>
    private sealed class Bench : IDisposable
    {
        private readonly Window _window;

        public Bench(IEnumerable<object>? items = null, Action<SearchableComboBox>? setUp = null, string? boundTo = nameof(Model.Item), object? selected = null, params FrameworkElement[] others)
        {
            object[] source = [.. items ?? s_names];

            List = new SearchableComboBox();

            if (setUp is null)
                List.ItemsSource = source;
            else
                setUp(List);

            if (boundTo is nameof(Model.Item))
            {
                Model.Item = selected ?? List.Items[^1];
                List.SetBinding(Selector.SelectedItemProperty, new Binding(boundTo) { Source = Model, Mode = BindingMode.TwoWay });
            }
            else if (boundTo is nameof(Model.Index))
            {
                Model.Index = List.Items.Count - 1;
                List.SetBinding(Selector.SelectedIndexProperty, new Binding(boundTo) { Source = Model, Mode = BindingMode.TwoWay });
            }

            var panel = new StackPanel();

            panel.Children.Add(List);

            foreach (FrameworkElement other in others)
                panel.Children.Add(other);

            _window = new Window
            {
                Content = panel,
                Width = 300,
                Height = 200,
                WindowStartupLocation = WindowStartupLocation.Manual,
                Left = 40,
                Top = 40,
                ShowInTaskbar = false
            };

            _window.Show();
            _window.Activate();
            Settle();

            Model.Writes.Clear();
            List.SelectionChanged += (_, e) => Changes.Add($"{string.Join(",", e.RemovedItems.Cast<object>())} -> {string.Join(",", e.AddedItems.Cast<object>())}");
        }

        public SearchableComboBox List { get; }

        public Model Model { get; } = new();

        /// <summary>Gets the selection changes that the list reported.</summary>
        public List<string> Changes { get; } = [];

        public TextBox SearchBox => List.SearchTextBox ?? throw new InvalidOperationException("The list has no search box.");

        /// <summary>Gets the texts of the rows that the drop-down shows.</summary>
        public string[] Shown => [.. Rows.Select(static row => row.Content?.ToString() ?? string.Empty)];

        public IEnumerable<ComboBoxItem> Rows
        {
            get
            {
                Settle();

                return ElementKit.Descendants(PopupOf(List).Child).OfType<ComboBoxItem>().Where(static row => row.IsVisible);
            }
        }

        public void Open()
        {
            Assert.IsTrue(List.Focus(), "The list takes the focus.");
            List.IsDropDownOpen = true;
            Settle();
        }

        public void Close()
        {
            List.IsDropDownOpen = false;
            Settle();
        }

        /// <summary>Puts a text into the search box, as typing in it does.</summary>
        public void Search(string text)
        {
            _ = Keyboard.Focus(SearchBox);
            SearchBox.Text = text;
            Settle();
        }

        /// <summary>Types one text on the element that has the focus.</summary>
        public static void Type(string text)
        {
            var target = Keyboard.FocusedElement;

            Assert.IsNotNull(target, "Something has the focus.");
            _ = TextCompositionManager.StartComposition(new TextComposition(InputManager.Current, target, text));
        }

        /// <summary>Presses a key on the element that has the focus and tells whether something took it.</summary>
        public static bool Press(Key key, ModifierKeys modifiers = ModifierKeys.None)
        {
            var target = (UIElement?)Keyboard.FocusedElement ?? throw new InvalidOperationException("Nothing has the focus.");
            PresentationSource source = PresentationSource.FromVisual(target) ?? throw new InvalidOperationException("The element with the focus is not shown.");
            KeyEventArgs preview = SyntheticKeyEvents.KeyDown(source, key, modifiers);

            target.RaiseEvent(preview);

            if (!preview.Handled)
            {
                KeyEventArgs down = SyntheticKeyEvents.KeyDown(source, key, modifiers);

                down.RoutedEvent = Keyboard.KeyDownEvent;
                target.RaiseEvent(down);
                Settle();

                return down.Handled;
            }

            Settle();

            return true;
        }

        public void CloseWindow()
        {
            _window.Close();
            Settle();
        }

        public void AssertNothingHappened(string when)
        {
            Assert.AreEqual(0, Changes.Count, $"{when}: SelectionChanged: {string.Join("; ", Changes)}");
            Assert.AreEqual(0, Model.Writes.Count, $"{when}: the binding wrote {string.Join(", ", Model.Writes)}");
        }

        public void Dispose()
        {
            _window.Close();
            Settle();
        }
    }

    [TestMethod]
    [DataRow(nameof(Model.Item))]
    [DataRow(nameof(Model.Index))]
    public void ASearch_WritesNothing_UntilAMatchIsTaken(string boundTo)
    {
        DarkUiTestHost.Run(() =>
        {
            using var bench = new Bench(boundTo: boundTo);

            bench.Open();
            bench.AssertNothingHappened("Opening");

            foreach (string text in new[] { "w", "wo", "zzzz" })
            {
                bench.Search(text);
                bench.AssertNothingHappened("Typing " + text);
            }

            _ = Bench.Press(Key.Enter);
            bench.AssertNothingHappened("Enter without a match");
            Assert.AreEqual("Rat", bench.List.SelectedItem);
            Assert.AreEqual(0, bench.Shown.Length, "The drop-down says that nothing was found.");

            bench.Search(string.Empty);
            bench.AssertNothingHappened("Clearing the text");
            CollectionAssert.AreEqual(s_names, bench.Shown, "The whole list is back.");

            bench.Search("zzzz");
            _ = Bench.Press(Key.Enter);
            _ = Bench.Press(Key.Escape);
            Assert.IsFalse(bench.List.IsDropDownOpen, "Escape closes the list.");
            bench.AssertNothingHappened("Escape");

            bench.Open();
            bench.Search("zzzz");
            _ = Bench.Press(Key.Enter);
            bench.Close();
            bench.AssertNothingHappened("Closing");
            Assert.AreEqual("Rat", bench.List.SelectedItem);
            Assert.AreEqual(s_names.Length - 1, bench.List.SelectedIndex);
        });
    }

    [TestMethod]
    public void Enter_GoesFromTheOldItemToTheMatch_InOneStep_AndOnToTheNextMatch()
    {
        DarkUiTestHost.Run(() =>
        {
            using var bench = new Bench();

            bench.Open();
            bench.Search("lion");
            _ = Bench.Press(Key.Enter);

            CollectionAssert.AreEqual(new[] { "Lion" }, bench.Model.Writes);
            CollectionAssert.AreEqual(new[] { "Rat -> Lion" }, bench.Changes);
            CollectionAssert.AreEqual(new[] { "Lion", "Lioness" }, bench.Shown);
            Assert.IsTrue(bench.List.IsDropDownOpen, "The list stays open for the next match.");
            Assert.IsTrue(bench.SearchBox.IsKeyboardFocused, "The search box keeps the focus.");

            _ = Bench.Press(Key.Enter);
            _ = Bench.Press(Key.Enter);

            CollectionAssert.AreEqual(new[] { "Rat -> Lion", "Lion -> Lioness", "Lioness -> Lion" }, bench.Changes, "The last match is followed by the first.");

            // A changed text starts at the top again.
            bench.Search("la");
            _ = Bench.Press(Key.Enter);
            Assert.AreEqual("Lara", bench.List.SelectedItem);

            bench.Changes.Clear();
            bench.Model.Writes.Clear();
            bench.Close();

            bench.AssertNothingHappened("Closing after a match");
            Assert.IsFalse(bench.List.IsDropDownOpen, "The first try closes the list.");
            Assert.AreEqual("Lara", bench.List.SelectedItem);
            Assert.AreEqual(string.Empty, bench.List.SearchText);

            bench.Open();
            CollectionAssert.AreEqual(s_names, bench.Shown, "The next opening shows the whole list.");
        });
    }

    [TestMethod]
    public void TheIndexOfAMatch_IsItsPlaceInTheWholeList()
    {
        DarkUiTestHost.Run(() =>
        {
            using var bench = new Bench(boundTo: nameof(Model.Index));

            bench.Open();
            bench.Search("croc");
            _ = Bench.Press(Key.Enter);
            bench.Close();

            CollectionAssert.AreEqual(new[] { "6" }, bench.Model.Writes);
            Assert.AreEqual("Crocodile", bench.List.SelectedItem);
        });
    }

    [TestMethod]
    public void AClickOnAMatch_SelectsIt_InOneStep_AndCloses()
    {
        DarkUiTestHost.Run(() =>
        {
            using var bench = new Bench();

            bench.Open();
            bench.Search("lion");
            _ = Bench.Press(Key.Enter);
            bench.Changes.Clear();
            bench.Model.Writes.Clear();

            Click(bench.Rows.Single(static row => Equals(row.Content, "Lioness")));

            CollectionAssert.AreEqual(new[] { "Lion -> Lioness" }, bench.Changes);
            CollectionAssert.AreEqual(new[] { "Lioness" }, bench.Model.Writes);
            Assert.IsFalse(bench.List.IsDropDownOpen);
            Assert.AreEqual(5, bench.List.SelectedIndex);
        });
    }

    [TestMethod]
    public void TwoItemsWithTheSameText_AreTwoMatches()
    {
        DarkUiTestHost.Run(() =>
        {
            using var bench = new Bench(["Door", "Key", "Key", "Lock"], boundTo: nameof(Model.Index));

            bench.Open();
            bench.Search("key");
            _ = Bench.Press(Key.Enter);
            _ = Bench.Press(Key.Enter);

            CollectionAssert.AreEqual(new[] { "1", "2" }, bench.Model.Writes);
        });
    }

    [TestMethod]
    public void TheArrowKeys_WalkThroughTheMatches_AndEnterTakesTheMarkedOne()
    {
        DarkUiTestHost.Run(() =>
        {
            using var bench = new Bench(["Lion 1", "Wolf 1", "Lion 2", "Wolf 2", "Lion 3", "Rat"]);

            bench.Open();
            bench.Search("lion");
            _ = Bench.Press(Key.Enter);
            _ = Bench.Press(Key.Down);
            _ = Bench.Press(Key.Down);

            CollectionAssert.AreEqual(new[] { "Rat -> Lion 1" }, bench.Changes, "The arrow keys only mark.");

            _ = Bench.Press(Key.Enter);

            CollectionAssert.AreEqual(new[] { "Rat -> Lion 1", "Lion 1 -> Lion 3" }, bench.Changes);
            Assert.IsFalse(bench.List.IsDropDownOpen, "Enter on a marked entry takes it and closes, as in every drop-down list.");

            // Without a search the arrow keys walk through the whole list.
            bench.Changes.Clear();
            bench.Open();
            _ = Bench.Press(Key.Up);
            _ = Bench.Press(Key.Enter);
            CollectionAssert.AreEqual(new[] { "Lion 3 -> Wolf 2" }, bench.Changes);
            Assert.IsFalse(bench.List.IsDropDownOpen);
        });
    }

    [TestMethod]
    public void AnArrowKeyAfterTyping_MarksTheFirstMatch_AndSelectsNothing()
    {
        DarkUiTestHost.Run(() =>
        {
            using var bench = new Bench(selected: "Bear");

            bench.Open();
            bench.Search("cro");
            _ = Bench.Press(Key.Down);

            CollectionAssert.AreEqual(new[] { "Crocodile" }, bench.Shown);
            bench.AssertNothingHappened("Down");

            _ = Bench.Press(Key.Enter);
            CollectionAssert.AreEqual(new[] { "Bear -> Crocodile" }, bench.Changes);
            Assert.IsFalse(bench.List.IsDropDownOpen);

            // The same after another search, whose matches are still shown.
            bench.Changes.Clear();
            bench.Open();
            bench.Search("lion");
            _ = Bench.Press(Key.Enter);
            bench.Search("wol");
            _ = Bench.Press(Key.Down);
            _ = Bench.Press(Key.Enter);
            CollectionAssert.AreEqual(new[] { "Crocodile -> Lion", "Lion -> Wolf" }, bench.Changes);

            // Without a match nothing is marked, so Enter leaves the list open as it does without the arrow key.
            bench.Changes.Clear();
            bench.Model.Writes.Clear();
            bench.Open();
            bench.Search("zzzz");
            _ = Bench.Press(Key.Down);
            _ = Bench.Press(Key.Enter);
            Assert.IsTrue(bench.List.IsDropDownOpen);
            bench.AssertNothingHappened("No match");
        });
    }

    [TestMethod]
    [DataRow(nameof(ClearingModel.Item))]
    [DataRow(nameof(ClearingModel.Index))]
    public void AnEntryThatTheViewModelClearedAfterUse_CanBeFoundAndClickedAgain(string boundTo)
    {
        DarkUiTestHost.Run(() =>
        {
            var model = new ClearingModel();

            using var bench = new Bench(boundTo: null);

            bench.List.SetBinding(boundTo == nameof(ClearingModel.Item) ? Selector.SelectedItemProperty : Selector.SelectedIndexProperty,
                new Binding(boundTo) { Source = model, Mode = BindingMode.TwoWay });

            for (int i = 1; i <= 2; i++)
            {
                bench.Open();
                bench.Search("croc");
                _ = Bench.Press(Key.Enter);
                Assert.AreEqual((2 * i) - 1, model.Used.Count, $"Enter, time {i}");
                Click(bench.Rows.Single());
                Assert.AreEqual(2 * i, model.Used.Count, $"Click, time {i}");
            }

            Assert.IsTrue(model.Used.All(static name => name == "Crocodile"));
        });
    }

    [TestMethod]
    [DataRow(nameof(Model.Item))]
    [DataRow(nameof(Model.Index))]
    public void AnEntryThatTheViewModelLeft_CanBeFoundAgain(string boundTo)
    {
        DarkUiTestHost.Run(() =>
        {
            using var bench = new Bench(boundTo: boundTo);

            for (int i = 0; i < 3; i++)
            {
                bench.Model.Writes.Clear();
                bench.Open();
                bench.Search("croc");
                _ = Bench.Press(Key.Enter);
                bench.Close();
                Assert.AreEqual(1, bench.Model.Writes.Count, $"Search {i}");
                Assert.AreEqual("Crocodile", bench.List.SelectedItem);

                // Another place of the window chooses another entry, or none.
                bench.Model.Item = i == 0 ? "Bat" : null;
                bench.Model.Index = i == 0 ? 3 : -1;
                Settle();
            }
        });
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void Tab_GoesFromTheSearchToTheEntries_AndEnterTakesTheOneItIsOn(bool searching)
    {
        DarkUiTestHost.Run(() =>
        {
            using var bench = new Bench();

            bench.Open();

            if (searching)
            {
                bench.Search("lion");
                _ = Bench.Press(Key.Enter);
                _ = Bench.Press(Key.Enter);
                bench.Changes.Clear();
                bench.Model.Writes.Clear();
            }

            _ = Bench.Press(Key.Tab);
            Assert.AreSame(bench.List.SearchButton, Keyboard.FocusedElement);
            _ = Bench.Press(Key.Tab);

            var entry = Keyboard.FocusedElement as ComboBoxItem;

            Assert.IsNotNull(entry, $"The focus is on {Keyboard.FocusedElement}.");
            Assert.IsTrue(entry.IsHighlighted);

            object item = entry.Content;

            CollectionAssert.Contains(searching ? new[] { "Lion", "Lioness" } : s_names, item);
            bench.AssertNothingHappened("Tab");

            // The way back, and to the entry again.
            _ = Bench.Press(Key.Tab, ModifierKeys.Shift);
            Assert.AreSame(bench.List.SearchButton, Keyboard.FocusedElement);
            _ = Bench.Press(Key.Tab);
            Assert.AreSame(entry, Keyboard.FocusedElement);

            _ = Bench.Press(Key.Enter);
            Assert.AreEqual(item, bench.List.SelectedItem);
            Assert.IsFalse(bench.List.IsDropDownOpen);

            // An arrow key and text go back to the search box.
            bench.Open();
            _ = Bench.Press(Key.Tab);
            _ = Bench.Press(Key.Tab);
            Assert.IsInstanceOfType(Keyboard.FocusedElement, typeof(ComboBoxItem));
            Bench.Type("w");
            Settle();
            Assert.IsTrue(bench.SearchBox.IsKeyboardFocused);
            Assert.AreEqual("w", bench.SearchBox.Text);
        });
    }

    [TestMethod]
    public void OnlyTab_TakesTheFocusOutOfTheSearchBox()
    {
        DarkUiTestHost.Run(() =>
        {
            using var bench = new Bench();

            bench.Open();
            Assert.IsTrue(bench.SearchBox.IsKeyboardFocused);

            // WPF does this when it goes to an entry and when the mouse is over one.
            _ = bench.Rows.First().Focus();
            Assert.IsTrue(bench.SearchBox.IsKeyboardFocused, "The whole list");

            _ = Bench.Press(Key.Down);
            Assert.IsTrue(bench.SearchBox.IsKeyboardFocused, "After an arrow key");

            bench.Search("lion");
            _ = Bench.Press(Key.Enter);
            _ = bench.Rows.First().Focus();
            Assert.IsTrue(bench.SearchBox.IsKeyboardFocused, "The matches");
        });
    }

    [TestMethod]
    public void AMatchThatIsTakenBeforeTheMatchesFollowTheItems_IsTheOneThatWasShown()
    {
        DarkUiTestHost.Run(() =>
        {
            var items = new ObservableCollection<string>(s_names);

            using var bench = new Bench(setUp: list => list.ItemsSource = items);

            bench.Open();
            bench.Search("lion");
            _ = Bench.Press(Key.Enter);

            ComboBoxItem lioness = bench.Rows.Last();

            // No time for the matches to follow between the change of the items and the click.
            items.Insert(0, "First");
            Click(lioness);
            Assert.AreEqual("Lioness", bench.List.SelectedItem);

            bench.Open();
            bench.Search("wolf");
            _ = Bench.Press(Key.Enter);
            bench.Search("lion");
            _ = Bench.Press(Key.Enter);
            bench.Changes.Clear();
            bench.Model.Writes.Clear();
            lioness = bench.Rows.Last();
            _ = items.Remove("Lioness");
            Click(lioness);
            Assert.AreEqual("Lion", bench.List.SelectedItem, "The entry is gone, so nothing is taken.");
            bench.AssertNothingHappened("A removed entry");
        });
    }

    [TestMethod]
    [DataRow(nameof(Model.Item))]
    [DataRow(nameof(Model.Index))]
    public void ASearch_KeepsAOneWayBinding(string boundTo)
    {
        DarkUiTestHost.Run(() =>
        {
            var model = new Model { Item = "Rat", Index = 7 };
            DependencyProperty property = boundTo == nameof(Model.Item) ? Selector.SelectedItemProperty : Selector.SelectedIndexProperty;

            using var bench = new Bench(boundTo: null);

            bench.List.SetBinding(property, new Binding(boundTo) { Source = model, Mode = BindingMode.OneWay });
            bench.Open();
            bench.Search("lion");
            _ = Bench.Press(Key.Enter);
            Click(bench.Rows.Last());
            Assert.AreEqual("Lioness", bench.List.SelectedItem);

            model.Item = "Wolf";
            model.Index = 1;
            Assert.IsNotNull(bench.List.GetBindingExpression(property));
            Assert.AreEqual("Wolf", bench.List.SelectedItem, "The list still follows the view model.");
        });
    }

    [TestMethod]
    public void ClosingWithAKey_TakesNoEntryThatOnlyLiesUnderTheMouse()
    {
        DarkUiTestHost.Run(() =>
        {
            foreach ((Key key, ModifierKeys modifiers) in new[] { (Key.F4, ModifierKeys.None), (Key.Up, ModifierKeys.Alt), (Key.Escape, ModifierKeys.None) })
            {
                using var bench = new Bench();

                bench.Open();
                bench.Search("lion");
                _ = Bench.Press(Key.Enter);
                bench.Changes.Clear();
                bench.Model.Writes.Clear();
                _ = Bench.Press(key, modifiers);

                Assert.IsFalse(bench.List.IsDropDownOpen, key + " closes the list.");
                bench.AssertNothingHappened(key.ToString());
            }
        });
    }

    [TestMethod]
    public void ListsThatShareACollection_DoNotFilterEachOther()
    {
        DarkUiTestHost.Run(() =>
        {
            var shared = new ObservableCollection<string>(s_names);
            var second = new SearchableComboBox { ItemsSource = shared, SelectedIndex = 7 };
            var plain = new ListBox { ItemsSource = shared, SelectedIndex = 7, Height = 60 };
            int otherChanges = 0;

            second.SelectionChanged += (_, _) => otherChanges++;
            plain.SelectionChanged += (_, _) => otherChanges++;

            using var bench = new Bench(setUp: list => list.ItemsSource = shared, others: [second, plain]);

            otherChanges = 0;
            bench.Open();

            foreach (string text in new[] { "zzzz", "croc" })
            {
                bench.Search(text);
                _ = Bench.Press(Key.Enter);

                Assert.AreEqual(s_names.Length, second.Items.Count);
                Assert.AreEqual(s_names.Length, plain.Items.Count);
                Assert.IsNull(CollectionViewSource.GetDefaultView(shared).Filter);
                Assert.AreEqual(0, otherChanges, "The other lists keep their entry.");
            }

            bench.CloseWindow();
            Assert.IsNull(CollectionViewSource.GetDefaultView(shared).Filter, "Nothing is left when the window closes during a search.");
        });
    }

    [TestMethod]
    public void AListThatFollowsTheCurrentItem_MovesItOnlyToAMatch()
    {
        DarkUiTestHost.Run(() =>
        {
            var shared = new ObservableCollection<string>(s_names);
            ICollectionView view = CollectionViewSource.GetDefaultView(shared);
            var current = new List<object?>();

            using var bench = new Bench(setUp: list =>
            {
                list.IsSynchronizedWithCurrentItem = true;
                list.ItemsSource = shared;
            });

            view.CurrentChanged += (_, _) => current.Add(view.CurrentItem);
            bench.Open();
            bench.Search("zzzz");
            _ = Bench.Press(Key.Enter);
            bench.Search("wolf");
            _ = Bench.Press(Key.Enter);
            bench.Close();

            CollectionAssert.AreEqual(new[] { "Wolf" }, current);
            CollectionAssert.AreEqual(new[] { "Wolf" }, bench.Model.Writes);
        });
    }

    [TestMethod]
    public void ItemsThatChangeDuringASearch_ShowInTheMatches_AndTheSelectionStays()
    {
        DarkUiTestHost.Run(() =>
        {
            var items = new ObservableCollection<string>(s_names);

            using var bench = new Bench(setUp: list => list.ItemsSource = items);

            bench.Open();
            bench.Search("lion");
            _ = Bench.Press(Key.Enter);
            bench.Changes.Clear();
            bench.Model.Writes.Clear();

            items.Insert(0, "Old lion");
            _ = items.Remove("Lioness");
            CollectionAssert.AreEqual(new[] { "Old lion", "Lion" }, bench.Shown);
            bench.AssertNothingHappened("New items");

            Click(bench.Rows.First());
            CollectionAssert.AreEqual(new[] { "Lion -> Old lion" }, bench.Changes);
            Assert.AreEqual(0, bench.List.SelectedIndex);
        });
    }

    [TestMethod]
    public void TheSearchReadsTheTextThatTheListShows()
    {
        DarkUiTestHost.Run(() =>
        {
            Named[] items = [new("First", 1), new("Second", 2), new("Third", 3)];

            using var bench = new Bench(setUp: list =>
            {
                list.DisplayMemberPath = nameof(Named.Name);
                list.ItemsSource = items;
            });

            bench.Open();
            bench.Search("number");
            _ = Bench.Press(Key.Enter);
            bench.AssertNothingHappened("A text that only the code knows");

            bench.Search("sec");
            _ = Bench.Press(Key.Enter);
            Assert.AreSame(items[1], bench.List.SelectedItem);

            string[] texts = [.. bench.Rows.SelectMany(static row => ElementKit.Descendants(row)).OfType<TextBlock>().Select(static block => block.Text)];

            CollectionAssert.AreEqual(new[] { "Second" }, texts, "The matches show the same text as the whole list.");
        });
    }

    [TestMethod]
    public void AListOfSeveralThousandEntries_MakesOnlyTheRowsOfTheMatchesInView()
    {
        DarkUiTestHost.Run(() =>
        {
            const int count = 5000;

            using var bench = new Bench([.. Enumerable.Range(0, count).Select(static i => $"Entry {i}")]);

            bench.Open();
            bench.Search("entry");

            var watch = Stopwatch.StartNew();

            for (int i = 0; i < 20; i++)
                _ = Bench.Press(Key.Enter);

            Console.WriteLine($"20 searches in {count} entries: {watch.ElapsedMilliseconds} ms");
            Assert.AreEqual("Entry 19", bench.List.SelectedItem);
            Assert.AreEqual(20, bench.Changes.Count);
            Assert.AreEqual(count, bench.List.Matches.Count);
            Assert.IsTrue(bench.Rows.Count() < 100);

            _ = Bench.Press(Key.End);
            _ = Bench.Press(Key.Enter);
            Assert.AreEqual("Entry 20", bench.List.SelectedItem, "With a text in the search box End belongs to the text, and Enter goes on.");
        });
    }

    [TestMethod]
    public void TheDropDownOfANarrowList_KeepsItsWidthDuringASearch()
    {
        DarkUiTestHost.Run(() =>
        {
            using var bench = new Bench(["Bat", "An entry with a very long name", "Cat"]);

            bench.List.Width = 19;
            bench.Open();

            var popup = (FrameworkElement)PopupOf(bench.List).Child;
            double width = popup.ActualWidth;

            Assert.IsTrue(width > 100, "The drop-down is as wide as its entries.");

            foreach (string text in new[] { "bat", "zzzz" })
            {
                bench.Search(text);
                _ = Bench.Press(Key.Enter);
                Assert.AreEqual(width, popup.ActualWidth, 1.0, text);
            }
        });
    }

    [TestMethod]
    public void OneWrongLetter_FindsNearTexts_ButASingleLetterThatIsNowhereFindsNothing()
    {
        DarkUiTestHost.Run(() =>
        {
            using var bench = new Bench();

            bench.Open();
            bench.Search("wulf");
            _ = Bench.Press(Key.Enter);
            Assert.AreEqual("Wolf", bench.List.SelectedItem);

            bench.Changes.Clear();
            bench.Model.Writes.Clear();
            bench.Search("z");
            _ = Bench.Press(Key.Enter);
            bench.AssertNothingHappened("A letter that no entry has");
        });
    }

    [TestMethod]
    public void ItemsWrittenInXaml_CanBeSearched()
    {
        DarkUiTestHost.Run(() =>
        {
            using var bench = new Bench(setUp: static list =>
            {
                foreach (string name in s_names)
                    list.Items.Add(new ComboBoxItem { Content = name });

                list.SelectedIndex = 0;
            }, boundTo: null);

            bench.Open();
            bench.Search("croc");
            _ = Bench.Press(Key.Enter);

            CollectionAssert.AreEqual(new[] { "Crocodile" }, bench.Shown);
            Assert.AreEqual(6, bench.List.SelectedIndex);
            Assert.AreEqual(1, bench.Changes.Count);

            bench.Close();
            Assert.AreEqual(6, bench.List.SelectedIndex);
        });
    }

    [TestMethod]
    public void TypingOnTheClosedList_OpensItWithTheTypedText_AndSelectsNothing()
    {
        DarkUiTestHost.Run(() =>
        {
            using var bench = new Bench();

            Assert.IsTrue(bench.List.Focus());

            // The next character can come before the search box has the focus.
            Bench.Type("w");
            Bench.Type("o");
            Settle();
            Bench.Type("l");
            Settle();

            Assert.IsTrue(bench.List.IsDropDownOpen);
            Assert.IsTrue(bench.SearchBox.IsKeyboardFocused);
            Assert.AreEqual("wol", bench.SearchBox.Text);
            Assert.AreEqual("wol", bench.List.SearchText);
            bench.AssertNothingHappened("Typing");

            _ = Bench.Press(Key.Enter);
            CollectionAssert.AreEqual(new[] { "Rat -> Wolf" }, bench.Changes);
        });
    }

    [TestMethod]
    public void TextOfADeadKeyOrAnInputMethod_StartsTheSearchToo()
    {
        DarkUiTestHost.Run(() =>
        {
            foreach (string text in new[] { "\u00EA", "\u65E5\u672C" })
            {
                using var bench = new Bench();

                Assert.IsTrue(bench.List.Focus());
                Bench.Type(text);
                Settle();
                Assert.AreEqual(text, bench.SearchBox.Text);
                bench.AssertNothingHappened(text);
            }
        });
    }

    [TestMethod]
    public void TypingInAListThatIsOpen_GoesIntoTheSearch()
    {
        DarkUiTestHost.Run(() =>
        {
            using var bench = new Bench();

            // Opened as a click on the arrow opens it: the focus is on the list.
            bench.Open();
            Bench.Type("b");
            Bench.Type("a");
            Settle();

            Assert.AreEqual("ba", bench.SearchBox.Text);
            bench.AssertNothingHappened("Typing");

            // After the arrow keys too.
            _ = Bench.Press(Key.Down);
            Bench.Type("t");
            Settle();
            Assert.AreEqual("bat", bench.SearchBox.Text);
            bench.AssertNothingHappened("Typing after an arrow key");
        });
    }

    [TestMethod]
    public void KeysThatAreNoText_KeepWhatTheyDo()
    {
        DarkUiTestHost.Run(() =>
        {
            using var bench = new Bench();

            Assert.IsTrue(bench.List.Focus());
            Assert.IsTrue(Bench.Press(Key.Space));
            Assert.IsTrue(bench.List.IsDropDownOpen);
            Assert.AreEqual(string.Empty, bench.SearchBox.Text, "Space opens and writes nothing.");
            bench.Close();

            foreach (string text in new[] { "\r", "\b", "\u001B", "\t", string.Empty })
            {
                Assert.IsTrue(bench.List.Focus());
                Bench.Type(text);
                Settle();
                Assert.IsFalse(bench.List.IsDropDownOpen, "A control character opens nothing.");
            }

            bench.AssertNothingHappened("Space and control characters");

            foreach ((Key key, ModifierKeys modifiers, string expected) in new[]
            {
                (Key.Home, ModifierKeys.None, "Lara"),
                (Key.Down, ModifierKeys.None, "Wolf"),
                (Key.End, ModifierKeys.None, "Rat"),
                (Key.Up, ModifierKeys.None, "Crocodile")
            })
            {
                Assert.IsTrue(Bench.Press(key, modifiers), key.ToString());
                Assert.AreEqual(expected, bench.List.SelectedItem, key.ToString());
                Assert.IsFalse(bench.List.IsDropDownOpen, key.ToString());
            }

            foreach ((Key key, ModifierKeys modifiers) in new[]
            {
                (Key.A, ModifierKeys.None), (Key.A, ModifierKeys.Control), (Key.F5, ModifierKeys.None), (Key.Enter, ModifierKeys.None), (Key.Escape, ModifierKeys.None), (Key.Tab, ModifierKeys.None)
            })
            {
                Assert.IsFalse(Bench.Press(key, modifiers), key + " is left to the window.");
                Assert.IsFalse(bench.List.IsDropDownOpen, key.ToString());
            }

            Assert.IsTrue(Bench.Press(Key.Down, ModifierKeys.Alt));
            Assert.IsTrue(bench.List.IsDropDownOpen, "Alt+Down opens the list.");

            // With an empty search box Home and End go through the list; with a text they belong to the text.
            _ = Bench.Press(Key.Home);
            _ = Bench.Press(Key.Enter);
            Assert.AreEqual("Lara", bench.List.SelectedItem);
        });
    }

    [TestMethod]
    public void AClosedListAfterASearch_StillStepsWithTheWheel()
    {
        DarkUiTestHost.Run(() =>
        {
            using var bench = new Bench();

            bench.Open();
            bench.Search("wolf");
            _ = Bench.Press(Key.Enter);
            bench.Close();
            bench.Changes.Clear();

            Assert.IsTrue(bench.List.Focus());
            bench.List.RaiseEvent(new MouseWheelEventArgs(Mouse.PrimaryDevice, Environment.TickCount, -120) { RoutedEvent = UIElement.PreviewMouseWheelEvent });
            CollectionAssert.AreEqual(new[] { "Wolf -> Bear" }, bench.Changes);
        });
    }

    [TestMethod]
    public void OpenAndFocusSearch_PutsTheCursorIntoTheSearch()
    {
        DarkUiTestHost.Run(() =>
        {
            using var bench = new Bench();

            bench.List.OpenAndFocusSearch();
            Settle();

            Assert.IsTrue(bench.List.IsDropDownOpen);
            Assert.IsTrue(bench.SearchBox.IsKeyboardFocused);
            Bench.Type("b");
            Bench.Type("e");
            Assert.AreEqual("be", bench.SearchBox.Text);
            bench.AssertNothingHappened("Opening for a search");
        });
    }

    private static void Settle()
        => Dispatcher.CurrentDispatcher.Invoke(static () => { }, DispatcherPriority.ApplicationIdle);

    private static void Click(UIElement target)
    {
        foreach (RoutedEvent routedEvent in new[] { Mouse.MouseDownEvent, Mouse.MouseUpEvent })
            target.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, Environment.TickCount, MouseButton.Left) { RoutedEvent = routedEvent });

        Settle();
    }

    private static Popup PopupOf(DependencyObject list)
        => ElementKit.FindRequired<Popup>(list);
}
