using Nickelony.Toolkit.Commands;
using System.Globalization;
using TombLib.Workbench.Commands;

namespace TombLib.Extensions.Hosting.Tests;

/// <summary>
/// What a command of an extension gets for a run and answers, and how extensions run the commands of the program.
/// </summary>
[TestClass]
public sealed class ExtensionCommandRunTests
{
    private const string BuildId = "extension.test.a.build";

    private static readonly NumberOption s_steps = new("steps", "Steps", Default: 4, Minimum: 1, Maximum: 9);
    private static readonly SwitchOption s_mirrored = new("mirrored", "Mirrored");

    private static readonly ExtensionCommand s_build = new("Build", "Build", static run =>
    {
        run.Answer = string.Create(CultureInfo.InvariantCulture, $"{run.Get(s_steps)} {run.Get(s_mirrored)}");

        return Task.CompletedTask;
    })
    {
        Values = [s_steps, s_mirrored]
    };

    [TestMethod]
    public async Task ACancelledRun_CancelsTheTokenThatTheCommandGot()
    {
        using var cancellation = new CancellationTokenSource();
        var started = new TaskCompletionSource();
        using var program = new Program(null, new ExtensionCommand("Wait", "Wait", async run =>
        {
            started.SetResult();
            await Task.Delay(Timeout.Infinite, run.CancellationToken);
        }));

        Task<CommandRunResult> run = program.Host.RunAsync(new CommandRunRequest("extension.test.a.wait"), cancellation.Token);
        await started.Task;
        cancellation.Cancel();

        Assert.AreEqual(CommandRunOutcome.Canceled, (await run).Outcome);
    }

    // Such as the work before a build, which can run a command of its own extension that runs one of the program.
    [TestMethod]
    public async Task WhenTheProgramEnds_TheCommandsThatRunAreCancelled()
    {
        var command = new ExtensionCommand("Wait", "Wait", static run => Task.Delay(Timeout.Infinite, run.CancellationToken));
        using var program = new Program(null, command);

        Task<CommandOutcome> run = program.Commands.RunAsync("extension.test.a.wait");
        Assert.IsFalse(run.IsCompleted);

        await program.EndAsync();

        Assert.AreEqual(CommandOutcomeKind.Cancelled, (await run).Kind);
    }

    [TestMethod]
    public async Task WorkThatMayOnlyRead_RunsNoCommandOfTheProgram()
    {
        int saved = 0;
        IProgramCommands? commands = null;
        using var program = new Program(null, new ExtensionCommand("Save", "Save", async run => run.Answer = (await commands!.RunAsync("file.save")).Kind.ToString()));

        commands = program.Commands;
        program.Host.Register("test", [CommandDescriptor.CreateWithoutResult("file.save", CommandKind.Action, (_, _) => { saved++; return Task.CompletedTask; }).WithTitle("Save").WithCategory("File")]);

        using (program.Runs.BeginReadOnly("Work before a build"))
            Assert.AreEqual("Unavailable", (await commands.RunAsync("extension.test.a.save")).Answer);

        Assert.AreEqual(0, saved);
        Assert.AreEqual("Done", (await commands.RunAsync("extension.test.a.save")).Answer);
        Assert.AreEqual(1, saved);
    }

    [TestMethod]
    public async Task WhileTheProgramIsBusy_ItsCommandsSayWhy()
    {
        int saved = 0;
        var activity = new Activity();
        IProgramCommands? commands = null;
        using var program = new Program(null, null, activity, new ExtensionCommand("Save", "Save", async run =>
        {
            CommandOutcome outcome = await commands!.RunAsync("file.save");
            run.Answer = $"{outcome.Kind}: {outcome.Reason}";
        }));

        commands = program.Commands;
        program.Host.Register("test", [CommandDescriptor.CreateWithoutResult("file.save", CommandKind.Action, (_, _) => { saved++; return Task.CompletedTask; }).WithTitle("Save").WithCategory("File")]);

        activity.Reason = "The level is built.";
        Assert.AreEqual(new CommandOutcome(CommandOutcomeKind.Unavailable) { Reason = "The level is built." }, await commands.RunAsync("file.save"));
        Assert.AreEqual("Unavailable: The level is built.", (await commands.RunAsync("extension.test.a.save")).Answer);
        Assert.AreEqual(0, saved);

        activity.Reason = null;
        Assert.AreEqual("Done: ", (await commands.RunAsync("extension.test.a.save")).Answer);
        Assert.AreEqual(1, saved);
    }

    [TestMethod]
    public async Task WhatACommandLeavesBehind_MayOnlyRead_AsLongAsTheWorkThatRanIt()
    {
        IProgramCommands? commands = null;
        TaskCompletionSource goOn = new();
        Task<CommandOutcome>? left = null;
        using var program = new Program(null, new ExtensionCommand("Leave", "Leave", _ => { left = SaveLaterAsync(); return Task.CompletedTask; }));

        commands = program.Commands;
        program.Host.Register("test", [CommandDescriptor.CreateWithoutResult("file.save", CommandKind.Action, (_, _) => Task.CompletedTask).WithTitle("Save").WithCategory("File")]);

        using (program.Runs.BeginReadOnly("Work before a build"))
        {
            await commands.RunAsync("extension.test.a.leave");
            goOn.SetResult();
            Assert.AreEqual(CommandOutcomeKind.Unavailable, (await left!).Kind);

            goOn = new();
            await commands.RunAsync("extension.test.a.leave");
        }

        goOn.SetResult();
        Assert.AreEqual(CommandOutcomeKind.Done, (await left!).Kind);

        async Task<CommandOutcome> SaveLaterAsync()
        {
            await goOn.Task;

            return await commands!.RunAsync("file.save");
        }
    }

    [TestMethod]
    public async Task ACommandWithValues_AsksTheUserOnlyWhenItGetsNone()
    {
        var prompt = new Prompt(new Dictionary<string, object> { ["steps"] = 7.0 });
        using var program = new Program(prompt, s_build);

        Assert.AreEqual(new CommandOutcome(CommandOutcomeKind.Done) { Answer = "7 False" }, await program.Commands.RunAsync(BuildId));
        Assert.AreEqual(1, prompt.Count);

        Assert.AreEqual("4 True", (await program.Commands.RunAsync(BuildId, new Dictionary<string, object> { ["mirrored"] = true })).Answer);
        Assert.AreEqual("4 False", (await program.Commands.RunAsync(BuildId, new Dictionary<string, object>())).Answer);
        Assert.AreEqual(1, prompt.Count);
    }

    [TestMethod]
    public async Task TheIdOfACommandIsInLowerCase_AndIsFoundInAnyCase()
    {
        using var program = new Program(null, s_build);

        Assert.AreEqual(BuildId, program.Commands.GetAll().Single().Id);
        Assert.AreEqual("4 True", (await program.Commands.RunAsync("Extension.TEST.a.Build", new Dictionary<string, object> { ["mirrored"] = true })).Answer);
        Assert.AreEqual(CommandOutcomeKind.NotFound, (await program.Commands.RunAsync("Extension.TEST.b.Build")).Kind);
    }

    [TestMethod]
    public async Task ACommandGetsACheckListFromAnotherExtension()
    {
        CheckListEntry[] kinds = [new("moveables", "Moveables"), new("statics", "Statics")];
        var exported = new CheckListOption("exported", "Objects to export", () => kinds);
        using var program = new Program(null, new ExtensionCommand("Export", "Export", run =>
        {
            run.Answer = string.Join(", ", kinds.Where(run.Get(exported).IsChecked).Select(static entry => entry.Name));

            return Task.CompletedTask;
        })
        {
            Values = [exported]
        });

        var values = new Dictionary<string, object> { ["exported"] = new CheckListValue(new Dictionary<string, bool> { ["moveables"] = false }) };

        Assert.AreEqual("statics", (await program.Commands.RunAsync("extension.test.a.export", values)).Answer);
    }

    [TestMethod]
    public async Task WhenTheUserCancelsTheValues_TheCommandDoesNotRun()
    {
        using var program = new Program(new Prompt(null), s_build);

        CommandOutcome outcome = await program.Commands.RunAsync(BuildId);

        Assert.AreEqual((CommandOutcomeKind.Cancelled, null), (outcome.Kind, outcome.Answer));
        Assert.AreEqual(CommandRunOutcome.Completed, (await program.Host.RunAsync(new CommandRunRequest(BuildId))).Outcome, "The program tells the user of a run that failed, and this one did not.");
    }

    [TestMethod]
    public async Task ACommandThatTheUserCancelledInsideOfIt_IsNoFailure()
    {
        using var program = new Program(null, new ExtensionCommand("Ask", "Ask", static _ => throw new OperationCanceledException()));

        Assert.AreEqual(CommandOutcomeKind.Cancelled, (await program.Commands.RunAsync("extension.test.a.ask")).Kind);
    }

    // The host reports a run that failed to the user, and one that was unavailable not, so a command of the program ends like this when the user cancels its dialog.
    [TestMethod]
    public async Task ACommandOfTheProgramThatTheUserCancelled_IsCancelled()
    {
        using var program = new Program(null, s_build);

        program.Host.Register("test", [CommandDescriptor.CreateWithoutResult("file.saveAs", CommandKind.Interactive, static (_, _) => throw new CommandUnavailableException("Not saved.", new OperationCanceledException())).WithTitle("Save As")]);

        Assert.AreEqual(new CommandOutcome(CommandOutcomeKind.Cancelled) { Reason = "Not saved." }, await program.Commands.RunAsync("file.saveAs"));
        Assert.AreEqual(CommandRunOutcome.Unavailable, (await program.Host.RunAsync(new CommandRunRequest("file.saveAs"))).Outcome);
    }

    [TestMethod]
    [DataRow("steps", 10)]
    [DataRow("steps", "many")]
    [DataRow("mirrored", 1)]
    [DataRow("other", 1)]
    public async Task AValueThatTheCommandCannotHave_IsRefused(string name, object value)
    {
        using var program = new Program(null, s_build);

        CommandOutcome outcome = await program.Commands.RunAsync(BuildId, new Dictionary<string, object> { [name] = value });

        Assert.AreEqual(CommandOutcomeKind.InvalidValues, outcome.Kind);
        StringAssert.Contains(outcome.Reason, name);
    }

    [TestMethod]
    public async Task AnExtensionRunsTheCommandsOfTheProgram_AndHearsHowTheyEnded()
    {
        int saved = 0;
        int shown = 0;
        using var program = new Program(null,
            new ExtensionCommand("Fail", "Fail", static _ => throw new InvalidOperationException("It broke.")),
            new ExtensionCommand("Gray", "Gray", static _ => Task.CompletedTask) { Unavailable = static () => "Nothing is selected." });

        program.Host.Register("test", [CommandDescriptor.CreateWithoutResult("file.save", CommandKind.Action, (_, _) => { saved++; return Task.CompletedTask; }).WithTitle("Save").WithCategory("File")]);
        program.Host.CommandRunCompleted += (_, _) => shown++;

        Assert.IsTrue(program.Commands.GetAll().Contains(new ProgramCommand("file.save", "Save", "File", string.Empty)));
        CollectionAssert.Contains(program.Commands.GetAll().Select(static command => command.Id).ToArray(), "extension.test.a.fail");

        Assert.AreEqual(new CommandOutcome(CommandOutcomeKind.Done), await program.Commands.RunAsync("file.save"));
        Assert.AreEqual(1, saved);
        Assert.AreEqual(CommandOutcomeKind.InvalidValues, (await program.Commands.RunAsync("file.save", new Dictionary<string, object> { ["name"] = "a" })).Kind);
        Assert.AreEqual(CommandOutcomeKind.NotFound, (await program.Commands.RunAsync("file.other")).Kind);

        CommandOutcome failed = await program.Commands.RunAsync("extension.test.a.fail");
        Assert.AreEqual((CommandOutcomeKind.Failed, "It broke."), (failed.Kind, failed.Reason));

        CommandOutcome gray = await program.Commands.RunAsync("extension.test.a.gray");
        Assert.AreEqual((CommandOutcomeKind.Unavailable, "Nothing is selected."), (gray.Kind, gray.Reason));
        Assert.AreEqual(0, shown, "The program shows the user the failures of the runs that it hears of.");
    }

    [TestMethod]
    public async Task TheListOfTheCommands_SaysWhichValuesEachTakes()
    {
        using var program = new Program(null, s_build, new ExtensionCommand("Plain", "Plain", static _ => Task.CompletedTask));
        program.Host.Register("test", [CommandDescriptor.CreateWithoutResult("file.save", CommandKind.Action, static (_, _) => Task.CompletedTask).WithTitle("Save").WithCategory("File")]);

        Dictionary<string, IReadOnlyList<ExtensionOption>> values = program.Commands.GetAll().ToDictionary(static command => command.Id, static command => command.Values);

        CollectionAssert.AreEqual(new ExtensionOption[] { s_steps, s_mirrored }, values[BuildId].ToArray());
        Assert.AreEqual(0, values["extension.test.a.plain"].Count + values["file.save"].Count);

        // A caller that knows nothing of the command gives a value to each switch and leaves the others at their defaults.
        Dictionary<string, object> chosen = values[BuildId].OfType<SwitchOption>().ToDictionary(static option => option.Name, static option => (object)!option.Default);

        Assert.AreEqual("4 True", (await program.Commands.RunAsync(BuildId, chosen)).Answer);
    }

    [TestMethod]
    public void TheListOfTheCommands_HasTheValuesOfEachKind()
    {
        ExtensionOption[] options =
        [
            s_steps, s_mirrored, new TextOption("text", "Text"), new ChoiceOption("side", "Side", "a", [new("a", "Left"), new("b", "Right")]),
            new CheckListOption("rooms", "Rooms", static () => [new("hall", "Hall")]), new FileOption("file", "File") { EnabledBy = s_mirrored }
        ];
        using var program = new Program(null, new ExtensionCommand("All", "All", static _ => Task.CompletedTask) { Values = options });

        CollectionAssert.AreEqual(options, program.Commands.GetAll().Single().Values.ToArray());
    }

    [TestMethod]
    public async Task ACommandCanRunAnother_ButNotItselfAgain()
    {
        IProgramCommands? commands = null;
        var kinds = new List<CommandOutcomeKind>();
        using var program = new Program(null, s_build, new ExtensionCommand("Macro", "Macro", async run =>
        {
            kinds.Add((await commands!.RunAsync(BuildId, new Dictionary<string, object>(), run.CancellationToken)).Kind);
            kinds.Add((await commands.RunAsync("extension.test.a.macro", null, run.CancellationToken)).Kind);
        }));

        commands = program.Commands;

        Assert.AreEqual(CommandOutcomeKind.Done, (await commands.RunAsync("extension.test.a.macro")).Kind);
        CollectionAssert.AreEqual(new[] { CommandOutcomeKind.Done, CommandOutcomeKind.Unavailable }, kinds);
    }

    [TestMethod]
    public async Task TheWindowOfTheProgress_CancelsTheRunAndClosesWithIt()
    {
        var windows = new ProgressWindows();
        using var program = new Program(null, windows, new ExtensionCommand("Long", "Long", async run =>
        {
            run.Progress.Report(new CommandProgress("First", 0.5));
            windows.Cancel!();
            await Task.Delay(Timeout.Infinite, run.CancellationToken);
        }));

        CommandOutcome outcome = await program.Commands.RunAsync("extension.test.a.long");

        Assert.AreEqual(CommandOutcomeKind.Cancelled, outcome.Kind);
        Assert.AreEqual("First 0.5, closed", string.Join(", ", windows.Heard));
    }

    [TestMethod]
    public async Task ACommandThatTheProgramDoesNotOffer_IsNeitherListedNorRun()
    {
        var ran = new List<string>();
        using var program = new Program(null, s_build) { OffersCommand = static id => id != "program.part" };

        program.Host.Register("program", [Create("program.whole"), Create("program.part")]);

        CollectionAssert.AreEquivalent(new[] { BuildId, "program.whole" }, program.Commands.GetAll().Select(static command => command.Id).ToArray());
        Assert.AreEqual(CommandOutcomeKind.Done, (await program.Commands.RunAsync("program.whole")).Kind);
        Assert.AreEqual(CommandOutcomeKind.NotFound, (await program.Commands.RunAsync("program.part")).Kind);
        CollectionAssert.AreEqual(new[] { "program.whole" }, ran);

        CommandDescriptor Create(string id)
            => CommandDescriptor.CreateWithoutResult(id, CommandKind.Action, (_, _) => { ran.Add(id); return Task.CompletedTask; }).WithTitle(id);
    }

    [TestMethod]
    public void BeforeTheProgramIsReady_ThereAreNoCommands()
    {
        using var rig = new ExtensionRig();

        Assert.ThrowsException<InvalidOperationException>(() => rig.Get<IProgramCommands>().GetAll());
    }

    private sealed class Prompt(IReadOnlyDictionary<string, object>? values) : ICommandValuePrompt
    {
        public int Count { get; private set; }

        public IReadOnlyDictionary<string, object>? Ask(ExtensionCommandEntry entry)
        {
            Count++;

            return values;
        }
    }

    private sealed class ProgressWindows : ICommandProgressWindows, ICommandProgressWindow
    {
        public Action? Cancel { get; private set; }

        public List<string> Heard { get; } = [];

        public ICommandProgressWindow Begin(ExtensionCommandEntry entry, Action cancel)
        {
            Cancel = cancel;

            return this;
        }

        public void Report(CommandProgress value)
            => Heard.Add(string.Create(CultureInfo.InvariantCulture, $"{value.Text} {value.Share}"));

        public void Dispose()
            => Heard.Add("closed");
    }

    private sealed class Activity : IProgramActivity
    {
        public string? Reason { get; set; }

        public string? GetBusyReason()
            => Reason;
    }

    /// <summary>A program that is ready, with one extension.</summary>
    private sealed class Program : IDisposable
    {
        private readonly ExtensionRig _rig = new();

        public Program(ICommandValuePrompt? prompt, params ExtensionCommand[] commands)
            : this(prompt, null, commands)
        { }

        public Program(ICommandValuePrompt? prompt, ICommandProgressWindows? windows, params ExtensionCommand[] commands)
            : this(prompt, windows, null, commands)
        { }

        public Program(ICommandValuePrompt? prompt, ICommandProgressWindows? windows, IProgramActivity? activity, params ExtensionCommand[] commands)
        {
            var extension = new RunningExtension(new("Test.A", "A", "1.0", "Someone", string.Empty, "A.dll"), string.Empty, commands, []);

            var extensionCommands = new ExtensionCommands([extension]);

            Host.Register(new ExtensionCommandContributor(extensionCommands, prompt, windows, runs: Runs, program: _rig.Get<ExtensionProgram>()));
            _rig.Get<ExtensionProgram>().AnnounceReady();
            Commands = new ProgramCommands(
                _rig.Get<ExtensionProgram>(), () => Host, () => extensionCommands, runs: Runs, activity: activity, offersCommand: id => OffersCommand(id));
        }

        public CommandHost Host { get; } = new();

        public ExtensionRuns Runs { get; } = new();

        public IProgramCommands Commands { get; }

        public Func<string, bool> OffersCommand { get; init; } = static _ => true;

        public Task EndAsync()
            => _rig.Get<ExtensionProgram>().EndAsync();

        public void Dispose()
        {
            Host.Dispose();
            _rig.Dispose();
        }
    }
}
