#nullable enable

using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using SoundTool.ExtensionHosting;
using SoundTool.Extensions;
using SoundTool.Settings;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Threading;
using TestSupport;
using TombLib.Extensions;
using TombLib.Extensions.Hosting;
using TombLib.Extensions.Wpf;
using TombLib.Utils;
using TombLib.Workbench.Wpf.Extensions;
using TombLib.Workbench.Wpf.Extensions.Panels;

namespace SoundTool.Tests;

/// <summary>
/// The panels and windows of extensions beside the main window of SoundTool, and what happens when their content fails.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class SoundToolPanelTests
{
    [TestMethod]
    [Timeout(120000)]
    public void APanel_IsAWindowOfItsOwn_WhoseContentIsMadeOnce_AndWhichIsOpenAgainAtTheNextStart() => StaUiThread.Run(static () =>
    {
        using var folder = new ExtensionFolder();
        SoundToolSettings settings;

        using (var program = new PanelProgram(folder))
        {
            Assert.AreEqual("My__Notes, Tips, Broken", string.Join(", ", program.Menu.Items.OfType<MenuItem>().TakeLast(3).Select(static item => item.Header)));
            Assert.AreEqual(0, program.Shown.Count, "Nothing is made before the user wants to see it.");

            program.WaitForWindow("Tips").Close();
            program.Run("My__Notes");

            Window window = program.WaitForWindow("My_Notes");

            Assert.AreEqual(program.Window, window.Owner);
            Assert.IsTrue(program.Notes.IsShown);
            Assert.AreEqual("made", program.TakeShown());

            window.Close();
            WaitUntil(() => !program.Notes.IsShown);
            Assert.AreEqual("0", program.Host.Settings.Current.ExtensionWindows[program.Notes.Id + "/shown"]);

            program.Run("ShowPanel");
            WaitUntil(() => program.Shown.Count > 0);
            Assert.AreEqual("Done True", program.TakeShown(), "The content is the one from before.");

            program.Run("My__Notes");
            WaitUntil(() => !program.Notes.IsShown);
            program.Run("HidePanel");
            WaitUntil(() => program.Shown.Count > 0);
            Assert.AreEqual("Unchanged False", program.TakeShown());

            program.Run("My__Notes");
            program.WaitForWindow("My_Notes");
            program.Close();
            Assert.AreEqual("ending, cancelled, disposed", program.TakeShown(), "The panel has its content until the extension has heard of the end.");
            settings = program.Host.Settings.Current;
        }

        Assert.AreEqual("1", settings.ExtensionWindows["ext:test.Panels/notes/shown"]);
        Assert.AreEqual(5, settings.ExtensionWindows["ext:test.Panels/notes"].Split(' ').Length);

        using var next = new PanelProgram(folder, settings);

        next.WaitForWindow("My_Notes");
        Assert.IsTrue(next.Notes.IsShown);
        Assert.IsNull(next.FindWindow("Tips"), "It opens by itself only once.");
    });

    [TestMethod]
    [Timeout(120000)]
    [DataRow("throw", "In a click.", true)]
    [DataRow("later", "After an await.", true)]
    [DataRow("misuse", "The extension has no panel with the name \"absent\". (Parameter 'name')", true)]
    [DataRow("measure", "In Measure.", false)]
    [DataRow("render", "In OnRender.", false)]
    public void AFaultOfTheContent_IsToldOnce_AndTheProgramAndTheOtherExtensionGoOn(string fault, string message, bool staysAfterOne) => StaUiThread.Run(() =>
    {
        using var folder = new ExtensionFolder();
        using var program = new PanelProgram(folder, other: "Other");
        ExtensionPanelEntry other = program.Panels.Find("ext:test.Other/notes")!;

        program.Surface.Show(program.Notes);
        program.Surface.Show(other);
        WaitUntil(() => program.Shown.Count == 2);
        program.TakeShown();

        if (staysAfterOne)
        {
            program.Fail(fault);
            WaitUntil(() => program.Shown.Count > 0);
            Assert.AreEqual($"The extension Panels failed: {message}", program.TakeShown());
            Assert.IsInstanceOfType(program.Notes.Content.Child, typeof(Canvas), "The content stays after one fault.");

            program.Fail(fault);
            program.Fail(fault);
        }
        else
        {
            program.Fail(fault);
        }

        WaitUntil(() => program.Notes.Content.Child is StackPanel);
        Assert.AreEqual(staysAfterOne ? "cancelled, disposed" : $"The extension Panels failed: {message}, cancelled, disposed", program.TakeShown(), "Only the first fault is told.");
        Assert.IsInstanceOfType(other.Content.Child, typeof(Canvas));
        Assert.AreEqual(0, program.Unhandled.Count);

        var note = (StackPanel)program.Notes.Content.Child;

        Assert.AreEqual("Panels could not show this.", ((TextBlock)note.Children[0]).Text);
        ((Button)note.Children[1]).RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        Assert.IsInstanceOfType(program.Notes.Content.Child, typeof(Canvas));
        Assert.AreEqual("made", program.TakeShown());
    });

    [TestMethod]
    [Timeout(120000)]
    public void AContentThatThrowsWhenItIsHidden_HasOneFaultEachTime() => StaUiThread.Run(static () =>
    {
        using var folder = new ExtensionFolder();
        using var program = new PanelProgram(folder);

        program.Surface.Show(program.Notes);
        program.TakeShown();

        var content = (Canvas)program.Notes.Content.Child;

        content.Tag = "hide";
        program.Surface.Hide(program.Notes);
        Assert.AreEqual("The extension Panels failed: In IsVisibleChanged.", program.TakeShown());
        program.Surface.Show(program.Notes);
        program.Surface.Hide(program.Notes);
        program.Surface.Show(program.Notes);
        Assert.AreSame(content, program.Notes.Content.Child, "Two faults do not take it out.");

        program.Surface.Hide(program.Notes);
        Assert.IsInstanceOfType(program.Notes.Content.Child, typeof(StackPanel), "The third one does.");
        Assert.AreEqual("cancelled, disposed", program.TakeShown());
        Assert.AreEqual(0, program.Unhandled.Count);
    });

    [TestMethod]
    [Timeout(120000)]
    public void PanelsAreShownAndHiddenInTheOrderOfTheCalls_AndACancelInTimeKeepsThemAsTheyAre() => StaUiThread.Run(static () =>
    {
        using var folder = new ExtensionFolder();
        using var program = new PanelProgram(folder);
        IExtensionPanels panels = program.Panels.For(program.Notes.Extension);

        Task<ShowOutcome>[] calls = [panels.ShowAsync("notes"), panels.HideAsync("notes"), panels.HideAsync("notes"), panels.ShowAsync("notes")];
        Assert.IsFalse(program.Notes.IsShown, "Nothing happens in the turn of the caller.");
        StaUiThread.Wait(Task.WhenAll(calls), TimeSpan.FromSeconds(30));
        Assert.AreEqual("Done, Done, Unchanged, Done", string.Join(", ", calls.Select(static call => call.Result.Kind)));
        Assert.IsTrue(program.Notes.IsShown);

        using var cancellation = new CancellationTokenSource();
        Task<ShowOutcome> cancelled = panels.HideAsync("notes", cancellation.Token);
        cancellation.Cancel();
        Assert.ThrowsException<TaskCanceledException>(() => StaUiThread.Wait(cancelled, TimeSpan.FromSeconds(30)));
        StaUiThread.Wait(panels.ShowAsync("notes"), TimeSpan.FromSeconds(30));
        Assert.IsTrue(program.Notes.IsShown);

        // It asks in the middle of being hidden.
        var content = (Canvas)program.Notes.Content.Child;
        Task<ShowOutcome>? asked = null;

        content.IsVisibleChanged += (_, _) => asked ??= panels.ShowAsync("notes");
        StaUiThread.Wait(panels.HideAsync("notes"), TimeSpan.FromSeconds(30));
        StaUiThread.Wait(asked!, TimeSpan.FromSeconds(30));
        Assert.AreEqual(OutcomeKind.Done, asked!.Result.Kind);
        Assert.IsTrue(content.IsVisible);
        Assert.AreSame(content, program.Notes.Content.Child);
        Assert.AreEqual(0, program.Unhandled.Count);
    });

    [TestMethod]
    [Timeout(120000)]
    public void AContentThatCannotBeMadeOrEnded_IsNoFaultOfTheProgram() => StaUiThread.Run(static () =>
    {
        using var folder = new ExtensionFolder();
        using var program = new PanelProgram(folder);

        program.Run("Broken");
        WaitUntil(() => program.Shown.Count > 0);
        Assert.AreEqual("The extension Panels failed: No content.", program.TakeShown());
        Assert.IsInstanceOfType(program.Panels.Find("ext:test.Panels/broken")!.Content.Child, typeof(StackPanel));

        program.Run("BrokenWindow");
        WaitUntil(() => program.Shown.Count > 0);
        Assert.AreEqual("Refused Failed", program.TakeShown());

        program.Surface.Show(program.Notes);
        WaitUntil(() => program.Shown.Count > 0);
        ((Canvas)program.Notes.Content.Child).Tag = "dispose";
        program.Close();
        Assert.AreEqual("made, ending, cancelled, disposed", program.TakeShown());
        Assert.AreEqual(0, program.Unhandled.Count);
    });

    [TestMethod]
    [Timeout(120000)]
    public void AFaultOfTheProgram_StaysOne_AlsoWhenAnExtensionCalled() => StaUiThread.Run(static () =>
    {
        using var folder = new ExtensionFolder();
        using var program = new PanelProgram(folder);

        Dispatcher.CurrentDispatcher.BeginInvoke(static () => throw new InvalidOperationException("Of the program."));
        WaitUntil(() => program.Unhandled.Count == 1);

        program.Surface.Show(program.Notes);
        WaitUntil(() => program.Shown.Count > 0);

        // The mistakes of the program: one that it throws itself, and one out of the depth of .NET.
        program.Fail(new Action(static () => throw new NotSupportedException("Called by an extension.")));
        WaitUntil(() => program.Unhandled.Count == 2);
        program.Fail(new Action(static () => _ = Array.Empty<string>().First()));
        WaitUntil(() => program.Unhandled.Count == 3);

        Assert.AreEqual("made", program.TakeShown());
        Assert.IsInstanceOfType(program.Notes.Content.Child, typeof(Canvas));
    });

    [TestMethod]
    [Timeout(120000)]
    public void AWindow_OpensOnce_AsksBeforeItCloses_AndClosesWithTheProgramWithoutAsking() => StaUiThread.Run(static () =>
    {
        using var folder = new ExtensionFolder();
        using var program = new PanelProgram(folder);

        program.Run("Window");
        Window window = program.WaitForWindow("My window");
        Assert.AreEqual("Done ", program.TakeShown());

        program.Run("Window");
        WaitUntil(() => program.Shown.Count > 0);
        Assert.AreEqual("Unchanged ", program.TakeShown());

        window.Close();
        Assert.IsTrue(window.IsVisible);
        Assert.AreEqual("may close: False", program.TakeShown());

        Click(window, "free");
        window.Close();
        WaitUntil(() => program.Shown.Count == 2);
        Assert.AreEqual("may close: True, window ended", program.TakeShown());

        // Now a panel is in front, and the window still belongs to the main window.
        program.WaitForWindow("Tips").Activate();
        program.Run("Window");
        Assert.AreEqual(program.Window, program.WaitForWindow("My window").Owner);
        program.TakeShown();
        program.Close();
        Assert.AreEqual("ending, window ended", string.Join(", ", program.TakeShown().Split(", ").Order()));
    });

    [TestMethod]
    [Timeout(120000)]
    public void ADialog_TellsHowItEnded_AndTheExtensionCanAskOverIt() => StaUiThread.Run(static () =>
    {
        using var folder = new ExtensionFolder();
        using var program = new PanelProgram(folder);
        string during = string.Empty;

        WhenOpen(program, window =>
        {
            Click(window, "ask");
            WaitUntil(() => program.Shown.Count > 0);
            program.Run("Window");
            WaitUntil(() => program.Shown.Count == 2);
            during = program.TakeShown();
            Click(window, "accept");
        });
        program.Run("Dialog");
        WaitUntil(() => program.Shown.Count == 2);
        Assert.AreEqual("asked Done, Refused Busy", during);
        Assert.AreEqual("window ended, Done ", program.TakeShown());

        WhenOpen(program, static window =>
        {
            Click(window, "free");
            window.Close();
        });
        program.Run("Dialog");
        WaitUntil(() => program.Shown.Count == 3);
        Assert.AreEqual("may close: True, window ended, Refused Declined", program.TakeShown());

        program.Run("Cancelled");
        WaitUntil(() => program.Shown.Count == 2);
        Assert.AreEqual("window ended, cancelled", program.TakeShown());
    });

    [TestMethod]
    [Timeout(120000)]
    public void NothingOpens_WhileTheProgramStarts_AndAPanelCannotComeLate() => StaUiThread.Run(static () =>
    {
        using var folder = new ExtensionFolder();
        using var program = new PanelProgram(folder, isReady: false);

        foreach (string command in new[] { "ShowPanel", "Window", "Dialog" })
        {
            program.Run(command);
            WaitUntil(() => program.Shown.Count > 0);
        }

        Assert.AreEqual("Refused False, Refused Busy, Refused Busy", program.TakeShown());
        program.Run("Early");
        WaitUntil(() => program.Host.Messages.Errors.Count > 0);
        StringAssert.Contains(program.Host.Messages.Errors[0], "The extension has started.");
    });

    [TestMethod]
    [Timeout(120000)]
    public void AWrongBinding_IsAFaultOfTheExtensionWhoseContentItIsIn_AndOtherwiseOfTheProgram() => StaUiThread.Run(static () =>
    {
        using var folder = new ExtensionFolder();
        using var program = new PanelProgram(folder);

        program.Surface.Show(program.Notes);
        WaitUntil(() => program.Shown.Count > 0);
        program.TakeShown();

        // WPF makes the row later, when no code of the extension is on the stack.
        ((Canvas)program.Notes.Content.Child).Children.Add(MakeWrongList());
        WaitUntil(() => program.Notes.Content.Child is StackPanel);
        StringAssert.StartsWith(program.TakeShown(), "The extension Panels failed: ");
        Assert.AreEqual(0, program.Unhandled.Count);

        var own = new Window { Owner = program.Window, Left = -10000, Top = 0, Width = 200, Height = 200, ShowInTaskbar = false, ShowActivated = false };

        own.Show();
        own.Content = MakeWrongList();
        WaitUntil(() =>
        {
            // WPF tries again until the list is gone.
            if (program.Unhandled.Count > 0)
                own.Content = null;

            return own.Content is null;
        });
        own.Close();
        Assert.AreEqual(0, program.Shown.Count, string.Join(", ", program.Shown));

        // The row binds a text box to a property that cannot be set.
        static ListBox MakeWrongList() => new()
        {
            Width = 100,
            Height = 100,
            ItemsSource = new[] { new Version(1, 2) },
            ItemTemplate = (DataTemplate)XamlReader.Parse("<DataTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'><TextBox Text='{Binding Major}' /></DataTemplate>")
        };
    });

    [TestMethod]
    [Timeout(120000)]
    public void AnElementThatIsInAPanel_IsRefusedForAWindow_AndStaysInThePanel() => StaUiThread.Run(static () =>
    {
        using var folder = new ExtensionFolder();
        using var program = new PanelProgram(folder);
        ExtensionContent tips = program.Panels.Find("ext:test.Panels/tips")!.Content;

        program.WaitForWindow("Tips");
        Assert.IsInstanceOfType(tips.Child, typeof(TextBlock));
        program.Run("SharedWindow");
        WaitUntil(() => program.Shown.Count == 2);
        Assert.AreEqual("The extension Panels failed: The content is in another panel or window already. Each of them needs an element of its own., Refused Failed", program.TakeShown());
        Assert.IsInstanceOfType(tips.Child, typeof(TextBlock));
        Assert.IsTrue(tips.Child.IsVisible);

        // While the panel is hidden the window can have it, and then it is the panel that cannot.
        program.WaitForWindow("Tips").Close();
        program.Run("SharedWindow");
        WaitUntil(() => program.Shown.Count > 0);
        Assert.AreEqual("Done ", program.TakeShown());
        program.Surface.Show(program.Panels.Find("ext:test.Panels/tips")!);
        program.WaitForWindow("Tips");
        WaitUntil(() => tips.Child is StackPanel);
        Assert.IsInstanceOfType(((ExtensionContent)((ContentControl)FindView(program.WaitForWindow("Tip"))).Content).Child, typeof(TextBlock));

        Assert.AreEqual(0, program.Unhandled.Count);
    });

    [TestMethod]
    [Timeout(120000)]
    public void ContentFromXaml_CanNameTheTypesOfItsExtension() => StaUiThread.Run(static () =>
    {
        using var folder = new ExtensionFolder();
        using var program = new PanelProgram(folder);

        program.Run("XamlWindow");

        Window window = program.WaitForWindow("From XAML");
        var content = (StackPanel)((ExtensionContent)((ContentControl)FindView(window)).Content).Child;

        Assert.AreEqual("Done ", program.TakeShown());
        Assert.AreEqual("Own.Meter", content.Children[0].GetType().FullName);
        Assert.AreEqual("5", ((TextBlock)content.Children[1]).Text);
        Assert.AreEqual(Application.Current.TryFindResource(ProgramResources.Text), ((TextBlock)content.Children[1]).Foreground);
        Assert.AreEqual(0, program.Unhandled.Count);
    });

    [TestMethod]
    [Timeout(120000)]
    public void APanelThatIsHiddenAndShownAtOnce_IsShown() => StaUiThread.Run(static () =>
    {
        using var folder = new ExtensionFolder();
        using var program = new PanelProgram(folder);

        program.Surface.Show(program.Notes);
        Window first = program.WaitForWindow("My_Notes");
        UIElement content = program.Notes.Content.Child;
        var heard = new List<bool>();

        content.IsVisibleChanged += (_, _) => heard.Add(content.IsVisible);

        program.Surface.Hide(program.Notes);
        Assert.IsFalse(program.Notes.IsShown);
        Assert.IsFalse(content.IsVisible);
        program.Surface.Show(program.Notes);
        CheckIsShown();

        // The user closes it.
        program.FindWindow("My_Notes")!.Close();
        program.Surface.Show(program.Notes);
        CheckIsShown();

        Assert.AreEqual("False, True, False, True", string.Join(", ", heard), "The content hears each time that it is hidden and shown.");

        void CheckIsShown()
        {
            // What the window that closed still has to say comes now.
            Dispatcher.CurrentDispatcher.Invoke(static () => { }, DispatcherPriority.ApplicationIdle);
            Assert.IsTrue(program.Notes.IsShown);
            Assert.AreNotEqual(first, program.FindWindow("My_Notes"));
            Assert.IsTrue(program.Notes.Content.Child.IsVisible);
            Assert.AreEqual("1", program.Host.Settings.Current.ExtensionWindows[program.Notes.Id + "/shown"]);
        }
    });

    private static void Click(Window window, string name)
        => ((StackPanel)((ExtensionContent)((ContentControl)FindView(window)).Content).Child).Children.OfType<Button>().Single(button => button.Name == name).RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));

    private static ExtensionWindowView FindView(DependencyObject parent)
    {
        for (int i = 0; i < System.Windows.Media.VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            DependencyObject child = System.Windows.Media.VisualTreeHelper.GetChild(parent, i);

            if ((child as ExtensionWindowView ?? FindView(child)) is { } view)
                return view;
        }

        return null!;
    }

    // The dialog runs a message loop of its own inside the command.
    private static void WhenOpen(PanelProgram program, Action<Window> action)
        => Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, () =>
        {
            if (program.FindWindow("My window") is { } window)
                action(window);
            else
                WhenOpen(program, action);
        });

    private static void WaitUntil(Func<bool> condition, [CallerArgumentExpression(nameof(condition))] string text = "")
    {
        var watch = Stopwatch.StartNew();

        while (!condition())
        {
            Assert.IsTrue(watch.Elapsed < TimeSpan.FromSeconds(60), "Waited in vain for " + text);
            Dispatcher.CurrentDispatcher.Invoke(static () => { }, DispatcherPriority.ApplicationIdle);
            Thread.Sleep(5);
        }
    }

    // The faults of a test follow each other quickly, however slow the computer is.
    private sealed class StoppedTime : TimeProvider
    {
        public override DateTimeOffset GetUtcNow()
            => DateTimeOffset.UnixEpoch;
    }

    /// <summary>
    /// SoundTool with the extension of the tests, with its main window shown outside of the screen.
    /// </summary>
    private sealed class PanelProgram : IDisposable
    {
        private bool _isClosed;

        public PanelProgram(ExtensionFolder folder, SoundToolSettings? settings = null, string? other = null, bool isReady = true)
        {
            string[] references = [typeof(ExtensionPanel).Assembly.Location];
            string[] ids = [.. new[] { "Panels", other }.OfType<string>().Select(name => Directory.Exists(Path.Combine(folder.Path, name)) ? "test." + name : folder.AddFor(["SoundTool"], name, "SoundTool", PanelExtension.Code, references))];

            Host = new SoundToolTestHost((settings ?? new SoundToolSettings()) with { ExtensionsTurnedOn = ids }, configure: services => services.AddSingleton<TimeProvider>(new StoppedTime()).AddSingleton(
                new ExtensionEnvironment(SuiteUserData.SoundTool, "SoundTool", folder.Path, Path.Combine(folder.Path, "Data"), static () => "en") { ProgramLibrary = typeof(IOpenCatalog).Assembly, MoreLibraries = [typeof(ExtensionPanel).Assembly] }));
            Dispatcher.CurrentDispatcher.UnhandledException += TakeException;

            ExtensionStartup startup = ActivatorUtilities.CreateInstance<ExtensionStartup>(Host.Provider);

            startup.Start([]);
            Assert.AreEqual(0, Host.Provider.GetRequiredService<ExtensionHost>().Failures.Count, Host.Provider.GetRequiredService<ExtensionHost>().Failures.FirstOrDefault()?.Reason);
            Host.Provider.GetRequiredService<SoundToolExtensionMessages>().Shown += (text, _) => Shown.Add(text[(text.IndexOf(": ", StringComparison.Ordinal) is var at && text.StartsWith("The extension") ? 0 : at + 2)..]);

            Window = Host.Provider.GetRequiredService<MainWindow>();
            Window.Left = -10000;
            Window.Top = 0;
            Window.ShowInTaskbar = false;

            if (!isReady)
            {
                _isClosed = true; // It never opens.
                return;
            }

            startup.Follow(Window);
            Window.Show();
            WaitUntil(() => Host.Provider.GetRequiredService<ExtensionProgram>().IsReady);
        }

        public SoundToolTestHost Host { get; }

        public MainWindow Window { get; }

        public List<string> Shown { get; } = [];

        public List<Exception> Unhandled { get; } = [];

        public MenuItem Menu => Window.ExtensionsMenuItem;

        public ExtensionPanels Panels => Host.Provider.GetRequiredService<ExtensionPanels>();

        public ToolWindowPanels Surface => Host.Provider.GetRequiredService<ToolWindowPanels>();

        public ExtensionPanelEntry Notes => Panels.Find("ext:test.Panels/notes")!;

        public void Run(string title)
        {
            ICommand command = Menu.Items.OfType<MenuItem>().First(item => item.Header as string == title).Command;

            // A command shows its message a moment before its run ends, and until then it does not start again.
            WaitUntil(() => command.CanExecute(null));
            command.Execute(null);
        }

        public void Fail(object how)
        {
            var content = (Canvas)Notes.Content.Child;
            var button = (Button)content.Children[1];

            button.Tag = how;
            content.Tag = how;
            content.InvalidateMeasure();
            content.InvalidateVisual();
            Dispatcher.CurrentDispatcher.BeginInvoke(() => button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent)));
        }

        public Window? FindWindow(string title)
            => Window.OwnedWindows.Cast<Window>().FirstOrDefault(window => window.Title == title && window.IsVisible);

        public Window WaitForWindow(string title)
        {
            WaitUntil(() => FindWindow(title) is not null);

            return FindWindow(title)!;
        }

        public string TakeShown()
        {
            string text = string.Join(", ", Shown);

            Shown.Clear();

            return text;
        }

        public void Close()
        {
            _isClosed = true;
            Window.Close();
        }

        public void Dispose()
        {
            if (!_isClosed)
                Close();

            Dispatcher.CurrentDispatcher.UnhandledException -= TakeException;
            Host.Dispose();
        }

        // As the program does.
        private void TakeException(object sender, DispatcherUnhandledExceptionEventArgs e)
        {
            if (!Host.Provider.GetRequiredService<ExtensionFaults>().TryHandle(e.Exception))
                Unhandled.Add(e.Exception);

            e.Handled = true;
        }
    }
}
