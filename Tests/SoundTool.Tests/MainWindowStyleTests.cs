using DarkUI.WPF;
using DarkUI.WPF.CustomControls;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Nickelony.Toolkit.KeyBindings;
using Nickelony.Toolkit.Undo;
using SoundTool.Settings;
using SoundTool.ViewModels;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Threading;
using TestSupport;
using TombLib.LevelData;
using TombLib.Workbench.Keys;
using TombLib.Workbench.Wpf.Commands;

namespace SoundTool.Tests;

/// <summary>Checks that the main window uses the DarkUI search box and the status severity instead of a plain text box and a color of its own.</summary>
[TestClass]
[DoNotParallelize]
public class MainWindowStyleTests
{
    [TestMethod]
    public void SamplesThatWereNotFoundAreRowsWithTheErrorSeverity()
    {
        StaUiThread.Run(() =>
        {
            using var host = new SoundToolTestHost();
            var window = host.Provider.GetRequiredService<MainWindow>();
            var samples = FindDescendants<DataGrid>(window).Single(grid => grid.RowStyle is not null);
            var row = new DataGridRow { Style = samples.RowStyle, DataContext = new SampleViewModel("missing.wav") { ResolvedPath = "[not found]" } };

            row.ApplyTemplate();
            row.Measure(new Size(200.0, 30.0));
            Flush();

            Assert.AreEqual(StatusSeverity.Error, Status.GetSeverity(row));

            row.DataContext = new SampleViewModel("found.wav") { ResolvedPath = "C:\found.wav" };

            Flush();

            Assert.AreEqual(StatusSeverity.None, Status.GetSeverity(row));
        });
    }

    [TestMethod]
    public void ADoubleClickPlaysTheSoundOnARowOnly()
    {
        StaUiThread.Run(() =>
        {
            using var host = new SoundToolTestHost();
            var window = host.Provider.GetRequiredService<MainWindow>();
            var list = (DataGrid)window.FindName("SoundList");
            var sound = host.ViewModel.CreateSound(1, "ONE");

            sound.Samples.Add(new SampleViewModel("one.wav"));
            host.ViewModel.SetReferenceLevel(new Level());
            Flush();

            DoubleClick(list, list);
            Flush();

            Assert.AreEqual(0, host.Player.Plays, "Outside the rows, as on a column header or the scroll bar, nothing plays.");

            DoubleClick(list, new DataGridRow());
            Flush();

            Assert.AreEqual(1, host.Player.Plays);
        });
    }

    [TestMethod]
    public void AfterADelete_TheSoundThatFollowsInTheShownOrderIsSelected()
    {
        StaUiThread.Run(() =>
        {
            using var host = new SoundToolTestHost();
            var window = host.Provider.GetRequiredService<MainWindow>();
            var list = (DataGrid)window.FindName("SoundList");
            var sounds = new[] { "B", "C", "A" }.Select((name, id) => host.ViewModel.CreateSound(id, name)).ToArray();

            // As a click on the header of the names sorts the list: A, B, C. By the ids, A would follow C.
            list.Items.SortDescriptions.Clear();
            list.Items.SortDescriptions.Add(new SortDescription(nameof(SoundInfoViewModel.Name), ListSortDirection.Ascending));
            Flush();

            host.ViewModel.SelectedSound = sounds[2];
            host.ViewModel.RemoveSounds([sounds[2].Id]);

            Assert.AreSame(sounds[0], host.ViewModel.SelectedSound);
        });
    }

    [TestMethod]
    [DataRow("find next")]
    [DataRow("save")]
    [DataRow("another window")]
    public void ANumberThatIsStillTyped_StaysWithItsSound(string way)
    {
        StaUiThread.Run(() =>
        {
            using var host = new SoundToolTestHost();
            var window = host.Provider.GetRequiredService<MainWindow>();
            var first = host.ViewModel.CreateSound(1, "ONE");
            var second = host.ViewModel.CreateSound(2, "TWO");
            var other = new Window { Content = new TextBox(), Width = 100.0, Height = 100.0, ShowInTaskbar = false };

            first.Volume = second.Volume = 10;
            host.ViewModel.SelectedSound = first;
            window.Show();
            window.Activate();
            Flush();

            try
            {
                var box = FindDescendants<NumericUpDown>(window).Single(box => box.GetBindingExpression(NumericUpDown.ValueProperty)?.ParentBinding.Path.Path == nameof(SoundInfoViewModel.Volume));
                Keyboard.Focus(box.TextBox);
                box.TextBox!.Text = "50";

                if (way == "find next")
                {
                    host.ViewModel.SearchText = "TWO";
                    host.ViewModel.FindNext();
                    Assert.AreSame(second, host.ViewModel.SelectedSound);
                }
                else if (way == "save")
                {
                    host.ViewModel.SaveAs();
                }
                else
                {
                    other.Show();
                    other.Activate();
                    Keyboard.Focus((TextBox)other.Content);
                }

                Assert.AreEqual(50, first.Volume);
                Assert.AreEqual(10, second.Volume);
            }
            finally
            {
                other.Close();
                host.ViewModel.CommitInput = null;
                window.Close();
            }
        });
    }

    // The event that WPF raises for a double-click: the element under the pointer is its original source.
    private static void DoubleClick(Control control, object source)
        => control.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = Control.MouseDoubleClickEvent, Source = source });

    [TestMethod]
    public void EveryMenuItemAndButtonWithACommandRunsItThroughTheCommandHost()
    {
        StaUiThread.Run(() =>
        {
            using var host = new SoundToolTestHost();
            var window = host.Provider.GetRequiredService<MainWindow>();

            Flush();

            var menuCommands = FindDescendants<MenuItem>(window).Where(item => item.Command is not null).Select(item => item.Command).ToArray();
            var buttonCommands = FindDescendants<Button>(window).Where(button => button.Command is not null).Select(button => button.Command).ToArray();

            // The agent items belong to the models that every tool of the suite shares: Copy agent setup of the switch and Stop of the status indicator.
            ICommand[] sharedAgentCommands = [window.AgentSwitch.CopySetupCommand, window.AgentStatus.StopCommand];

            Assert.IsTrue(menuCommands.Length >= 17, "The menus have their commands.");
            Assert.IsTrue(buttonCommands.Length >= 8, "The buttons have their commands.");
            CollectionAssert.Contains(menuCommands, window.AgentSwitch.CopySetupCommand, "The Tools menu copies the agent setup.");
            Assert.IsTrue(menuCommands.Concat(buttonCommands).Except(sharedAgentCommands).All(command => command is HostCommand), "No menu item or button has a command of its own.");
        });
    }

    [TestMethod]
    public void TheStatusOfAnAgentFitsTheStatusBar()
    {
        StaUiThread.Run(() =>
        {
            using var host = new SoundToolTestHost();
            var window = host.Provider.GetRequiredService<MainWindow>();
            var content = (FrameworkElement)window.Content;

            AgentStatusChecks.FitTheBar(content, LogicalTreeHelper.GetChildren(content).OfType<StatusBar>().Single(), 800.0, window.AgentStatus);
        });
    }

    [TestMethod]
    public void TheMenuShowsTheShortcutThatIsInForce()
    {
        StaUiThread.Run(() =>
        {
            using var host = new SoundToolTestHost();
            var window = host.Provider.GetRequiredService<MainWindow>();
            var keys = Task.Run(() => host.Provider.GetRequiredService<WorkbenchKeyBindingsFactory>().GetAsync()).GetAwaiter().GetResult();
            var save = FindDescendants<MenuItem>(window).Single(item => ReferenceEquals(item.Command, window.Commands["file.save"]));

            Flush();

            Assert.AreEqual(string.Empty, save.InputGestureText, "The keys are not attached yet.");

            window.Shortcuts.Attach(keys);
            Flush();

            Assert.AreEqual("Ctrl+S", save.InputGestureText);

            Assert.AreEqual(KeyBindingOutcome.Succeeded, keys.ApplyAsync("file.save", [new KeyChord(new KeyStroke(KeyCode.F9, KeyModifiers.None))], KeyBindingConflictPolicy.Reject).GetAwaiter().GetResult());
            Flush();

            Assert.AreEqual("F9", save.InputGestureText, "A rebinding shows in the menu at once.");
        });
    }

    [TestMethod]
    public void TheWindowTakesItsPlaceFromTheSettings()
    {
        StaUiThread.Run(() =>
        {
            using var host = new SoundToolTestHost(new SoundToolSettings { Window = new SoundToolWindowPlacement(Width: 900, Height: 650) });
            var window = host.Provider.GetRequiredService<MainWindow>();

            Assert.AreEqual(900.0, window.Width);
            Assert.AreEqual(650.0, window.Height);
            Assert.AreEqual(WindowState.Normal, window.WindowState);
        });
    }

    [TestMethod]
    [DataRow(-20000, -300)]
    [DataRow(30000, 200)]
    public void APlaceOnAMonitorThatIsGone_ComesBackOnTheScreen(int left, int top)
    {
        StaUiThread.Run(() =>
        {
            using var host = new SoundToolTestHost(new SoundToolSettings { Window = new SoundToolWindowPlacement(left, top, 900, 650) });
            var window = host.Provider.GetRequiredService<MainWindow>();

            window.Show();

            var desktop = new Rect(SystemParameters.VirtualScreenLeft, SystemParameters.VirtualScreenTop, SystemParameters.VirtualScreenWidth, SystemParameters.VirtualScreenHeight);

            Assert.IsTrue(desktop.Contains(new Point(window.Left + 100, window.Top + 10)), $"The title bar is at {window.Left}, {window.Top}.");
            window.Close();
        });
    }

    [TestMethod]
    public void TheWindowKeepsItsPlaceWhenItCloses()
    {
        StaUiThread.Run(() =>
        {
            using var host = new SoundToolTestHost(new SoundToolSettings { Window = new SoundToolWindowPlacement(40, 30, 900, 650) });
            var settings = host.Provider.GetRequiredService<ISoundToolSettingsStore>();
            var window = host.Provider.GetRequiredService<MainWindow>();

            window.Show();
            Assert.AreEqual(new Point(40, 30), new Point(window.Left, window.Top));

            window.Left = 60;
            window.Width = 880;
            window.Close();

            Assert.AreEqual(new SoundToolWindowPlacement(60, 30, 880, 650), settings.Current.Window);
        });
    }

    [TestMethod]
    [DataRow(WindowState.Minimized)]
    [DataRow(WindowState.Normal)]
    public void AChangeWhoseWriteFailedIsWrittenWhenTheWindowCloses(WindowState state)
    {
        string folder = Directory.CreateTempSubdirectory("soundtool-close-").FullName;
        string file = Path.Combine(folder, "SoundToolSettings.json");

        try
        {
            StaUiThread.Run(() =>
            {
                var store = SoundToolSettingsStore.Open(file, static () => new SoundToolSettings());

                using var host = new SoundToolTestHost(store: store);
                var window = host.Provider.GetRequiredService<MainWindow>();

                window.Show();

                using (new FileStream(file, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                    store.Update(static settings => settings with { LastCatalogPath = "locked out" });

                Assert.IsTrue(store.HasUnwrittenChanges, "The file was locked.");

                window.WindowState = state;
                window.Close();
            });

            Assert.AreEqual("locked out", SoundToolSettingsStore.Open(file, static () => new SoundToolSettings()).Current.LastCatalogPath);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [TestMethod]
    public void AMoveOfTheKeyboardFocusEndsTheRunOfTypingEdits()
    {
        StaUiThread.Run(() =>
        {
            using var host = new SoundToolTestHost();
            var window = host.Provider.GetRequiredService<MainWindow>();
            var history = host.Provider.GetRequiredService<UndoHistory>();
            var sound = host.ViewModel.CreateSound(1);

            history.Clear();

            sound.Name = "A";
            sound.Name = "AB";

            Assert.AreEqual(1, history.UndoDescriptions.Count, "The keys of one name are one step.");

            // The event that WPF raises when the focus moves from one control to another, raised on the window without showing it.
            window.RaiseEvent(new KeyboardFocusChangedEventArgs(Keyboard.PrimaryDevice, 0, new TextBox(), new Button()) { RoutedEvent = Keyboard.PreviewGotKeyboardFocusEvent });

            sound.Name = "ABC";

            Assert.AreEqual(2, history.UndoDescriptions.Count, "After the focus moved the typing is a step of its own.");
        });
    }

    private static void Flush()
        => Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);

    private static IEnumerable<T> FindDescendants<T>(DependencyObject root)
        where T : DependencyObject
    {
        foreach (var child in LogicalTreeHelper.GetChildren(root).OfType<DependencyObject>())
        {
            if (child is T match)
                yield return match;

            foreach (var descendant in FindDescendants<T>(child))
                yield return descendant;
        }
    }
}
