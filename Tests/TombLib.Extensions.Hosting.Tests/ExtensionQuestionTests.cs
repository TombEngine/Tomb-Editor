using TestSupport;

namespace TombLib.Extensions.Hosting.Tests;

/// <summary>
/// The questions of the extensions: one at a time over all extensions, never over a window of the program, and gone when they are taken back or the program ends.
/// </summary>
[TestClass]
public sealed class ExtensionQuestionTests
{
    private static readonly Question s_question = new TextQuestion("Which name?");

    [TestMethod]
    public async Task AnAnswerComesBack_WithTheNameOfTheExtensionInTheTitle()
    {
        using var rig = new Rig();

        Task<QuestionOutcome> asked = rig.For("Export").AskAsync(s_question);
        rig.Windows.Open.Single().Answer("Rooms");
        Assert.AreEqual(new QuestionOutcome(OutcomeKind.Done) { Answer = "Rooms" }, await asked);
        Assert.AreEqual(("Export", s_question), (rig.Windows.Shown.Single().Title, rig.Windows.Shown.Single().Question));

        asked = rig.For("Export").AskAsync(s_question);
        rig.Windows.Open.Single().Answer(null);
        Assert.AreEqual(new QuestionOutcome(OutcomeKind.Refused) { Refusal = RefusalKind.Declined }, await asked);

        asked = rig.For("Export").AskAsync(new MessageQuestion("Done."));
        rig.Windows.Open.Single().Answer(string.Empty);
        Assert.AreEqual(new QuestionOutcome(OutcomeKind.Done), await asked);
    }

    [TestMethod]
    [Timeout(30000)]
    public async Task QuestionsOfTwoExtensionsFromAnyThread_ComeOneAtATime()
    {
        using var rig = new Rig();
        Task<QuestionOutcome>[] asked = [.. Enumerable.Range(0, 10).Select(number => Task.Run(() => rig.For(number % 2 == 0 ? "A" : "B").AskAsync(s_question)))];

        for (int i = 0; i < asked.Length; i++)
        {
            while (rig.Windows.Open.Count == 0)
                await Task.Delay(1);

            await Task.Delay(5);
            rig.Windows.Open.Single().Answer("Yes");
        }

        await Task.WhenAll(asked);
        Assert.AreEqual(1, rig.Windows.MostAtOnce);
    }

    [TestMethod]
    public async Task WhileAWindowOfTheProgramIsOpen_TheUserIsNotAsked()
    {
        using var rig = new Rig();
        rig.Windows.BusyReason = "The options are open.";

        Assert.AreEqual(new QuestionOutcome(OutcomeKind.Refused) { Reason = "The options are open.", Refusal = RefusalKind.Busy }, await rig.For("A").AskAsync(s_question));
        Assert.AreEqual(0, rig.Windows.Shown.Count);

        // A window that opens while a question waits for its turn keeps it away too.
        rig.Windows.BusyReason = null;
        Task<QuestionOutcome> first = rig.For("A").AskAsync(s_question);
        Task<QuestionOutcome> second = rig.For("B").AskAsync(s_question);
        rig.Windows.BusyReason = "The options are open.";
        rig.Windows.Open.Single().Answer("Yes");
        Assert.AreEqual(OutcomeKind.Done, (await first).Kind);
        Assert.AreEqual(RefusalKind.Busy, (await second).Refusal);
    }

    [TestMethod]
    [Timeout(30000)]
    public async Task AButtonOfTheOptions_CanAskOverThem_WhileItRuns()
    {
        using var rig = new Rig();
        var buttons = new ExtensionButtons(rig.Program.Get<ExtensionProgram>(), rig.Program.Get<ExtensionRuns>(), rig.Program.Get<ExtensionLogs>(), rig.Windows);
        var end = new TaskCompletionSource();
        Task<QuestionOutcome>? late = null;

        rig.Windows.BusyReason = "The options are open.";
        rig.Windows.Waiting = new object();

        Task<ButtonAnswer?> run = buttons.RunAsync("Test.A", new ButtonOption("pick", "Pick", async _ =>
        {
            late = AskLaterAsync();
            QuestionOutcome outcome = await rig.For("A").AskAsync(s_question);

            return new ButtonAnswer(outcome.Answer ?? "None");
        }), new Dictionary<string, object>(), CancellationToken.None);

        // What does not come from the button still waits for the options.
        Assert.AreEqual(1, rig.Windows.Open.Count);
        Task<QuestionOutcome> other = rig.For("A").AskAsync(s_question);
        rig.Windows.Open.Single().Answer("Yes");
        Assert.AreEqual("Yes", (await run)?.Text);
        Assert.AreEqual(RefusalKind.Busy, (await other).Refusal);

        end.SetResult();
        Assert.AreEqual(RefusalKind.Busy, (await late!).Refusal, "The button has ended.");

        async Task<QuestionOutcome> AskLaterAsync()
        {
            await end.Task;

            return await rig.For("A").AskAsync(s_question);
        }
    }

    [TestMethod]
    [Timeout(30000)]
    public async Task AQuestionComesOverTheWindowOfItsExtension_AndNotOverThatOfAnotherOneWithTheSameName()
    {
        using var rig = new Rig();
        ExtensionManifest owner = Rig.Describe("Export");

        // The window of the extension waits for the user, so nobody else has a turn.
        var end = new TaskCompletionSource<QuestionOutcome>();
        Task<QuestionOutcome> window = rig.Questions.ShowInTurnAsync(owner, (_, _) => end.Task, static (_, _) => new QuestionOutcome(OutcomeKind.Refused), default);

        rig.Questions.SetOwnWindow(owner, new object());

        Task<QuestionOutcome> other = rig.Questions.For(Rig.Describe("Export", "other.Export")).AskAsync(s_question);

        Assert.AreEqual(0, rig.Windows.Open.Count);

        Task<QuestionOutcome> own = rig.For("Export").AskAsync(s_question);

        rig.Windows.Open.Single().Answer("Yes");
        Assert.AreEqual("Yes", (await own).Answer);
        rig.Questions.SetOwnWindow(owner, null);
        end.SetResult(new QuestionOutcome(OutcomeKind.Done));
        await window;

        while (rig.Windows.Open.Count == 0)
            await Task.Delay(1);

        rig.Windows.Open.Single().Answer("No");
        Assert.AreEqual("No", (await other).Answer);
    }

    [TestMethod]
    [Timeout(30000)]
    public async Task AQuestionThatIsTakenBack_LeavesTheTurnToTheNextOne()
    {
        using var rig = new Rig();
        using var shown = new CancellationTokenSource();
        using var waiting = new CancellationTokenSource();

        Task<QuestionOutcome> first = rig.For("A").AskAsync(s_question, shown.Token);
        Task<QuestionOutcome> second = rig.For("A").AskAsync(s_question, waiting.Token);
        Task<QuestionOutcome> third = rig.For("B").AskAsync(s_question);

        waiting.Cancel();
        await AssertCancelledAsync(() => second);
        shown.Cancel();
        await AssertCancelledAsync(() => first);

        while (rig.Windows.Open.Count == 0)
            await Task.Delay(1);

        rig.Windows.Open.Single().Answer("Yes");
        Assert.AreEqual("Yes", (await third).Answer);
        Assert.AreEqual(2, rig.Windows.Shown.Count);
    }

    [TestMethod]
    [Timeout(30000)]
    public async Task TheEndOfTheProgram_TakesEveryQuestionBack()
    {
        using var rig = new Rig();
        Task<QuestionOutcome> first = rig.For("A").AskAsync(s_question);
        Task<QuestionOutcome> second = rig.For("B").AskAsync(s_question);

        await rig.Program.Get<ExtensionProgram>().EndAsync();

        await AssertCancelledAsync(() => first);
        await AssertCancelledAsync(() => second);
        Assert.AreEqual(0, rig.Windows.Open.Count);
        await AssertCancelledAsync(() => rig.For("A").AskAsync(s_question));
    }

    [TestMethod]
    public void AQuestionThatMakesNoSense_IsRefusedBeforeAnythingIsShown()
    {
        using var rig = new Rig();
        OptionChoice[] five = [.. Enumerable.Range(0, 5).Select(static number => new OptionChoice($"{number}", $"Answer {number}"))];

        Question[] questions =
        [
            new TextQuestion(" "),
            new AnswerQuestion("Which?", []),
            new AnswerQuestion("Which?", five),
            new AnswerQuestion("Which?", [new("a", " ")]),
            new ChoiceQuestion("Which?", [new("a", "A"), new("a", "B")]),
            new ChoiceQuestion("Which?", five) { Suggested = "9" }
        ];

        foreach (Question question in questions)
            Assert.ThrowsException<ArgumentException>(() => { _ = rig.For("A").AskAsync(question); }, question.ToString());

        Assert.AreEqual(0, rig.Windows.Shown.Count);
    }

    [TestMethod]
    public async Task AProgramWithoutWindows_AsksNothing()
    {
        using var rig = new ExtensionRig();

        Assert.AreEqual(RefusalKind.NotPossible, (await rig.Get<ExtensionQuestions>().For(new ExtensionManifest("test.A", "A", "1.0", "Someone", string.Empty, "A.dll")).AskAsync(s_question)).Refusal);
    }

    // The kind of the exception depends on whether the question had its turn.
    private static async Task AssertCancelledAsync(Func<Task> action)
    {
        try
        {
            await action();
        }
        catch (OperationCanceledException)
        {
            return;
        }

        Assert.Fail("It was not cancelled.");
    }

    private sealed class Rig : IDisposable
    {
        public Rig()
            => Questions = new ExtensionQuestions(Program.Get<ExtensionProgram>(), Program.Get<ExtensionRuns>(), Windows);

        public ExtensionRig Program { get; } = new();

        public RecordedWindows Windows { get; } = new();

        public ExtensionQuestions Questions { get; }

        public static ExtensionManifest Describe(string name, string? id = null)
            => new(id ?? "test." + name, name, "1.0", "Someone", string.Empty, name + ".dll");

        public IExtensionQuestions For(string name)
            => Questions.For(Describe(name));

        public void Dispose()
            => Program.Dispose();
    }

    private sealed class RecordedWindows : IQuestionWindows
    {
        private readonly object _lock = new();
        private readonly List<Window> _open = [];

        public string? BusyReason { get; set; }

        public List<Window> Shown { get; } = [];

        public int MostAtOnce { get; private set; }

        public IReadOnlyList<Window> Open
        {
            get
            {
                lock (_lock)
                    return [.. _open];
            }
        }

        public object? Waiting { get; set; }

        public object? GetWaitingWindow()
            => Waiting;

        public string? GetBusyReason(object? window)
            => window is not null && window == Waiting ? null : BusyReason;

        public async Task<string?> ShowAsync(string title, Question question, object? over, CancellationToken cancellationToken)
        {
            var window = new Window(title, question, new TaskCompletionSource<string?>(TaskCreationOptions.RunContinuationsAsynchronously));

            lock (_lock)
            {
                Shown.Add(window);
                _open.Add(window);
                MostAtOnce = Math.Max(MostAtOnce, _open.Count);
            }

            using CancellationTokenRegistration registration = cancellationToken.Register(() => window.Result.TrySetCanceled(cancellationToken));

            try
            {
                return await window.Result.Task;
            }
            finally
            {
                lock (_lock)
                    _open.Remove(window);
            }
        }
    }

    private sealed record Window(string Title, Question Question, TaskCompletionSource<string?> Result)
    {
        public void Answer(string? answer)
            => Result.SetResult(answer);
    }
}
