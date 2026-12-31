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
/// The search text of a <see cref="SearchBox"/>, which follows the typing after a pause, and the keys of a box that filters a list: Enter only passes the text on, and Down goes to the list.
/// </summary>
[TestClass]
public class SearchBoxSearchTextTests
{
    // Long enough for a test to look at a text that still waits, short enough not to hold the run up.
    private static readonly TimeSpan s_delay = TimeSpan.FromMilliseconds(60.0);

    // No test waits this long: a text that has to go on at once is told apart from one that waited.
    private static readonly TimeSpan s_never = TimeSpan.FromMinutes(5.0);

    [TestMethod]
    public void FiveLetters_AreSearchedOnce_AfterTheTypingStopped() => InWindow(s_delay, bench =>
    {
        foreach (string text in new[] { "n", "ne", "nee", "need", "needl" })
            bench.Type(text);

        Assert.AreEqual(0, bench.Model.Received.Count, "No search ran while the keys came in.");

        WaitUntil(() => bench.Model.Received.Count > 0);
        Pump(s_delay * 3);

        CollectionAssert.AreEqual(new[] { "needl" }, bench.Model.Received);
    });

    [TestMethod]
    public void AnEmptyText_GoesThroughAtOnce_AndDropsWhatWasWaiting() => InWindow(s_delay, bench =>
    {
        bench.Model.Query = "old";
        bench.Model.Received.Clear();

        bench.Type("a");
        bench.Type(string.Empty);

        CollectionAssert.AreEqual(new[] { string.Empty }, bench.Model.Received);

        Pump(s_delay * 3);

        CollectionAssert.AreEqual(new[] { string.Empty }, bench.Model.Received, "The text that was waiting never runs after the clear.");
    });

    [TestMethod]
    public void EscapeAndTheClearButton_ClearTheSearchAtOnce() => InWindow(s_never, bench =>
    {
        bench.Model.Query = "one";
        bench.Press(Key.Escape);
        Assert.AreEqual(string.Empty, bench.Model.Query);

        bench.Model.Query = "two";
        ElementKit.FindRequiredPart<Button>(bench.Box, "PART_ClearButton").RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        Assert.AreEqual(string.Empty, bench.Model.Query);
    });

    [TestMethod]
    public void Enter_PassesTheWaitingTextOn_BeforeItRunsTheCommand() => InWindow(s_never, bench =>
    {
        string? searched = null;

        bench.Box.SubmitCommand = new RelayCommand(() => searched = bench.Model.Query);
        bench.Type("needle");

        Assert.IsTrue(bench.Press(Key.Enter));
        Assert.AreEqual("needle", searched, "The command searches for the text that is in the box.");
    });

    [TestMethod]
    public void AValueOfTheViewModel_ShowsAtOnce_ReplacesAWaitingText_AndDoesNotComeBack() => InWindow(s_delay, bench =>
    {
        bench.Type("typed");
        bench.Model.Query = "set";
        bench.Model.Received.Clear();

        Assert.AreEqual("set", bench.Box.Text);

        Pump(s_delay * 3);

        Assert.AreEqual("set", bench.Model.Query);
        Assert.AreEqual(0, bench.Model.Received.Count);
        Assert.IsTrue(BindingOperations.IsDataBound(bench.Box, SearchBox.SearchTextProperty));
    });

    [TestMethod]
    public void TypingBackToTheSearchedText_SearchesNothing() => InWindow(s_delay, bench =>
    {
        bench.Model.Query = "ab";
        bench.Model.Received.Clear();
        bench.Type("abc");
        bench.Type("ab");

        Pump(s_delay * 3);

        Assert.AreEqual(0, bench.Model.Received.Count);
    });

    [TestMethod]
    public void ABoxThatIsTakenAway_SearchesNothing_UntilItIsBack() => InWindow(s_delay, bench =>
    {
        var panel = (Panel)bench.Box.Parent;

        bench.Type("needle");
        panel.Children.Remove(bench.Box);
        Pump(s_delay * 3);

        Assert.AreEqual(0, bench.Model.Received.Count);

        panel.Children.Add(bench.Box);
        WaitUntil(() => bench.Model.Received.Count > 0);

        CollectionAssert.AreEqual(new[] { "needle" }, bench.Model.Received);
    });

    [TestMethod]
    public void OnEnter_WaitsForEnter_AndClearsAtOnce() => InWindow(TimeSpan.Zero, bench =>
    {
        bench.Box.SearchMode = SearchBoxMode.OnEnter;
        bench.Type("needle");
        Pump(s_delay);

        Assert.AreEqual(0, bench.Model.Received.Count);

        Assert.IsFalse(bench.Press(Key.Enter), "Without a command or a list the key goes on to the window.");
        CollectionAssert.AreEqual(new[] { "needle" }, bench.Model.Received);

        bench.Press(Key.Escape);
        CollectionAssert.AreEqual(new[] { "needle", string.Empty }, bench.Model.Received);
    });

    [TestMethod]
    public void ADelayOfZero_SearchesWithEveryKey() => InWindow(TimeSpan.Zero, bench =>
    {
        bench.Type("n");
        bench.Type("ne");

        CollectionAssert.AreEqual(new[] { "n", "ne" }, bench.Model.Received);
    });

    [TestMethod]
    public void TheDefaults_AreAsYouTypeAfterTwoHundredMilliseconds_AndANegativeDelayIsRefused() => DarkUiTestHost.Run(() =>
    {
        var box = new SearchBox();

        Assert.AreEqual(SearchBoxMode.AsYouType, box.SearchMode);
        Assert.AreEqual(TimeSpan.FromMilliseconds(200.0), box.SearchDelay);
        Assert.ThrowsException<ArgumentException>(() => box.SearchDelay = TimeSpan.FromMilliseconds(-1.0));
    });

    [TestMethod]
    public void AChangeToOnEnter_KeepsTheWaitingTextForEnter_AndAChangeBackGoesOnWithIt() => InWindow(s_delay, bench =>
    {
        bench.Type("needle");
        bench.Box.SearchMode = SearchBoxMode.OnEnter;
        Pump(s_delay * 3);

        Assert.AreEqual(0, bench.Model.Received.Count);
        Assert.AreEqual("needle", bench.Box.Text);

        bench.Box.SearchMode = SearchBoxMode.AsYouType;

        Assert.AreEqual(0, bench.Model.Received.Count, "It waits for the delay again.");
        WaitUntil(() => bench.Model.Received.Count > 0);
        CollectionAssert.AreEqual(new[] { "needle" }, bench.Model.Received);
    });

    [TestMethod]
    public void AChangeOfTheDelay_HoldsForTheTextThatWaits() => InWindow(s_never, bench =>
    {
        bench.Type("needle");
        bench.Box.SearchDelay = TimeSpan.Zero;

        CollectionAssert.AreEqual(new[] { "needle" }, bench.Model.Received);
    });

    [TestMethod]
    public void EnterInABoxThatFilters_AppliesTheText_IsHandled_AndLeavesTheListAlone() => InWindow(s_never, bench =>
    {
        var submitted = false;

        bench.Box.FilteredList = bench.List;
        bench.Box.SubmitCommand = new RelayCommand(() => submitted = true);
        bench.Type("needle");

        Assert.IsTrue(bench.Press(Key.Enter), "The key does not go on to the default button of a dialog.");
        Assert.AreEqual("needle", bench.Model.Query);
        Assert.IsNull(bench.List.SelectedItem);
        Assert.IsTrue(bench.Box.IsKeyboardFocused);
        Assert.IsFalse(submitted);
    });

    [TestMethod]
    public void Down_AppliesTheText_AndSelectsTheFirstRowThatIsLeft() => InWindow(s_never, bench =>
    {
        bench.Box.FilteredList = bench.List;
        bench.List.SelectedItem = "alpha";
        bench.Type("bet");

        Assert.IsTrue(bench.Press(Key.Down));
        Assert.AreEqual("beta", bench.List.SelectedItem);
        AssertFocusIsOnRow(bench.List, "beta");
    });

    [TestMethod]
    public void Down_GoesToTheSelectedRow_WhenTheListShowsIt() => InWindow(s_never, bench =>
    {
        bench.Box.FilteredList = bench.List;
        bench.List.SelectedItem = "gamma";
        bench.Type("m");

        Assert.IsTrue(bench.Press(Key.Down));
        Assert.AreEqual("gamma", bench.List.SelectedItem);
        AssertFocusIsOnRow(bench.List, "gamma");
    });

    [TestMethod]
    public void Down_WithNothingFound_LeavesTheFocusInTheBox() => InWindow(s_never, bench =>
    {
        bench.Box.FilteredList = bench.List;
        bench.Type("nothing like it");

        Assert.IsTrue(bench.Press(Key.Down));
        Assert.IsNull(bench.List.SelectedItem);
        Assert.IsTrue(bench.Box.IsKeyboardFocused);
    });

    [TestMethod]
    public void Down_PassesOverARowThatCannotBeChosen() => InWindow(s_never, bench =>
    {
        var heading = new ListBoxItem { Content = "Heading", Focusable = false };
        var row = new ListBoxItem { Content = "Row" };
        var list = new ListBox { Items = { heading, row } };

        bench.Add(list);
        bench.Box.FilteredList = list;
        bench.Press(Key.Down);

        Assert.AreSame(row, list.SelectedItem);
        Assert.IsTrue(row.IsKeyboardFocused);
    });

    [TestMethod]
    public void Down_GoesToACellOfTheFirstRowOfAGrid() => InWindow(s_never, bench =>
    {
        var grid = new DataGrid { AutoGenerateColumns = false, IsReadOnly = true, ItemsSource = bench.Items };

        grid.Columns.Add(new DataGridTextColumn { Header = "Length", Binding = new Binding("Length") { Mode = BindingMode.OneWay }, Visibility = Visibility.Collapsed });
        grid.Columns.Add(new DataGridTextColumn { Header = "Text", Binding = new Binding { Mode = BindingMode.OneWay } });
        bench.Add(grid);
        bench.Box.FilteredList = grid;
        bench.Press(Key.Down);

        Assert.AreEqual("alpha", grid.SelectedItem);
        Assert.IsTrue(Keyboard.FocusedElement is DataGridCell { DataContext: "alpha" }, "The arrow keys go on from the row.");
    });

    [TestMethod]
    public void Down_GoesToTheFirstRowInTheOpenBranchesOfATree() => InWindow(s_never, bench =>
    {
        var match = new TreeViewItem { Header = "Match" };
        var tree = new TreeView { Items = { new TreeViewItem { Header = "Branch", IsExpanded = true, Items = { match } } } };

        bench.Add(tree);
        bench.Box.FilteredList = tree;
        bench.Press(Key.Down);

        Assert.AreSame(match, tree.SelectedItem);
        Assert.IsTrue(match.IsKeyboardFocused);
    });

    [TestMethod]
    public void Down_GoesToTheFirstControlOfAListOfControls() => InWindow(s_never, bench =>
    {
        var first = new CheckBox { Content = "First" };
        var list = new ItemsControl { Focusable = false, Items = { first, new CheckBox { Content = "Second" } } };

        bench.Add(list);
        bench.Box.FilteredList = list;

        Assert.IsTrue(bench.Press(Key.Down));
        Assert.IsTrue(first.IsKeyboardFocused);
    });

    [TestMethod]
    [DataRow("list")]
    [DataRow("grid")]
    public void TabIntoTheList_SelectsNoRow(string kind) => InWindow(s_never, bench =>
    {
        Selector list = bench.List;

        if (kind == "grid")
        {
            var grid = new DataGrid { AutoGenerateColumns = false, IsReadOnly = true, ItemsSource = bench.Items };

            grid.Columns.Add(new DataGridTextColumn { Header = "Text", Binding = new Binding { Mode = BindingMode.OneWay } });
            ((Panel)bench.List.Parent).Children.Remove(bench.List);
            bench.Add(grid);
            list = grid;
        }

        bench.Box.FilteredList = list;

        Assert.IsTrue(bench.Box.MoveFocus(new TraversalRequest(FocusNavigationDirection.Next)));
        Assert.IsTrue(list.IsKeyboardFocusWithin);
        Assert.IsNull(list.SelectedItem);
    });

    private static void AssertFocusIsOnRow(ListBox list, object item)
        => Assert.IsTrue(((ListBoxItem)list.ItemContainerGenerator.ContainerFromItem(item)).IsKeyboardFocused, "The arrow keys go on from the row.");

    private static void InWindow(TimeSpan delay, Action<Bench> body) => DarkUiTestHost.Run(() =>
    {
        var bench = new Bench(delay);

        try
        {
            body(bench);
        }
        finally
        {
            bench.Window.Close();
        }
    });

    private static void WaitUntil(Func<bool> isDone)
    {
        long start = Stopwatch.GetTimestamp();

        while (!isDone())
        {
            Assert.IsTrue(Stopwatch.GetElapsedTime(start) < TimeSpan.FromSeconds(10.0), "The text was not passed on.");
            Pump(TimeSpan.FromMilliseconds(10.0));
        }
    }

    private static void Pump(TimeSpan time)
    {
        var frame = new DispatcherFrame();
        var timer = new DispatcherTimer(time, DispatcherPriority.Background, (_, _) => frame.Continue = false, Dispatcher.CurrentDispatcher);

        Dispatcher.PushFrame(frame);
        timer.Stop();
    }

    // A search box over a list of three words, which its text filters.
    private sealed class Bench
    {
        private readonly StackPanel _panel = new();

        public Bench(TimeSpan delay)
        {
            Box = new SearchBox { SearchDelay = delay, DataContext = Model };
            Box.SetBinding(SearchBox.SearchTextProperty, new Binding(nameof(QueryModel.Query)));
            List = new ListBox { ItemsSource = Items };

            ICollectionView shown = CollectionViewSource.GetDefaultView(Items);

            shown.Filter = item => ((string)item).Contains(Model.Query, StringComparison.Ordinal);
            Model.PropertyChanged += (_, _) => shown.Refresh();

            _panel.Children.Add(Box);
            _panel.Children.Add(List);

            Window = new Window { Content = _panel, Width = 240, Height = 300, Left = -10000, Top = -10000, ShowInTaskbar = false };
            Window.Show();
            Window.Activate();
            Window.UpdateLayout();
            Keyboard.Focus(Box);
            ElementKit.Settle();
            Model.Received.Clear();
        }

        public QueryModel Model { get; } = new();

        public ObservableCollection<string> Items { get; } = ["alpha", "beta", "gamma"];

        public SearchBox Box { get; }

        public ListBox List { get; }

        public Window Window { get; }

        public void Add(UIElement element)
        {
            _panel.Children.Add(element);
            Window.UpdateLayout();
        }

        // The text that a person types is a current value, which is what the text box does with the keys.
        public void Type(string text)
            => Box.SetCurrentValue(TextBox.TextProperty, text);

        public bool Press(Key key)
            => SyntheticKeyEvents.Press(Box, key);
    }

    private sealed class QueryModel : INotifyPropertyChanged
    {
        private string _query = string.Empty;

        public event PropertyChangedEventHandler? PropertyChanged;

        public List<string> Received { get; } = [];

        public string Query
        {
            get => _query;
            set
            {
                _query = value;
                Received.Add(value);
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Query)));
            }
        }
    }

    private sealed class RelayCommand(Action execute) : ICommand
    {
        public event EventHandler? CanExecuteChanged
        {
            add { }
            remove { }
        }

        public bool CanExecute(object? parameter)
            => true;

        public void Execute(object? parameter)
            => execute();
    }
}
