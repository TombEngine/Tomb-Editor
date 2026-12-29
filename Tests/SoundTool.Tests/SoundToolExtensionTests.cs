#nullable enable

using DarkUI.WPF.Theming;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Nickelony.Toolkit.KeyBindings;
using Nickelony.Toolkit.Undo;
using SoundTool.ExtensionHosting;
using SoundTool.Extensions;
using SoundTool.Settings;
using SoundTool.ViewModels;
using SoundTool.Views;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using TestSupport;
using TombLib.Extensions;
using TombLib.Extensions.Hosting;
using TombLib.Theming.Wpf;
using TombLib.Utils;
using TombLib.Wad;
using TombLib.Workbench.Commands;
using TombLib.Workbench.Keys;
using TombLib.Workbench.Wpf.Extensions;
using TombLib.WPF.Dialogs;
using TombLib.WPF.Services;
using TombLib.WPF.Theming;

namespace SoundTool.Tests;

/// <summary>
/// The extensions in SoundTool: their commands in the main window, their messages, what they learn about the open catalog, and their page in the options.
/// </summary>
[TestClass]
[DoNotParallelize]
public class SoundToolExtensionTests
{
    private const string Commands = """
        public sealed class Entry(IExtensionMessages messages, IProgram program) : IExtension
        {
            public void Register(IExtensionRegistration registration)
            {
                registration.Add(new SwitchOption("Loud", "Say it loudly"));
                registration.Add(new ExtensionCommand("Run", "Say hello", _ => { messages.Show("Hello from " + program.Name, MessageKind.Warning); return Task.CompletedTask; })
                {
                    DefaultKey = "Ctrl+Alt+R",
                    MenuPath = ["Greetings"]
                });
                registration.Add(new ExtensionCommand("Save", "Save too", _ => Task.CompletedTask) { DefaultKey = "Ctrl+S" });
                registration.Add(new ExtensionCommand("Undo", "Undo too", _ => Task.CompletedTask) { DefaultKey = "Ctrl+Y" });
                registration.Add(new ExtensionCommand("Letter", "Letter", _ => Task.CompletedTask) { DefaultKey = "Shift+K" });
                registration.Add(new ExtensionCommand("Fail", "Fail", _ => throw new InvalidOperationException("No luck.")));
                registration.Add(new ExtensionCommand("Later", "Later", _ => Task.Run(() => messages.Show("Done"))));
            }
        }
        """;

    private const string ProgramCommands = """
        public sealed class Entry(IProgramCommands commands, IExtensionMessages messages) : IExtension
        {
            public void Register(IExtensionRegistration registration)
            {
                Add("sound.excludeAll", "file.save");
                Add("sound.excludeAll", "edit.undo");
                Add("sound.excludeAll", "sound.includeAll");
                Add("file.new");
                Add("file.saveAs");

                void Add(params string[] ids)
                    => registration.Add(new ExtensionCommand("Run" + string.Join("", ids).Replace(".", ""), string.Join(" ", ids), async _ =>
                    {
                        string answer = "";

                        foreach (string id in ids)
                        {
                            CommandOutcome outcome = await commands.RunAsync(id);
                            answer += outcome.Kind + "." + outcome.Reason;
                        }

                        messages.Show(answer);
                    }));
            }
        }
        """;

    [TestMethod]
    [Timeout(60000)]
    public void AnExtensionForSeveralPrograms_HasItsCommandsInTheMenuAndUnderFreeKeys()
        => StaUiThread.Run(static () =>
        {
            using var folder = new ExtensionFolder();
            using SoundToolTestHost host = Create(folder, folder.AddFor(["TombEditor", "WadTool", "SoundTool"], "Hello", "SoundTool", Commands));
            var shown = new List<string>();

            host.Provider.GetRequiredService<SoundToolExtensionMessages>().Shown += (text, type) => shown.Add($"{type}: {text}");

            MenuItem menu = host.Provider.GetRequiredService<MainWindow>().ExtensionsMenuItem;
            MenuItem[] items = [.. menu.Items.Cast<MenuItem>()];

            Assert.AreEqual(Visibility.Visible, menu.Visibility);
            Assert.AreEqual("Greetings, Save too, Undo too, Letter, Fail, Later", string.Join(", ", items.Select(static item => item.Header)));

            ((MenuItem)items[0].Items[0]!).Command.Execute(null);
            Assert.AreEqual("Warning: Hello: Hello from SoundTool", string.Join("\n", shown));

            WorkbenchKeyBinding[] keys = [.. host.Provider.GetServices<IKeyBindingContributor>().SelectMany(static contributor => contributor.CreateKeyBindings(PrimaryModifierProfile.Windows))];

            Assert.AreEqual("run", string.Join(", ", keys.Where(static key => key.CommandId.StartsWith("extension.") && key.DefaultBindings.Count > 0).Select(static key => key.CommandId.Split('.')[^1])));
        });

    [TestMethod]
    [Timeout(60000)]
    public void AFailedCommandIsReported_AndAMessageFromAnotherThreadIsShownOnTheThreadOfTheWindow()
        => StaUiThread.Run(static () =>
        {
            using var folder = new ExtensionFolder();
            using SoundToolTestHost host = Create(folder, folder.AddFor(["SoundTool"], "Hello", "SoundTool", Commands));
            var shown = new List<string>();
            Thread window = Thread.CurrentThread;

            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
            host.Provider.GetRequiredService<SoundToolExtensionMessages>().Shown += (text, _) => shown.Add($"{text} {Thread.CurrentThread == window}");

            MenuItem[] items = [.. host.Provider.GetRequiredService<MainWindow>().ExtensionsMenuItem.Items.Cast<MenuItem>()];

            items.Single(static item => item.Header is "Fail").Command.Execute(null);
            items.Single(static item => item.Header is "Later").Command.Execute(null);
            WaitUntil(() => shown.Count > 0);

            StringAssert.Contains(string.Join("\n", host.Messages.Errors), "No luck.");
            Assert.AreEqual("Hello: Done True", string.Join("\n", shown));
        });

    [TestMethod]
    [Timeout(60000)]
    public void AnExtensionLearnsTheFileOfTheOpenCatalog_AndItsCommandLeavesNoUndoStep()
        => StaUiThread.Run(static () =>
        {
            const string Code = """
                public sealed class Entry(SoundTool.Extensions.IOpenCatalog catalog, IExtensionMessages messages) : IExtension
                {
                    public void Register(IExtensionRegistration registration)
                        => registration.Add(new ExtensionCommand("Name", "Name", _ => { messages.Show(catalog.FileName ?? "none"); return Task.CompletedTask; }));
                }
                """;

            using var folder = new ExtensionFolder();
            using SoundToolTestHost host = Create(folder, folder.AddFor(["SoundTool"], "Names", "SoundTool", Code, typeof(IOpenCatalog).Assembly.Location));
            string file = Path.Combine(folder.Path, "sounds.xml");
            var shown = new List<string>();

            host.Provider.GetRequiredService<SoundToolExtensionMessages>().Shown += (text, _) => shown.Add(text);

            MenuItem item = host.Provider.GetRequiredService<MainWindow>().ExtensionsMenuItem.Items.Cast<MenuItem>().Single();

            item.Command.Execute(null);
            host.ViewModel.CreateSound(1, "ONE");
            host.Dialogs.SavePath = file;
            host.ViewModel.SaveAs();

            var history = host.Provider.GetRequiredService<UndoHistory>();
            int steps = history.UndoDescriptions.Count;

            item.Command.Execute(null);

            Assert.AreEqual($"Names: none\nNames: {file}", string.Join("\n", shown));
            Assert.AreEqual(steps, history.UndoDescriptions.Count);
            Assert.IsFalse(host.ViewModel.IsDirty);

            host.ViewModel.New();
            item.Command.Execute(null);
            Assert.AreEqual("Names: none", shown[^1]);
        });

    [TestMethod]
    [Timeout(60000)]
    public void ACommandOfAnExtensionChangesAndSavesTheCatalog()
        => StaUiThread.Run(static () =>
        {
            using var folder = new ExtensionFolder();
            using SoundToolTestHost host = CreateForCommands(folder, out List<string> shown);

            host.ViewModel.CreateSound(1, "ONE").Indexed = true;
            host.Dialogs.SavePath = Path.Combine(folder.Path, "sounds.xml");
            Assert.AreEqual(CommandEnd.Done, host.ViewModel.SaveAs());

            Run(host, "sound.excludeAll file.save");

            Assert.AreEqual("Commands: Done.Done.", shown.Single());
            Assert.IsFalse(host.ViewModel.IsDirty);
            Assert.IsFalse(WadSounds.ReadFromFile(host.Dialogs.SavePath).SoundInfos.Single().Indexed, "The change is in the file.");
        });

    [TestMethod]
    [Timeout(60000)]
    public void EachCommandThatAnExtensionRunsIsAnUndoStepUnderItsOwnTitle()
        => StaUiThread.Run(static () =>
        {
            using var folder = new ExtensionFolder();
            using SoundToolTestHost host = CreateForCommands(folder, out _);
            var history = host.Provider.GetRequiredService<UndoHistory>();

            host.ViewModel.CreateSound(1, "ONE").Indexed = true;
            host.ViewModel.CreateSound(2, "TWO").Indexed = true;

            int steps = history.UndoDescriptions.Count;

            Run(host, "sound.excludeAll edit.undo");
            Assert.IsTrue(host.ViewModel.Sounds.All(static sound => sound.Indexed), "Undo takes back the step of the extension and not the last one of the user.");
            Assert.AreEqual(steps, history.UndoDescriptions.Count);

            Run(host, "sound.excludeAll sound.includeAll");
            Assert.AreEqual(steps + 2, history.UndoDescriptions.Count);
            CollectionAssert.DoesNotContain(history.UndoDescriptions.ToArray(), "sound.excludeAll sound.includeAll");
        });

    [TestMethod]
    [Timeout(60000)]
    public void NoCommandRunsForAnExtensionWhileAWindowWaitsForTheUser()
        => StaUiThread.Run(static () =>
        {
            using var folder = new ExtensionFolder();
            using SoundToolTestHost host = CreateForCommands(folder, out List<string> shown);

            host.ViewModel.CreateSound(1, "ONE");
            host.Provider.GetRequiredService<UndoHistory>().MarkSaved();
            host.ViewModel.SelectSound(1);
            host.Dialogs.Prompts.Enqueue("door");
            host.Dialogs.Prompting = () =>
            {
                var window = new Window { Width = 100.0, Height = 100.0, Left = -10000.0, Top = -10000.0, ShowInTaskbar = false };

                // The window is modal once it is shown.
                window.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, () =>
                {
                    Run(host, "file.new");
                    window.Close();
                });
                window.ShowDialog();
            };

            host.ViewModel.AddSample();

            Assert.AreEqual("Commands: Unavailable.Close the window that is open over the main window of SoundTool first.", shown.Single());
            Assert.AreEqual("door.wav", host.ViewModel.SelectedSound?.Samples.Single().FileName);

            Run(host, "file.new");
            Assert.AreEqual("Commands: Done.", shown[^1]);
        });

    [TestMethod]
    [Timeout(60000)]
    public void ASaveThatSavedNothingIsNotDone_AndTheUserIsToldNoMoreThanBefore()
        => StaUiThread.Run(static () =>
        {
            using var folder = new ExtensionFolder();
            using SoundToolTestHost host = CreateForCommands(folder, out List<string> shown);

            Run(host, "file.saveAs");
            Assert.AreEqual("Commands: Cancelled.The user cancelled the command.", shown.Single());
            Assert.AreEqual(0, host.Messages.Errors.Count, "The user cancelled.");

            host.Dialogs.SavePath = Path.Combine(folder.Path, "absent", "sounds.xml");
            Run(host, "file.saveAs");
            Assert.AreEqual("Commands: Failed." + host.Messages.Errors.Single(), shown[^1]);

            host.Host.Start("file.saveAs");
            Assert.AreEqual(2, host.Messages.Errors.Count, "One message for each save that failed.");
        });

    [TestMethod]
    [Timeout(60000)]
    public void ASaveThatTheUserCancelsWithTheKeyChangesNothing()
        => StaUiThread.Run(static () =>
        {
            using var folder = new ExtensionFolder();
            using SoundToolTestHost host = CreateForCommands(folder, out _);
            var history = host.Provider.GetRequiredService<UndoHistory>();
            var ended = new List<string>();

            host.Host.CommandRunCompleted += (_, e) => ended.Add(e.Request.CommandId + "=" + e.Result.Outcome);
            host.ViewModel.CreateSound(1, "ONE");

            int steps = history.UndoDescriptions.Count;

            host.Host.Start("file.save");
            host.Host.Start("file.saveAs");
            Assert.IsTrue(host.ViewModel.IsDirty);
            Assert.AreEqual(steps, history.UndoDescriptions.Count);
            Assert.AreEqual(0, host.Messages.Errors.Count);

            host.Dialogs.SavePath = Path.Combine(folder.Path, "sounds.xml");
            host.Host.Start("file.save");
            Assert.IsFalse(host.ViewModel.IsDirty);
            Assert.AreEqual("file.save=Unavailable file.saveAs=Unavailable file.save=Completed", string.Join(" ", ended));
        });

    [TestMethod]
    [Timeout(60000)]
    public void AnExtensionForEveryProgramLearnsTheEngines()
        => StaUiThread.Run(static () =>
        {
            using var folder = new ExtensionFolder();
            string id = folder.AddFor(["TombEditor", "SoundTool"], "Engines", "SoundTool", ExtensionFolder.EnginesCode);
            using SoundToolTestHost host = Create(folder, id);
            var shown = new List<string>();

            Assert.AreEqual(1, host.Provider.GetRequiredService<ExtensionHost>().Running.Count);
            host.Provider.GetRequiredService<SoundToolExtensionMessages>().Shown += (text, _) => shown.Add(text);
            Run(host, "Ask");
            StringAssert.Contains(shown.Single(), ExtensionFolder.EnginesAnswer);
        });

    [TestMethod]
    [Timeout(60000)]
    public void WithoutExtensionsTheMenuIsHidden_AndNothingIsStored()
        => StaUiThread.Run(static () =>
        {
            using var folder = new ExtensionFolder();
            folder.AddFor(["SoundTool"], "Hello", "SoundTool", Commands);
            using SoundToolTestHost host = Create(folder);

            Assert.AreEqual(Visibility.Collapsed, host.Provider.GetRequiredService<MainWindow>().ExtensionsMenuItem.Visibility, "An extension is off until the user turns it on.");
            Assert.AreEqual(0, host.Settings.Updates);
        });

    [TestMethod]
    [Timeout(60000)]
    public void AnExtensionFollowsTheThemeOfTheProgram()
        => StaUiThread.Run(static () =>
        {
            const string Code = """
                public sealed class Entry : IExtension
                {
                    public Entry(IProgram program, IExtensionMessages messages)
                        => program.ThemeChanged += notice => { messages.Show((notice.IsDark ? "dark" : "light") + " " + program.IsDarkTheme); return Task.CompletedTask; };

                    public void Register(IExtensionRegistration registration) { }
                }
                """;

            using var folder = new ExtensionFolder();
            using SoundToolTestHost host = Create(folder, folder.AddFor(["SoundTool"], "Follows", "SoundTool", Code));
            var themes = host.Provider.GetRequiredService<AppThemeService>();
            string before = themes.Current.Id;
            var shown = new List<string>();

            host.Provider.GetRequiredService<SoundToolExtensionMessages>().Shown += (text, _) => shown.Add(text);

            try
            {
                foreach (string id in new[] { BuiltInThemes.Light.Id, BuiltInThemes.Classic.Id, BuiltInThemes.Black.Id, BuiltInThemes.Dark.Id })
                {
                    themes.Preview(id);
                    Dispatcher.CurrentDispatcher.Invoke(static () => { }, DispatcherPriority.ApplicationIdle);
                }
            }
            finally
            {
                themes.Preview(before);
            }

            StringAssert.Contains(string.Join("|", shown), "Follows: light False|Follows: dark True");
        });

    [TestMethod]
    [Timeout(60000)]
    public void ThePageOfTheOptionsStoresSwitchesAndOptions()
        => StaUiThread.Run(static () =>
        {
            using var folder = new ExtensionFolder();
            string id = folder.AddFor(["SoundTool"], "Hello", "SoundTool", Commands);
            using SoundToolTestHost host = Create(folder, id, "absent.extension");
            ExtensionsViewModel page = host.Provider.GetRequiredService<Func<ExtensionsViewModel>>()();
            var themes = host.Provider.GetRequiredService<AppThemeService>();
            var options = new OptionsViewModel(host.Settings.Current, new ThemePickerViewModel(themes, new LocalizationService()), extensions: page) { SelectedPageIndex = 2 };
            var view = new OptionsWindow { DataContext = options };
            var loud = (SwitchOptionRow)page.Options.Groups.Single().Rows.Single();

            view.Measure(new Size(640.0, 400.0));
            view.Arrange(new Rect(0.0, 0.0, 640.0, 400.0));
            Dispatcher.CurrentDispatcher.Invoke(static () => { }, DispatcherPriority.ApplicationIdle);
            Assert.AreEqual(Visibility.Visible, ((FrameworkElement)view.FindName("ExtensionsPage")).Visibility);
            Assert.AreEqual(Visibility.Collapsed, ((FrameworkElement)view.FindName("GeneralPage")).Visibility);

            loud.IsOn = true;
            SoundToolSettings stored = options.WriteTo(host.Settings.Current);
            Assert.AreEqual("True", stored.ExtensionOptions[id + "/Loud"]);

            options.ResetPageCommand.Execute(null);
            page.Items.Single().IsTurnedOn = false;
            Assert.IsFalse(loud.IsOn);
            Assert.IsTrue(page.NeedsRestart);

            stored = options.WriteTo(stored with { AllowMultipleInstances = true });
            Assert.AreEqual("absent.extension", string.Join(", ", stored.ExtensionsTurnedOn));
            Assert.AreEqual(0, stored.ExtensionOptions.Count);
            Assert.IsFalse(stored.AllowMultipleInstances);

            options.OnClosed();
        });

    [TestMethod]
    [Timeout(60000)]
    public void AButtonThatAsksAfterTheOptionsWereOpenedAgain_IsAnsweredThere()
        => StaUiThread.Run(static () =>
        {
            const string Signal = "SoundTool.Tests.Asks";
            var asks = new TaskCompletionSource();
            AppDomain.CurrentDomain.SetData(Signal, asks);
            using var folder = new ExtensionFolder();
            using SoundToolTestHost host = Create(folder, folder.AddFor(["SoundTool"], "Asker", "SoundTool", $$"""
                public sealed class Entry(IExtensionQuestions questions) : IExtension
                {
                    public void Register(IExtensionRegistration registration)
                        => registration.Add(new ButtonOption("Ask", "Ask", async _ =>
                        {
                            await ((TaskCompletionSource)AppDomain.CurrentDomain.GetData("{{Signal}}")!).Task;

                            return new ButtonAnswer((await questions.AskAsync(new MessageQuestion("Done."))).Kind.ToString());
                        }));
                }
                """));
            var dialogs = host.Provider.GetRequiredService<DialogHost>();
            string? answer = null;

            host.Provider.GetRequiredService<ExtensionProgram>().AnnounceReady();

            Open(static row =>
            {
                row.RunCommand.Execute(null);

                return Task.CompletedTask;
            });
            Open(async row =>
            {
                Assert.IsTrue(row.RunCommand.IsRunning);
                asks.SetResult();

                while (row.RunCommand.IsRunning)
                    await Task.Delay(5);

                answer = row.Answer?.Text;
            });

            Assert.AreEqual(nameof(OutcomeKind.Done), answer);

            void Open(Func<ButtonOptionRow, Task> act)
            {
                ExtensionsViewModel page = host.Provider.GetRequiredService<Func<ExtensionsViewModel>>()();
                var themes = new ThemePickerViewModel(host.Provider.GetRequiredService<AppThemeService>(), new LocalizationService());
                var options = new OptionsViewModel(host.Settings.Current, themes, extensions: page) { SelectedPageIndex = 2 };

                // The dialog has its own message loop by then.
                _ = Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(async () =>
                {
                    try
                    {
                        await act((ButtonOptionRow)page.Options.Groups.Single().Rows.Single());
                    }
                    finally
                    {
                        dialogs.CloseTool(options);
                    }
                }));
                dialogs.ShowModal(options);
            }
        });

    [TestMethod]
    [Timeout(60000)]
    public void AnExtensionHearsOnTheThreadOfTheWindowThatTheUserChangedItsOptions()
        => StaUiThread.Run(static () =>
        {
            const string Code = """
                public sealed class Entry(IExtensionOptions options, IExtensionMessages messages) : IExtension
                {
                    private static readonly SwitchOption s_loud = new("Loud", "Say it loudly");

                    public void Register(IExtensionRegistration registration)
                    {
                        registration.Add(s_loud);
                        options.Changed += async notice => messages.Show(options.Get(s_loud) ? "Loud" : "Quiet");
                    }
                }
                """;

            using var folder = new ExtensionFolder();
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
            using SoundToolTestHost host = Create(folder, folder.AddFor(["SoundTool"], "Hello", "SoundTool", Code));
            Thread window = Thread.CurrentThread;
            var shown = new List<string>();

            host.Provider.GetRequiredService<SoundToolExtensionMessages>().Shown += (text, _) => shown.Add($"{text} {Thread.CurrentThread == window}");

            Task.Run(() => host.Settings.Update(static current => current with { AllowMultipleInstances = true })).Wait();
            Task.Run(() => host.Settings.Update(static current => current with { ExtensionOptions = new Dictionary<string, string> { ["test.Hello/Loud"] = "True" } })).Wait();
            Assert.AreEqual(0, shown.Count, "The change is told in a turn of its own.");
            WaitUntil(() => shown.Count > 0);
            Assert.AreEqual("Hello: Loud True", string.Join("\n", shown));
        });

    [TestMethod]
    [Timeout(60000)]
    public void OptionsThatAnExtensionSets_AreInTheSettingsAtOnce()
        => StaUiThread.Run(static () =>
        {
            using var folder = new ExtensionFolder();
            using SoundToolTestHost host = Create(folder);
            IExtensionSettings settings = host.Provider.GetRequiredService<IExtensionSettings>();
            int told = 0;
            settings.OptionsChanged += () => told++;

            settings.ChangeOptionsAsync(static stored => new Dictionary<string, string>(stored) { ["test.Hello/Loud"] = "True" }).GetAwaiter().GetResult();

            Assert.AreEqual((1, "True"), (told, host.Settings.Current.ExtensionOptions["test.Hello/Loud"]));
        });

    [TestMethod]
    [Timeout(60000)]
    public void AnExtensionThatFailsToStartIsTurnedOffAndNamed_AndTheSwitchStartsNone()
        => StaUiThread.Run(static () =>
        {
            const string Code = """
                public sealed class Entry : IExtension
                {
                    public void Register(IExtensionRegistration registration) => throw new InvalidOperationException("No luck.");
                }
                """;

            using var folder = new ExtensionFolder();
            string[] ids = [folder.AddFor(["SoundTool"], "Broken", "SoundTool", Code), folder.AddFor(["SoundTool"], "Hello", "SoundTool", Commands)];

            using (SoundToolTestHost safe = Build(folder, ids))
            {
                Start(safe, ExtensionArguments.NoExtensionsSwitch);
                Assert.AreEqual(0, safe.Provider.GetRequiredService<ExtensionHost>().Running.Count);
                Assert.AreEqual(2, safe.Settings.Current.ExtensionsTurnedOn.Count);
            }

            using SoundToolTestHost host = Build(folder, ids);

            Start(host);
            Assert.AreEqual("The extension \"Broken\" failed to start and was turned off:\nNo luck.", string.Join("\n\n", host.Messages.Errors));
            Assert.AreEqual(ids[1], string.Join(", ", host.Settings.Current.ExtensionsTurnedOn));
            Assert.AreEqual(1, host.Provider.GetRequiredService<ExtensionHost>().Running.Count);

            static void Start(SoundToolTestHost host, params string[] args)
            {
                ExtensionStartup startup = ActivatorUtilities.CreateInstance<ExtensionStartup>(host.Provider);

                startup.Start(args);
                startup.ShowFailures();
            }
        });

    [TestMethod]
    [Timeout(60000)]
    public void AnExtensionOfTheCommandLine_RunsBesideTheInstalledOnes_AndThePageStoresNothingOfIt()
        => StaUiThread.Run(static () =>
        {
            using var folder = new ExtensionFolder();
            using var work = new ExtensionFolder();
            string id = folder.AddFor(["SoundTool"], "Hello", "SoundTool", Commands);
            work.AddFor(["SoundTool"], "Hello", "SoundTool", Commands);
            work.AddDescription("Broken", "{");
            using SoundToolTestHost host = Build(folder, id);
            ExtensionStartup startup = ActivatorUtilities.CreateInstance<ExtensionStartup>(host.Provider);

            startup.Start([ExtensionArguments.ExtensionSwitch, Path.Combine(work.Path, "Hello"), ExtensionArguments.ExtensionSwitch, Path.Combine(work.Path, "Broken")]);
            startup.ShowFailures();
            StringAssert.StartsWith(host.Messages.Errors.Single(), "The extension \"Broken\" of the command line failed to start:\nextension.json is damaged");

            RunningExtension running = host.Provider.GetRequiredService<ExtensionHost>().Running.Single();
            Assert.AreEqual(Path.Combine(work.Path, "Hello"), running.Folder);

            ExtensionsViewModel page = host.Provider.GetRequiredService<Func<ExtensionsViewModel>>()();
            var themes = host.Provider.GetRequiredService<AppThemeService>();
            var options = new OptionsViewModel(host.Settings.Current, new ThemePickerViewModel(themes, new LocalizationService()), extensions: page);
            ExtensionItemViewModel item = page.Items.First(static item => item.Name == "Hello");

            Assert.AreEqual((2, true, false, false, false), (page.Items.Count, item.IsTurnedOn, item.CanSwitch, item.CanRemove, page.NeedsRestart));

            page.BeginFollow();
            ((SwitchOptionRow)page.Options.Groups.Single().Rows.Single()).IsOn = true;
            SoundToolSettings stored = options.WriteTo(host.Settings.Current);

            Assert.AreEqual((id, 0), (string.Join(", ", stored.ExtensionsTurnedOn), stored.ExtensionOptions.Count));
            Assert.AreEqual("True", running.RunSettings!.Options[id + "/Loud"]);
            Assert.AreEqual(0, page.Options.GetChanges().Count);
            page.EndFollow();
            options.OnClosed();
        });

    [TestMethod]
    public void TheSettingsKeepTheExtensions_AndAnOlderFileHasNone()
    {
        string folder = Directory.CreateTempSubdirectory("SoundToolExtensions").FullName;

        try
        {
            string file = Path.Combine(folder, "SoundToolSettings.json");

            File.WriteAllText(file, """{ "version": 2, "extensionsTurnedOn": null, "extensionsHiddenInStatusBar": null, "extensionOptions": null }""");

            SoundToolSettingsStore store = Open();
            Assert.AreEqual(0, store.Current.ExtensionsTurnedOn.Count + store.Current.ExtensionsHiddenInStatusBar.Count + store.Current.ExtensionOptions.Count);

            store.Update(static current => current with { ExtensionsTurnedOn = ["a.b"], ExtensionsHiddenInStatusBar = ["c.d"], ExtensionOptions = new Dictionary<string, string> { ["a.b/Loud"] = "True" } });

            SoundToolSettings read = Open().Current;
            Assert.AreEqual("a.b", string.Join(", ", read.ExtensionsTurnedOn));
            Assert.AreEqual("c.d", string.Join(", ", read.ExtensionsHiddenInStatusBar));
            Assert.AreEqual("True", read.ExtensionOptions["a.b/Loud"]);

            SoundToolSettingsStore Open()
                => SoundToolSettingsStore.Open(file, static () => new SoundToolSettings());
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    private static SoundToolTestHost CreateForCommands(ExtensionFolder folder, out List<string> shown)
    {
        SoundToolTestHost host = Create(folder, folder.AddFor(["SoundTool"], "Commands", "SoundTool", ProgramCommands));
        var messages = new List<string>();

        host.Provider.GetRequiredService<SoundToolExtensionMessages>().Shown += (text, _) => messages.Add(text);
        host.Provider.GetRequiredService<ExtensionProgram>().AnnounceReady();
        shown = messages;

        return host;
    }

    private static void Run(SoundToolTestHost host, string title)
        => host.Provider.GetRequiredService<MainWindow>().ExtensionsMenuItem.Items.Cast<MenuItem>().Single(item => item.Header as string == title).Command.Execute(null);

    private static void WaitUntil(Func<bool> condition)
    {
        while (!condition())
        {
            Dispatcher.CurrentDispatcher.Invoke(static () => { }, DispatcherPriority.ApplicationIdle);
            Thread.Sleep(5);
        }
    }

    private static SoundToolTestHost Build(ExtensionFolder folder, params string[] turnedOn)
        => new(new SoundToolSettings { ExtensionsTurnedOn = turnedOn }, configure: services => services.AddSingleton(
            new ExtensionEnvironment(SuiteUserData.SoundTool, "SoundTool", folder.Path, Path.Combine(folder.Path, "Data"), static () => "en") { ProgramLibrary = typeof(IOpenCatalog).Assembly }));

    private static SoundToolTestHost Create(ExtensionFolder folder, params string[] turnedOn)
    {
        SoundToolTestHost host = Build(folder, turnedOn);
        var extensions = host.Provider.GetRequiredService<ExtensionHost>();

        extensions.Find();
        extensions.StartAsync().GetAwaiter().GetResult();
        Assert.AreEqual(0, extensions.Failures.Count, extensions.Failures.FirstOrDefault()?.Reason);

        return host;
    }
}
