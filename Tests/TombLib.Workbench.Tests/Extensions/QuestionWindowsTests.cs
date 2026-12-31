using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.AsyncCoordination.Wpf;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Threading;
using TombLib.Extensions;
using TombLib.Extensions.Hosting;
using TombLib.Workbench.Tests.Infrastructure;
using TombLib.Workbench.Wpf.Dialogs;
using TombLib.Workbench.Wpf.Extensions;
using TombLib.WPF;
using TombLib.WPF.Dialogs;
using TombLib.WPF.Features.Pickers;
using TombLib.WPF.Services;

namespace TombLib.Workbench.Tests.Extensions;

/// <summary>
/// The windows in which extensions ask the user: what they show, what each way to close them answers, and that none of them opens over a window of the program.
/// </summary>
[TestClass]
public sealed class QuestionWindowsTests
{
    private static readonly ExtensionManifest s_extension = new("test.Export", "Export", "1.0", "Someone", string.Empty, "Export.dll");

    [TestMethod]
    [Timeout(60000)]
    public void NamedAnswersHaveAButtonEach_AndTheProgramAddsCancel()
        => WpfTestHost.Run(static () =>
        {
            var rig = new Rig();
            var question = new AnswerQuestion("The file exists.", [new("replace", "Replace my_file"), new("keep", "Keep both")]) { Suggested = "keep" };

            MessageBoxTestKit.WhenBoxOpens(box =>
            {
                Assert.AreEqual("Export", box.Title);
                Assert.AreEqual("Replace my__file|Keep both|Cancel", string.Join('|', MessageBoxTestKit.ButtonsOf(box).Select(static button => button.Content as string).Where(static text => text?.Length > 1)));
                Assert.AreEqual("Keep both", MessageBoxTestKit.ButtonsOf(box).Single(static button => button.IsDefault).Content);
                MessageBoxTestKit.Click(box, "Keep both");
            });
            Assert.AreEqual("keep", rig.Ask(question).Answer);

            MessageBoxTestKit.WhenBoxOpens(static box => MessageBoxTestKit.Click(box, "Cancel"));
            Assert.AreEqual(RefusalKind.Declined, rig.Ask(question).Refusal);

            MessageBoxTestKit.WhenBoxOpens(static box => box.Close());
            Assert.AreEqual(RefusalKind.Declined, rig.Ask(question).Refusal);

            MessageBoxTestKit.WhenBoxOpens(static box => box.Close());
            Assert.AreEqual(OutcomeKind.Done, rig.Ask(new MessageQuestion("Exported.")).Kind, "A message has only one way to end.");
        });

    [TestMethod]
    [Timeout(60000)]
    public void ATextIsTakenAsTyped_AndAnEmptyOneOnlyWhenItMayBe()
        => WpfTestHost.Run(static () =>
        {
            var rig = new Rig();

            MessageBoxTestKit.WhenBoxOpens(static box =>
            {
                TextBox text = MessageBoxTestKit.FindDescendants<TextBox>(box).Single();
                Assert.AreEqual("Room", text.Text);
                text.Text = string.Empty;
                Assert.IsFalse(MessageBoxTestKit.ButtonsOf(box).Single(static button => button.IsDefault).IsEnabled);
                text.Text = "Hall ";
                MessageBoxTestKit.Click(box, "OK");
            });
            Assert.AreEqual("Hall ", rig.Ask(new TextQuestion("Which name?") { Suggested = "Room" }).Answer);

            MessageBoxTestKit.WhenBoxOpens(static box => MessageBoxTestKit.Click(box, "OK"));
            Assert.AreEqual(string.Empty, rig.Ask(new TextQuestion("Which name?") { AllowsEmpty = true }).Answer);

            MessageBoxTestKit.WhenBoxOpens(static box => box.Close());
            Assert.AreEqual(RefusalKind.Declined, rig.Ask(new TextQuestion("Which name?")).Refusal);
        });

    [TestMethod]
    [Timeout(60000)]
    public void AListAnswersWithTheValueOfItsEntry()
        => WpfTestHost.Run(static () =>
        {
            var rig = new Rig();
            var question = new ChoiceQuestion("Which format?", [new("obj", "OBJ"), new("gltf", "glTF"), new("dae", "Collada")]) { Suggested = "gltf" };

            WhenListOpens(static (_, list) =>
            {
                Assert.AreEqual(("Export", "Which format?", 1), (list.Title, list.Label, list.SelectedIndex));
                list.SelectedIndex = 2;
                list.OkCommand.Execute(null);
            });
            Assert.AreEqual("dae", rig.Ask(question).Answer);

            WhenListOpens(static (window, _) => window.Close());
            Assert.AreEqual(RefusalKind.Declined, rig.Ask(question).Refusal);
        });

    [TestMethod]
    [Timeout(60000)]
    [DataRow("answers")]
    [DataRow("text")]
    [DataRow("list")]
    [DataRow("file")]
    [DataRow("folder")]
    public void AQuestionThatIsTakenBack_ClosesItsWindow(string kind)
        => WpfTestHost.Run(() =>
        {
            var rig = new Rig();
            using var cancellation = new CancellationTokenSource();
            Question question = kind switch
            {
                "answers" => new AnswerQuestion("Which?", [new("a", "A")]),
                "text" => new TextQuestion("Which?"),
                "list" => new ChoiceQuestion("Which?", [new("a", "A")]),
                "file" => new FileQuestion("Which?"),
                _ => new FileQuestion("Which?", FileOptionKind.Folder)
            };

            cancellation.CancelAfter(TimeSpan.FromMilliseconds(500));
            Assert.ThrowsException<OperationCanceledException>(() => rig.Ask(question, cancellation.Token), kind);
            Assert.IsFalse(ComponentDispatcher.IsThreadModal);

            // The next question is not closed by what closed this one.
            MessageBoxTestKit.WhenBoxOpens(static box => MessageBoxTestKit.Click(box, "OK"));
            Assert.AreEqual(OutcomeKind.Done, rig.Ask(new MessageQuestion("Still there.")).Kind);
        });

    [TestMethod]
    [Timeout(60000)]
    public void OverAWindowOfTheProgram_AndBeforeItIsReady_NothingIsAsked()
        => WpfTestHost.Run(static () =>
        {
            var rig = new Rig(isReady: false);

            Assert.AreEqual(RefusalKind.Busy, rig.Ask(new MessageQuestion("Too early.")).Refusal);
            rig.Program.AnnounceReady();

            QuestionOutcome? outcome = null;
            var options = new Window { Width = 100, Height = 100, ShowInTaskbar = false };

            // The dialog has its own message loop by then.
            _ = WpfTestHost.Dispatcher.BeginInvoke(DispatcherPriority.ContextIdle, new Action(async () =>
            {
                outcome = await rig.Questions.For(s_extension).AskAsync(new MessageQuestion("Over the options."));
                options.Close();
            }));
            options.ShowDialog();

            Assert.AreEqual(RefusalKind.Busy, outcome?.Refusal);
            Assert.IsFalse(string.IsNullOrWhiteSpace(outcome?.Reason));
        });

    [TestMethod]
    [Timeout(60000)]
    [DataRow("message")]
    [DataRow("list")]
    public void AButtonAsksOverTheWindowThatItStandsIn(string kind)
        => WpfTestHost.Run(() =>
        {
            var rig = new Rig();
            IntPtr registered = DialogOwner.Handle;
            QuestionOutcome? outcome = null;
            Window? owner = null;
            var options = new Window { Width = 100, Height = 100, ShowInTaskbar = false };

            Question question = kind == "list" ? new ChoiceQuestion("Which?", [new("a", "A")]) : new MessageQuestion("Over the options.");
            var button = new ButtonOption("ask", "Ask", async _ =>
            {
                outcome = await rig.Questions.For(s_extension).AskAsync(question);

                return new ButtonAnswer("Asked.");
            });

            if (kind == "list")
            {
                WhenListOpens((window, list) =>
                {
                    owner = window.Owner;
                    list.OkCommand.Execute(null);
                });
            }
            else
            {
                MessageBoxTestKit.WhenBoxOpens(box =>
                {
                    owner = box.Owner;
                    MessageBoxTestKit.Click(box, "OK");
                });
            }

            _ = WpfTestHost.Dispatcher.BeginInvoke(DispatcherPriority.ContextIdle, new Action(async () =>
            {
                _ = await rig.Buttons.RunAsync("Test.Export", button, new Dictionary<string, object>(), CancellationToken.None);
                options.Close();
            }));
            options.ShowDialog();

            Assert.AreEqual(OutcomeKind.Done, outcome?.Kind);
            Assert.AreSame(options, owner);
            Assert.AreEqual(registered, DialogOwner.Handle);
        });

    [TestMethod]
    [Timeout(60000)]
    [DataRow(false)]
    [DataRow(true)]
    public void AButtonThatAsksAfterTheOptionsWereClosed_AsksOverTheWindowThatIsThere(bool isOpenAgain)
        => WpfTestHost.Run(() =>
        {
            var rig = new Rig();
            var closed = new TaskCompletionSource();
            QuestionOutcome? outcome = null;
            Window? owner = null;
            var options = new Window { Width = 100, Height = 100, ShowInTaskbar = false };
            var button = new ButtonOption("ask", "Ask", async _ =>
            {
                await closed.Task;
                outcome = await rig.Questions.For(s_extension).AskAsync(new MessageQuestion("Done."));

                return new ButtonAnswer("Asked.");
            });

            Task<ButtonAnswer?>? press = null;

            WhenShown(options, () =>
            {
                press = Press();
                options.Close();
            });
            options.ShowDialog();

            MessageBoxTestKit.WhenBoxOpens(box =>
            {
                owner = box.Owner;
                MessageBoxTestKit.Click(box, "OK");
            });

            if (isOpenAgain)
            {
                // The page of the new window joins the work.
                options = new Window { Width = 100, Height = 100, ShowInTaskbar = false };
                WhenShown(options, async () =>
                {
                    Task<ButtonAnswer?> joined = Press();

                    closed.SetResult();
                    await joined;
                    options.Close();
                });
                options.ShowDialog();
            }
            else
            {
                closed.SetResult();
            }

            WpfTestHost.Await(press!);
            Assert.AreEqual(OutcomeKind.Done, outcome?.Kind, outcome?.Reason);
            Assert.AreEqual(isOpenAgain, owner == options);

            Task<ButtonAnswer?> Press()
                => rig.Buttons.RunAsync("Test.Export", button, new Dictionary<string, object>(), CancellationToken.None);

            // The dialog has its own message loop by then.
            static void WhenShown(Window window, Action action)
                => _ = WpfTestHost.Dispatcher.BeginInvoke(DispatcherPriority.ContextIdle, action);
        });

    private static void WhenListOpens(Action<Window, ComboPickerDialogViewModel> act)
    {
        var timer = new DispatcherTimer(DispatcherPriority.Normal, WpfTestHost.Dispatcher) { Interval = TimeSpan.FromMilliseconds(20) };

        timer.Tick += (_, _) =>
        {
            foreach (Window window in Application.Current.Windows)
            {
                if (window.IsVisible && MessageBoxTestKit.FindDescendants<ComboPickerDialog>(window).FirstOrDefault()?.DataContext is ComboPickerDialogViewModel list)
                {
                    timer.Stop();
                    act(window, list);

                    return;
                }
            }
        };

        timer.Start();
    }

    private sealed class Rig
    {
        public Rig(bool isReady = true)
        {
            ServiceProvider dialogs = new ServiceCollection().AddDialogHost().BuildServiceProvider();
            var dispatcher = UiDispatcher.From(WpfTestHost.Dispatcher);
            var environment = new ExtensionEnvironment("TestProgram", "Test Program", Path.GetTempPath(), Path.GetTempPath(), static () => "en");

            Program = new ExtensionProgram(environment, new ExtensionNotices(new NoMessages()));
            var runs = new ExtensionRuns();
            var windows = new QuestionWindows(new WorkbenchMessageBoxService(), dialogs.GetRequiredService<DialogHost>, Program, new LocalizationService(AppLocalization.CreateEnglish()), dispatcher);

            Questions = new ExtensionQuestions(Program, runs, windows, dispatcher);
            Buttons = new ExtensionButtons(Program, runs, new ExtensionLogs(), windows, dispatcher);

            if (isReady)
                Program.AnnounceReady();
        }

        public ExtensionProgram Program { get; }

        public ExtensionQuestions Questions { get; }

        public ExtensionButtons Buttons { get; }

        public QuestionOutcome Ask(Question question, CancellationToken cancellationToken = default)
            => WpfTestHost.Await(Questions.For(s_extension).AskAsync(question, cancellationToken));
    }

    private sealed class NoMessages : IExtensionMessages
    {
        public void Show(string text, MessageKind kind = MessageKind.Information)
        { }
    }
}
