using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.MessageBox;
using System.Windows;
using System.Windows.Controls;
using TombLib.Workbench.AgentBridge;
using TombLib.Workbench.Dialogs;
using TombLib.Workbench.Tests.Infrastructure;
using TombLib.Workbench.Wpf.AgentBridge;
using TombLib.Workbench.Wpf.DependencyInjection;
using TombLib.Workbench.Wpf.Dialogs;

namespace TombLib.Workbench.Tests.AgentBridge;

[TestClass]
public class AgentApprovalPromptTests
{
    private static readonly AgentApprovalRequest s_request = new("build.run", "Build", "Builds the project.", "claude-code", """{"configuration":"Release"}""");

    [DataTestMethod]
    [DataRow("Allow once", AgentApprovalDecision.AllowOnce)]
    [DataRow("Allow for this session", AgentApprovalDecision.AllowForSession)]
    [DataRow("Allow all listed commands for this session", AgentApprovalDecision.AllowAllForSession)]
    [DataRow("Refuse", AgentApprovalDecision.Deny)]
    public void TheButtonTheUserClicksIsTheDecision(string button, AgentApprovalDecision expected)
    {
        WpfTestHost.Run(() =>
        {
            var prompt = new AgentApprovalPrompt(new WorkbenchMessageBoxService());

            MessageBoxTestKit.WhenBoxOpens(box => MessageBoxTestKit.Click(box, button));

            Assert.AreEqual(expected, WpfTestHost.Await(prompt.AskAsync(s_request, CancellationToken.None)));
        });
    }

    [TestMethod]
    public void ClosingTheBoxAndPressingEnterRefuse()
    {
        WpfTestHost.Run(() =>
        {
            var prompt = new AgentApprovalPrompt(new WorkbenchMessageBoxService());
            string? defaultButton = null;

            MessageBoxTestKit.WhenBoxOpens(box =>
            {
                defaultButton = MessageBoxTestKit.ButtonsOf(box).Single(static button => button.IsDefault).Content?.ToString();
                box.Close();
            });

            Assert.AreEqual(AgentApprovalDecision.Deny, WpfTestHost.Await(prompt.AskAsync(s_request, CancellationToken.None)), "A closed box is a refusal.");
            Assert.AreEqual("Refuse", defaultButton, "The safe choice is the one Enter answers.");
        });
    }

    [TestMethod]
    public void ACanceledTokenClosesTheBoxAsARefusal()
    {
        WpfTestHost.Run(() =>
        {
            var prompt = new AgentApprovalPrompt(new WorkbenchMessageBoxService());
            using var source = new CancellationTokenSource();

            MessageBoxTestKit.WhenBoxOpens(_ => source.Cancel());

            Assert.AreEqual(AgentApprovalDecision.Deny, WpfTestHost.Await(prompt.AskAsync(s_request, source.Token)));
            Assert.AreEqual(0, MessageBoxTestKit.OpenBoxes().Count);
        });
    }

    [TestMethod]
    public void TheQuestionShowsTheCommandItsArgumentsAndTheClientNameAsAClaim()
    {
        WpfTestHost.Run(() =>
        {
            var prompt = new AgentApprovalPrompt(new WorkbenchMessageBoxService());
            string text = string.Empty;

            MessageBoxTestKit.WhenBoxOpens(box =>
            {
                text = string.Join(
                    "\n",
                    MessageBoxTestKit.FindDescendants<System.Windows.Controls.TextBlock>(box).Select(static block => block.Text));

                MessageBoxTestKit.Click(box, "Refuse");
            });

            WpfTestHost.Await(prompt.AskAsync(s_request, CancellationToken.None));

            StringAssert.Contains(text, "Build (build.run)");
            StringAssert.Contains(text, "Builds the project.");
            StringAssert.Contains(text, "Release");
            StringAssert.Contains(text, "claude-code");
            StringAssert.Contains(text, "no proof");
        });
    }

    [TestMethod]
    public void AQuestionTallerThanTheScreenScrolls_SoItsButtonsStayInReach_AndAShortOneShowsAsBefore()
    {
        WpfTestHost.Run(() =>
        {
            var prompt = new AgentApprovalPrompt(new WorkbenchMessageBoxService());
            AgentApprovalBatchCommand[] commands = [.. Enumerable.Range(1, 100).Select(static i => new AgentApprovalBatchCommand(i, "build.run", "Build", new string('x', 200), NeedsApproval: true))];

            (int scrollers, double height, string text) = Show(s_request with { Batch = new AgentApprovalBatch("Build all", false, commands) });

            Assert.AreEqual(1, scrollers);
            Assert.IsTrue(height <= SystemParameters.WorkArea.Height, $"The box is {height} high on a screen of {SystemParameters.WorkArea.Height}.");
            StringAssert.Contains(text, "100. Build (build.run)");
            Assert.AreEqual(0, Show(s_request).Scrollers);

            (int Scrollers, double Height, string Text) Show(AgentApprovalRequest request)
            {
                (int, double, string) shown = default;

                MessageBoxTestKit.WhenBoxOpens(box =>
                {
                    shown = (
                        MessageBoxTestKit.FindDescendants<ScrollViewer>(box).Count(static viewer => viewer.Content is TextBlock),
                        box.ActualHeight,
                        string.Join('\n', MessageBoxTestKit.FindDescendants<TextBlock>(box).Select(static block => block.Text)));
                    MessageBoxTestKit.Click(box, "Refuse");
                });

                WpfTestHost.Await(prompt.AskAsync(request, CancellationToken.None));

                return shown;
            }
        });
    }

    [TestMethod]
    public void TheStudioReplacesTheTexts()
    {
        WpfTestHost.Run(() =>
        {
            var prompt = new AgentApprovalPrompt(new WorkbenchMessageBoxService())
            {
                Texts = new AgentApprovalTexts { Caption = "Anfrage", AllowOnce = "Einmal", AllowForSession = "Fuer die Sitzung", Refuse = "Ablehnen", FormatMessage = static request => "Ein Agent will " + request.CommandId }
            };

            MessageBoxTestKit.WhenBoxOpens(box => MessageBoxTestKit.Click(box, "Einmal"));

            Assert.AreEqual(AgentApprovalDecision.AllowOnce, WpfTestHost.Await(prompt.AskAsync(s_request, CancellationToken.None)));
        });
    }

    [TestMethod]
    public async Task TwoQuestionsAtOnceAreAskedOneAfterTheOther()
    {
        var messages = new GatedMessages();
        var prompt = new AgentApprovalPrompt(messages);

        Task<AgentApprovalDecision> first = prompt.AskAsync(s_request, CancellationToken.None);
        Task<AgentApprovalDecision> second = prompt.AskAsync(s_request with { CommandId = "edit.insert" }, CancellationToken.None);

        await messages.WaitForShownAsync(1);
        await Task.Delay(100);

        Assert.AreEqual(1, messages.Shown, "The second box waits for the first to be answered, so it never opens inside the modal loop of the first.");
        Assert.IsFalse(second.IsCompleted);

        messages.AnswerCurrent(AgentApprovalDecision.AllowOnce);

        Assert.AreEqual(AgentApprovalDecision.AllowOnce, await first);

        await messages.WaitForShownAsync(2);
        messages.AnswerCurrent(AgentApprovalDecision.AllowForSession);

        Assert.AreEqual(AgentApprovalDecision.AllowForSession, await second);
        Assert.AreEqual(1, messages.MaxConcurrent);
    }

    [TestMethod]
    public async Task TheQuestionsOfTwoPromptsAreAskedOneAfterTheOther()
    {
        var messages = new GatedMessages();
        var projects = new AgentApprovalPrompt(messages);
        var studio = new AgentApprovalPrompt(messages);

        Task<AgentApprovalDecision> first = projects.AskAsync(s_request, CancellationToken.None);
        Task<AgentApprovalDecision> second = studio.AskAsync(s_request with { CommandId = "edit.insert" }, CancellationToken.None);

        await messages.WaitForShownAsync(1);
        await Task.Delay(100);

        Assert.AreEqual(1, messages.Shown, "Two bridges of one process share the window, so the box of the second waits for the first.");

        messages.AnswerCurrent(AgentApprovalDecision.Deny);

        Assert.AreEqual(AgentApprovalDecision.Deny, await first);

        await messages.WaitForShownAsync(2);
        messages.AnswerCurrent(AgentApprovalDecision.AllowOnce);

        Assert.AreEqual(AgentApprovalDecision.AllowOnce, await second);
        Assert.AreEqual(1, messages.MaxConcurrent);
    }

    [TestMethod]
    public async Task AQuestionThatTimesOutWhileItWaitsIsRefusedWithoutABox()
    {
        var messages = new GatedMessages();
        var prompt = new AgentApprovalPrompt(messages);
        using var source = new CancellationTokenSource();

        Task<AgentApprovalDecision> first = prompt.AskAsync(s_request, CancellationToken.None);

        await messages.WaitForShownAsync(1);

        Task<AgentApprovalDecision> second = prompt.AskAsync(s_request, source.Token);

        source.Cancel();

        Assert.AreEqual(AgentApprovalDecision.Deny, await second);
        Assert.AreEqual(1, messages.Shown, "The refused question never reached a box.");

        messages.AnswerCurrent(AgentApprovalDecision.AllowOnce);

        Assert.AreEqual(AgentApprovalDecision.AllowOnce, await first);
    }

    [TestMethod]
    public void TheWpfHalfRegistersThePromptForTheBridge()
    {
        var services = new ServiceCollection();

        services.AddWorkbenchWpf();

        using ServiceProvider provider = services.BuildServiceProvider();

        Assert.IsInstanceOfType(provider.GetRequiredService<IAgentApprovalPrompt>(), typeof(AgentApprovalPrompt));
        Assert.IsInstanceOfType(provider.GetRequiredService<IMessageBoxService>(), typeof(WorkbenchMessageBoxService));
    }

    // Answers each question when the test says so and counts how many are open at once.
    private sealed class GatedMessages : IMessageBoxService
    {
        private readonly object _gate = new();
        private readonly List<(TaskCompletionSource<object> Answer, Func<object, object> Convert)> _open = [];

        private int _concurrent;

        public int Shown { get; private set; }

        public int MaxConcurrent { get; private set; }

        public Task<MessageBoxOutcome> ShowAsync(string message, string? caption = null, MessageBoxButtons buttons = MessageBoxButtons.OK, MessageBoxIcon icon = MessageBoxIcon.None, MessageBoxDefaultButton defaultButton = MessageBoxDefaultButton.None, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();

        public async Task<TOutcome> ShowAsync<TOutcome>(string message, string? caption, MessageBoxIcon icon, IReadOnlyList<MessageBoxButton<TOutcome>> buttons, CancellationToken cancellationToken = default)
            where TOutcome : struct
        {
            var answer = new TaskCompletionSource<object>(TaskCreationOptions.RunContinuationsAsynchronously);

            lock (_gate)
            {
                Shown++;
                _concurrent++;
                MaxConcurrent = Math.Max(MaxConcurrent, _concurrent);
                _open.Add((answer, static value => value));
            }

            try
            {
                return (TOutcome)await answer.Task;
            }
            finally
            {
                lock (_gate)
                    _concurrent--;
            }
        }

        public Task<MessageBoxPromptResult> PromptAsync(string message, string? caption = null, MessageBoxPromptOptions? prompt = null, MessageBoxIcon icon = MessageBoxIcon.Question, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();

        public async Task WaitForShownAsync(int count)
        {
            for (int i = 0; i < 200; i++)
            {
                lock (_gate)
                {
                    if (Shown >= count)
                        return;
                }

                await Task.Delay(10);
            }

            Assert.Fail($"Fewer than {count} questions were shown.");
        }

        public void AnswerCurrent(AgentApprovalDecision decision)
        {
            TaskCompletionSource<object> answer;

            lock (_gate)
            {
                answer = _open[^1].Answer;
                _open.RemoveAt(_open.Count - 1);
            }

            answer.SetResult(decision);
        }
    }
}
