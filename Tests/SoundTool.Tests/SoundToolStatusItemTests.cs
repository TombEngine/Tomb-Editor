#nullable enable

using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using SoundTool.ExtensionHosting;
using SoundTool.Settings;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Threading;
using TestSupport;
using TombLib.Extensions;
using TombLib.Extensions.Hosting;
using TombLib.Utils;
using TombLib.Workbench.Commands;
using TombLib.Workbench.Wpf.Extensions;

namespace SoundTool.Tests;

/// <summary>
/// The items of extensions in the status bar of a real window: how they look to the user and to a screen reader, what a click does, and how the user hides one.
/// </summary>
[TestClass]
[DoNotParallelize]
public class SoundToolStatusItemTests
{
    // Shows that it is ready, and after its command that it is done.
    private const string Exporter = """
        public sealed class Entry(IExtensionStatusBar statusBar, IExtensionMessages messages) : IExtension
        {
            private ExtensionCommand _run;
            private bool _isDone;

            public void Register(IExtensionRegistration registration)
            {
                _run = new ExtensionCommand("Run", "Export", _ =>
                {
                    messages.Show("Exported");
                    _isDone = true;

                    return Task.Run(() => statusBar.Show(new StatusItem("Export\nis old") { State = StatusItemState.Warning, ToolTip = "Three files", Command = _run }));
                }) { Unavailable = () => _isDone ? "Nothing changed since the last export." : null };

                registration.Add(_run);
                statusBar.Show(new StatusItem("Ready_1") { Command = _run });
            }
        }
        """;

    private const string Counter = """
        public sealed class Entry : IExtension
        {
            public Entry(IExtensionStatusBar statusBar) => statusBar.Show(new StatusItem("3 loops") { Order = 1, Icon = "missing.png" });

            public void Register(IExtensionRegistration registration) { }
        }
        """;

    private const string Slow = """
        public sealed class Entry(IExtensionStatusBar statusBar) : IExtension
        {
            public void Register(IExtensionRegistration registration)
            {
                var run = new ExtensionCommand("Run", "Back up", _ => Task.Delay(3000));
                registration.Add(run);
                statusBar.Show(new StatusItem("Backing up") { Command = run });
            }
        }
        """;

    [TestMethod]
    [Timeout(60000)]
    public void AClickRunsTheCommand_AndTheItemFollowsTheExtension()
        => StaUiThread.Run(static () =>
        {
            using var folder = new ExtensionFolder();
            using SoundToolTestHost host = Create(folder, folder.AddFor(["SoundTool"], "Exporter", "SoundTool", Exporter), folder.AddFor(["SoundTool"], "Counter", "SoundTool", Counter));
            var messages = new List<string>();

            host.Provider.GetRequiredService<SoundToolExtensionMessages>().Shown += (text, _) => messages.Add(text);
            host.Provider.GetRequiredService<ExtensionProgram>().AnnounceReady();

            var window = host.Provider.GetRequiredService<MainWindow>();
            using var shown = new ShownContent(window, 1034, 660);
            ExtensionStatusItemView[] views = Views(window);

            Assert.AreEqual("3 loops|Ready_1", string.Join("|", views.Select(static view => view.ViewModel.Text)));
            Assert.AreEqual("Counter: 3 loops", AutomationProperties.GetName(Part<StatusBarItem>(views[0])));
            Assert.IsNull(Find<Button>(views[0]), "An item without a command is no button.");

            Button button = Part<Button>(views[1]);

            Assert.AreEqual("Exporter: Ready_1", AutomationProperties.GetName(button));
            Click(button);
            WaitUntil(() => views[1].ViewModel.Text != "Ready_1");

            Assert.AreEqual("Exporter: Exported", string.Join("|", messages));
            Assert.AreEqual("Export is old", views[1].ViewModel.Text, "The bar has one line.");
            Assert.AreEqual((StatusItemState.Warning, "Exporter, warning: Export is old"), (views[1].ViewModel.State, AutomationProperties.GetName(button)));
            Assert.IsNotNull(views[1].ViewModel.Icon, "A warning is more than a color.");
            Assert.AreSame(button, Part<Button>(views[1]), "The button keeps the focus when its text changes.");

            // Nothing is left to do: the button is not dimmed, and a click tells why it does nothing.
            Assert.IsTrue(button.IsEnabled);
            Click(button);

            var toolTip = (ToolTip)views[1].ToolTip;

            Assert.IsTrue(toolTip.IsOpen);
            Assert.AreEqual(string.Join(Environment.NewLine, "Exporter", "Export is old", "Three files", "Nothing changed since the last export."), toolTip.Content);
            Assert.AreEqual(1, messages.Count);
            toolTip.IsOpen = false;
        });

    [TestMethod]
    [Timeout(60000)]
    public void AClickWhileTheCommandRunsSaysSo_AndALongTooltipHasSeveralLines()
        => StaUiThread.Run(static () =>
        {
            using var folder = new ExtensionFolder();
            using SoundToolTestHost host = Create(folder, folder.AddFor(["SoundTool"], "Slow", "SoundTool", Slow));
            var window = host.Provider.GetRequiredService<MainWindow>();
            using var shown = new ShownContent(window, 1034, 660);
            ExtensionStatusItemView view = Views(window).Single();
            Button button = Part<Button>(view);

            Click(button);
            Click(button);

            var toolTip = (ToolTip)view.ToolTip;
            string reason = host.Provider.GetRequiredService<CommandHost>().Runner.GetUnavailableReason(host.Provider.GetRequiredService<ExtensionCommands>().All.Single().Id)
                ?? throw new AssertFailedException("The command runs.");

            StringAssert.EndsWith((string)toolTip.Content, reason);
            toolTip.IsOpen = false;

            toolTip.Content = string.Join(" ", Enumerable.Repeat("word", 200));
            toolTip.IsOpen = true;
            toolTip.UpdateLayout();
            Assert.IsTrue(toolTip.ActualWidth is > 300.0 and < 600.0, $"It is {toolTip.ActualWidth} wide.");
            Assert.IsTrue(toolTip.ActualHeight > 30.0, $"It is {toolTip.ActualHeight} high.");
            toolTip.IsOpen = false;
        });

    [TestMethod]
    [Timeout(60000)]
    public void TheUserHidesAnItemWithTheMenuOfTheBar_AndThePageShowsItAgain()
        => StaUiThread.Run(static () =>
        {
            using var folder = new ExtensionFolder();
            using SoundToolTestHost host = Create(folder, folder.AddFor(["SoundTool"], "Exporter", "SoundTool", Exporter), folder.AddFor(["SoundTool"], "Counter", "SoundTool", Counter));
            var window = host.Provider.GetRequiredService<MainWindow>();
            var settings = host.Provider.GetRequiredService<ISoundToolSettingsStore>();
            using var shown = new ShownContent(window, 1034, 660);

            MenuItem[] choices = OpenMenu(window.Bar);

            Assert.AreEqual("Show \"Counter\" in the status bar|Show \"Exporter\" in the status bar", string.Join("|", choices.Select(static choice => choice.Header)));
            Assert.IsTrue(choices.All(static choice => choice.IsChecked));

            Choose(choices[0]);
            WaitUntil(() => Views(window).Length == 1);
            Assert.AreEqual("Ready_1", Views(window).Single().ViewModel.Text);
            Assert.AreEqual("test.Counter", settings.Current.ExtensionsHiddenInStatusBar.Single(), ignoreCase: true);
            CollectionAssert.AreEqual(new[] { false, true }, OpenMenu(window.Bar).Select(static choice => choice.IsChecked).ToArray(), "The menu brings it back too.");

            var page = ActivatorUtilities.CreateInstance<ExtensionsViewModel>(host.Provider);

            Assert.IsTrue(page.Items.All(static item => item.HasStatusItem));
            CollectionAssert.AreEqual(new[] { false, true }, page.Items.Select(static item => item.IsInStatusBar).ToArray());

            page.Items[0].IsInStatusBar = true;
            page.Items[1].IsInStatusBar = false;
            page.TryAgainCommand.Execute(page.Items[0]);
            CollectionAssert.AreEqual(new[] { true, false }, page.Items.Select(static item => item.IsInStatusBar).ToArray(), "What is not stored yet stays while the list is read again.");
            settings.Update(current => current with { ExtensionsHiddenInStatusBar = page.GetHiddenStatusItems([.. current.ExtensionsHiddenInStatusBar, "Test.Absent"]) });
            WaitUntil(() => Views(window).Single().ViewModel.Text == "3 loops");
            CollectionAssert.AreEqual(new[] { "Test.Absent", "test.Exporter" }, settings.Current.ExtensionsHiddenInStatusBar.ToArray(), StringComparer.OrdinalIgnoreCase, "An extension that is away keeps its choice.");

            Choose(OpenMenu(window.Bar)[0]);
            WaitUntil(() => window.ExtensionItems.Visibility is Visibility.Collapsed);
        });

    [TestMethod]
    [Timeout(60000)]
    public void AnExtensionOfTheCommandLine_HasTheItemInPlaceOfTheInstalledOne_AndTheChoiceOfTheUserCountsForBoth()
        => StaUiThread.Run(static () =>
        {
            using var folder = new ExtensionFolder();
            using var work = new ExtensionFolder();
            string id = folder.AddFor(["SoundTool"], "Exporter", "SoundTool", Exporter);
            work.AddFor(["SoundTool"], "Exporter", "SoundTool", Exporter);
            using SoundToolTestHost host = Build(folder, id);

            ActivatorUtilities.CreateInstance<ExtensionStartup>(host.Provider).Start([ExtensionArguments.ExtensionSwitch, Path.Combine(work.Path, "Exporter")]);

            var page = ActivatorUtilities.CreateInstance<ExtensionsViewModel>(host.Provider);
            var settings = host.Provider.GetRequiredService<ISoundToolSettingsStore>();
            ExtensionItemViewModel chosen = page.Items.Single();

            Assert.AreEqual((true, true, true), (chosen.HasStatusItem, chosen.Extension.IsForThisRun, chosen.IsInStatusBar));

            chosen.IsInStatusBar = false;
            settings.Update(current => current with { ExtensionsHiddenInStatusBar = page.GetHiddenStatusItems([.. current.ExtensionsHiddenInStatusBar]) });
            Assert.AreEqual(id, settings.Current.ExtensionsHiddenInStatusBar.Single(), ignoreCase: true);
        });

    [TestMethod]
    [Timeout(60000)]
    public void WithoutAnExtensionTheBarIsAsItWas()
        => StaUiThread.Run(static () =>
        {
            using var folder = new ExtensionFolder();
            using SoundToolTestHost host = Create(folder);
            var window = host.Provider.GetRequiredService<MainWindow>();
            using var shown = new ShownContent(window, 1034, 660);

            Assert.IsNull(window.Bar.ContextMenu);
            Assert.AreEqual((Visibility.Collapsed, 0.0), (window.ExtensionItems.Visibility, window.ExtensionItems.ActualWidth));
        });

    private static SoundToolTestHost Build(ExtensionFolder folder, params string[] turnedOn)
        => new(new SoundToolSettings { ExtensionsTurnedOn = turnedOn }, configure: services => services.AddSingleton(
            new ExtensionEnvironment(SuiteUserData.SoundTool, "SoundTool", folder.Path, Path.Combine(folder.Path, "Data"), static () => "en")));

    private static SoundToolTestHost Create(ExtensionFolder folder, params string[] turnedOn)
    {
        SoundToolTestHost host = Build(folder, turnedOn);
        var extensions = host.Provider.GetRequiredService<ExtensionHost>();

        extensions.Find();
        extensions.StartAsync().GetAwaiter().GetResult();
        Assert.AreEqual(turnedOn.Length, extensions.Running.Count, extensions.Failures.FirstOrDefault()?.Reason);

        return host;
    }

    // Only the mouse and the keys make these arguments.
    private static MenuItem[] OpenMenu(StatusBar bar)
    {
        var arguments = (ContextMenuEventArgs)Activator.CreateInstance(typeof(ContextMenuEventArgs), BindingFlags.NonPublic | BindingFlags.Instance, null, [bar, true], null)!;

        bar.RaiseEvent(arguments);

        return [.. bar.ContextMenu.Items.Cast<MenuItem>()];
    }

    private static void Choose(MenuItem choice)
    {
        choice.IsChecked = !choice.IsChecked;
        choice.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
    }

    private static void Click(Button button)
        => button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));

    private static ExtensionStatusItemView[] Views(MainWindow window)
    {
        window.ExtensionItems.UpdateLayout();

        return [.. LayoutFit.Descendants(window.ExtensionItems).OfType<ExtensionStatusItemView>()];
    }

    private static T Part<T>(DependencyObject root)
        where T : DependencyObject
        => Find<T>(root) ?? throw new AssertFailedException($"There is no {typeof(T).Name}.");

    private static T? Find<T>(DependencyObject root)
        where T : DependencyObject
        => LayoutFit.Descendants(root).OfType<T>().FirstOrDefault();

    private static void WaitUntil(Func<bool> condition)
    {
        while (!condition())
        {
            Dispatcher.CurrentDispatcher.Invoke(static () => { }, DispatcherPriority.ApplicationIdle);
            System.Threading.Thread.Sleep(5);
        }
    }
}
