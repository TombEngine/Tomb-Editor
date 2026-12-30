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
    public async Task TheKeysOfAClick_AreThoseBeforeTheValuesAreAskedFor_AndNobodyElsesClick()
    {
        var prompt = new LetGo();
        var heard = new List<HeldKeys>();
        IProgramCommands? commands = null;
        using var program = new Program(
            prompt, null, null, [],
            new ExtensionCommand("Build", "Build", run =>
            {
                heard.Add(run.HeldKeys);

                return Task.CompletedTask;
            }) { Values = [s_steps] },
            new ExtensionCommand("Both", "Both", async _ =>
            {
                prompt.Keys!.Held = HeldKeys.Control;
                await commands!.RunAsync(BuildId);
            }));

        Keyboard keys = prompt.Keys = program.Keys;

        keys.Held = HeldKeys.Shift | HeldKeys.Alt;
        commands = program.Commands;
        await program.Host.RunAsync(new CommandRunRequest(BuildId));
        CollectionAssert.AreEqual(new[] { HeldKeys.Shift | HeldKeys.Alt }, heard);
        Assert.AreEqual(HeldKeys.None, keys.Held);

        await program.Host.RunAsync(new CommandRunRequest("extension.test.a.both"));
        Assert.AreEqual(HeldKeys.None, heard[1], "Another command ran it.");

        keys.Held = HeldKeys.Control;
        await commands.RunAsync(BuildId);
        Assert.AreEqual(HeldKeys.None, heard[2], "An extension ran it outside of a command.");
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
    public async Task ACommandThatTheProgramRefuses_SaysWhy_AndTheOthersRun()
    {
        var activity = new Activity { RefusedCommand = "file.save" };
        using var program = new Program(null, null, activity);

        Register(program, "file.save", static () => { });
        Register(program, "file.open", static () => { });

        Assert.AreEqual(new CommandOutcome(CommandOutcomeKind.Unavailable) { Reason = "Nothing is selected." }, await program.Commands.RunAsync("file.save"));
        Assert.AreEqual(CommandOutcomeKind.Done, (await program.Commands.RunAsync("file.open")).Kind);
    }

    [TestMethod]
    public async Task ACommandThatWasCancelledOrFailed_IsNeverDone()
    {
        using var program = new Program(null);

        Register(program, "a.done", CommandEnd.Done.EndRun);
        Register(program, "a.cancelled", CommandEnd.FromWindow(false).EndRun);
        Register(program, "a.refused", CommandEnd.NotPossible("Select a room first.").EndRun);
        Register(program, "a.failed", CommandEnd.Failed("The disk is full.").EndRun);

        Assert.AreEqual(new CommandOutcome(CommandOutcomeKind.Done), await program.Commands.RunAsync("a.done"));
        Assert.AreEqual(CommandOutcomeKind.Cancelled, (await program.Commands.RunAsync("a.cancelled")).Kind);
        Assert.AreEqual(new CommandOutcome(CommandOutcomeKind.Unavailable) { Reason = "Select a room first." }, await program.Commands.RunAsync("a.refused"));
        Assert.AreEqual(new CommandOutcome(CommandOutcomeKind.Failed) { Reason = "The disk is full." }, await program.Commands.RunAsync("a.failed"));
    }

    [TestMethod]
    public async Task ACommandOfAnExtensionThatFails_IsInTheLogWithItsStamp_AndOneThatIsCancelledIsNot()
    {
        using var program = new Program(null,
            new ExtensionCommand("Save", "Save", static _ => throw new IOException("No disk.")),
            new ExtensionCommand("Stop", "Stop", static _ => throw new OperationCanceledException()));

        Assert.AreEqual(CommandOutcomeKind.Failed, (await program.Commands.RunAsync("extension.test.a.save")).Kind);
        Assert.AreEqual(CommandOutcomeKind.Cancelled, (await program.Commands.RunAsync("extension.test.a.stop")).Kind);

        (string stamp, _, string text) = program.Log.Entries.Single();

        Assert.AreEqual("Extension Test.A", stamp);
        StringAssert.StartsWith(text, "The command \"Save\" failed.\n    System.IO.IOException: No disk.");
    }

    [TestMethod]
    public async Task ACommandOfTheProgram_RunsWithItsValues()
    {
        var got = new List<Arguments>();
        int height = 64;
        using var program = new Program(null, null, null, values: [new ProgramCommandValues("wall.raise", () =>
        [
            new NumberOption("clicks", "Steps", Default: 1, Minimum: 1, Maximum: 8),
            new ChoiceOption("step", "Step height", height.ToString(CultureInfo.InvariantCulture), [new("64", "64"), new("128", "128")]),
            new SwitchOption("smooth", "Smooth")
        ])]);

        program.Host.Register("test", [CommandDescriptor.Create<Arguments, bool>("wall.raise", CommandKind.Action, (arguments, _, _) =>
        {
            got.Add(arguments);

            return Task.FromResult(true);
        }).WithTitle("Raise").WithCategory("Walls")]);

        IProgramCommands commands = program.Commands;

        CollectionAssert.AreEqual(new[] { "clicks", "step", "smooth" }, commands.GetAll().Single().Values.Select(static value => value.Name).ToArray());

        Assert.AreEqual(CommandOutcomeKind.Done, (await commands.RunAsync("wall.raise", new Dictionary<string, object> { ["clicks"] = 3, ["step"] = "128", ["smooth"] = true })).Kind);

        height = 128;
        Assert.AreEqual(CommandOutcomeKind.Done, (await commands.RunAsync("wall.raise", new Dictionary<string, object> { ["clicks"] = 2.0 })).Kind);
        Assert.AreEqual(CommandOutcomeKind.Done, (await commands.RunAsync("wall.raise")).Kind);
        CollectionAssert.AreEqual(new Arguments[] { new(3, "128", true), new(2, "128"), new() }, got);

        await AssertRefusedAsync("The command has no value \"steps\".", ("steps", 3));
        await AssertRefusedAsync("The value \"clicks\" cannot be \"9\".", ("clicks", 9));
        await AssertRefusedAsync("The value \"clicks\" cannot be \"1.5\".", ("clicks", 1.5));
        await AssertRefusedAsync("The value \"clicks\" cannot be \"many\".", ("clicks", "many"));
        await AssertRefusedAsync("The value \"step\" cannot be \"100\".", ("step", "100"));
        Assert.AreEqual(3, got.Count);

        async Task AssertRefusedAsync(string reason, (string Name, object Value) value)
            => Assert.AreEqual(
                new CommandOutcome(CommandOutcomeKind.InvalidValues) { Reason = reason }, await commands.RunAsync("wall.raise", new Dictionary<string, object> { [value.Name] = value.Value }));
    }

    [TestMethod]
    public async Task AValueThatACommandGoesWithout_IsLeftOut()
    {
        var got = new List<Arguments>();
        using var program = new Program(null, null, null, values:
        [
            new ProgramCommandValues("wall.raise", static () => [new NumberOption("clicks", "Steps", Default: 1, Minimum: 1, Maximum: 8), new TextOption("step", "Step height") { Default = "64" }]) { Optional = ["step"] }
        ]);

        program.Host.Register("test", [CommandDescriptor.Create<Arguments, bool>("wall.raise", CommandKind.Action, (arguments, _, _) =>
        {
            got.Add(arguments);

            return Task.FromResult(true);
        }).WithTitle("Raise").WithCategory("Walls")]);

        await program.Commands.RunAsync("wall.raise", new Dictionary<string, object> { ["clicks"] = 2 });
        await program.Commands.RunAsync("wall.raise", new Dictionary<string, object> { ["step"] = "32" });
        CollectionAssert.AreEqual(new Arguments[] { new Arguments() with { Clicks = 2 }, new Arguments() with { Clicks = 1, Step = "32" } }, got);
    }

    [TestMethod]
    public async Task AFileThatACommandNeeds_HasToBeNamed()
    {
        using var program = new Program(null, null, null, values: [new ProgramCommandValues("file.open", static () => [new FileOption("path", "File")])]);
        int opened = 0;

        program.Host.Register("test", [CommandDescriptor.Create<Arguments, bool>("file.open", CommandKind.Action, (_, _, _) => Task.FromResult(++opened > 0)).WithTitle("Open").WithCategory("File")]);

        Assert.AreEqual(
            new CommandOutcome(CommandOutcomeKind.InvalidValues) { Reason = "The value \"path\" cannot be \"\"." }, await program.Commands.RunAsync("file.open", new Dictionary<string, object>()));

        foreach (string path in new[] { "a.txt", Path.Combine("folder", "a.txt"), "." })
            Assert.AreEqual(CommandOutcomeKind.InvalidValues, (await OpenAsync(path)).Kind, path);

        Assert.AreEqual(0, opened);
        Assert.AreEqual(CommandOutcomeKind.Done, (await OpenAsync(Path.Combine(Path.GetTempPath(), "a.txt"))).Kind);

        Task<CommandOutcome> OpenAsync(string path)
            => program.Commands.RunAsync("file.open", new Dictionary<string, object> { ["path"] = path });
    }

    [TestMethod]
    public async Task WhatACommandWritesInTheBackground_IsWaitedForByTheExtensionAlone()
    {
        using var program = new Program(null);
        TaskCompletionSource<CommandEnd> work = new();

        program.Host.Register("test", [CommandDescriptor.CreateWithoutResult("file.export", CommandKind.Action, (_, _) =>
        {
            CommandEnd.InBackground(work.Task).EndRun();

            return Task.CompletedTask;
        }).WithTitle("Export").WithCategory("File")]);

        // The command of the user is over, and the program does all else meanwhile.
        Assert.AreEqual(CommandRunOutcome.Completed, (await program.Host.RunAsync(new CommandRunRequest("file.export"))).Outcome);

        Task<CommandOutcome> written = program.Commands.RunAsync("file.export");
        Task<CommandOutcome> second = program.Commands.RunAsync("file.export");

        Assert.AreEqual(CommandRunOutcome.Completed, (await program.Host.RunAsync(new CommandRunRequest("file.export"))).Outcome);
        await Task.Delay(50);
        Assert.IsFalse(written.IsCompleted || second.IsCompleted);

        work.SetResult(CommandEnd.Done);
        Assert.AreEqual(CommandOutcomeKind.Done, (await written).Kind);
        Assert.AreEqual(CommandOutcomeKind.Done, (await second).Kind);

        work = new();
        work.SetResult(CommandEnd.Failed("The disk is full."));
        Assert.AreEqual(new CommandOutcome(CommandOutcomeKind.Failed) { Reason = "The disk is full." }, await program.Commands.RunAsync("file.export"));

        work = new();
        work.SetResult(CommandEnd.Cancelled);
        Assert.AreEqual(CommandOutcomeKind.Cancelled, (await program.Commands.RunAsync("file.export")).Kind);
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
        Assert.AreEqual(gray, await program.Commands.RunAsync("extension.test.a.gray", new Dictionary<string, object>()), "Values make no difference.");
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

    private static void Register(Program program, string id, Action run)
        => program.Host.Register(id, [CommandDescriptor.CreateWithoutResult(id, CommandKind.Interactive, (_, _) =>
        {
            run();

            return Task.CompletedTask;
        }).WithTitle(id).WithCategory("Test")]);

    private sealed record Arguments(int? Clicks = null, string? Step = null, bool Smooth = false, string? Path = null);

    private sealed class Activity : IProgramActivity
    {
        public string? RefusedCommand { get; init; }

        public string? Reason { get; set; }

        public string? GetBusyReason()
            => Reason;

        public string? GetUnavailableReason(string commandId)
            => commandId == RefusedCommand ? "Nothing is selected." : null;
    }

    private sealed class Keyboard : IHeldKeys
    {
        public HeldKeys Held { get; set; }

        public HeldKeys Read()
            => Held;
    }

    // The user lets go of the keys in the window that asks.
    private sealed class LetGo : ICommandValuePrompt
    {
        public Keyboard? Keys { get; set; }

        public IReadOnlyDictionary<string, object>? Ask(ExtensionCommandEntry entry)
        {
            Keys!.Held = HeldKeys.None;

            return new Dictionary<string, object>();
        }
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
            : this(prompt, windows, activity, [], commands)
        { }

        public Program(
            ICommandValuePrompt? prompt, ICommandProgressWindows? windows, IProgramActivity? activity, IReadOnlyList<ProgramCommandValues> values, params ExtensionCommand[] commands)
        {
            var extension = new RunningExtension(new("Test.A", "A", "1.0", "Someone", string.Empty, "A.dll"), string.Empty, commands, []);

            var extensionCommands = new ExtensionCommands([extension]);

            Host.Register(new ExtensionCommandContributor(extensionCommands, prompt, windows, runs: Runs, program: _rig.Get<ExtensionProgram>(), logs: _rig.Get<ExtensionLogs>(), keys: Keys));
            _rig.Get<ExtensionProgram>().AnnounceReady();
            Commands = new ProgramCommands(
                _rig.Get<ExtensionProgram>(), () => Host, () => extensionCommands, runs: Runs, activity: activity, offersCommand: id => OffersCommand(id), values: values);
        }

        /// <summary>Gets the keyboard, whose keys the test holds.</summary>
        public Keyboard Keys { get; } = new();

        public CommandHost Host { get; } = new();

        public ExtensionRuns Runs { get; } = new();

        public RecordedLog Log => _rig.Log;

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
