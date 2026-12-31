using Microsoft.Extensions.DependencyInjection;
using TestSupport;
using TombEditor.ExtensionHosting;
using TombEditor.Extensions;
using TombEditor.Settings;
using TombLib.Extensions;
using TombLib.Extensions.Hosting;
using TombLib.Utils;

namespace TombEditor.Tests.ExtensionHosting;

/// <summary>
/// What Tomb Editor gives to its extensions beside the services of every program.
/// </summary>
[TestClass]
public sealed class EditorExtensionTests
{
    // The folder has a copy of the library, whose types would not fit if the extension got it.
    [TestMethod]
    public async Task AnExtensionGetsTheServicesOfTheEditor()
    {
        using var folder = new ExtensionFolder();
        using var settings = TombEditorSettingsHost.CreateInMemory();
        var level = new TestLevel();
        string library = typeof(IOpenLevel).Assembly.Location;

        string extension = folder.Add("User", """
            using TombEditor.Extensions;

            public sealed class Entry(IOpenLevel level, ILevelHistory history, ILevelBuilds builds, IExtensionMessages messages) : IExtension
            {
                public void Register(IExtensionRegistration registration)
                    => registration.Add(new ExtensionCommand("Run", "Run", _ => Task.CompletedTask) { Unavailable = () => level.FileName });
            }
            """);
        File.Copy(library, Path.Combine(extension, Path.GetFileName(library)));

        var notifications = new RecordedNotifications();
        using ServiceProvider program = new ServiceCollection()
            .AddSingleton(new ExtensionEnvironment(ExtensionFolder.Program, "Tomb Editor", folder.Path, Path.Combine(folder.Path, "Data"), static () => "en") { ProgramLibrary = typeof(IOpenLevel).Assembly })
            .AddSingleton<IExtensionMessages>(new EditorExtensionMessages(notifications))
            .AddSingleton<IExtensionSettings>(new EditorExtensionSettings(settings.Settings))
            .AddSingleton(ExtensionService.Create<IOpenLevel>(level))
            .AddSingleton(ExtensionService.Create<ILevelHistory>(new NoHistory()))
            .AddSingleton(static provider => ExtensionService.CreateForEach<ILevelBuilds>(extension => new LevelBuilds(provider.GetRequiredService<ExtensionNotices>()).For(extension.Name)))
            .AddExtensionHosting()
            .BuildServiceProvider();
        ExtensionHost host = program.GetRequiredService<ExtensionHost>();

        await settings.Settings.SetAsync(ExtensionSettings.TurnedOn, ["test.User"]);
        host.Find();
        await host.StartAsync();

        Assert.AreEqual(0, host.Failures.Count, host.Failures.FirstOrDefault()?.Reason);
        level.FileName = "Another.prj2";
        Assert.AreEqual("Another.prj2", host.Running.Single().Commands.Single().Unavailable!());
    }

    [TestMethod]
    public async Task AnExtensionForBothEditors_RunsItsPartForTombEditor()
    {
        using var folder = new ExtensionFolder();
        using var settings = TombEditorSettingsHost.CreateInMemory();
        string id = folder.AddForBothEditors("Both", SuiteUserData.TombEditor, ExtensionFolder.OneCommand);

        using ServiceProvider program = new ServiceCollection()
            .AddSingleton(new ExtensionEnvironment(SuiteUserData.TombEditor, "Tomb Editor", folder.Path, Path.Combine(folder.Path, "Data"), static () => "en") { ProgramLibrary = typeof(IOpenLevel).Assembly })
            .AddSingleton<IExtensionMessages>(new EditorExtensionMessages(new RecordedNotifications()))
            .AddSingleton<IExtensionSettings>(new EditorExtensionSettings(settings.Settings))
            .AddExtensionHosting()
            .BuildServiceProvider();
        ExtensionHost host = program.GetRequiredService<ExtensionHost>();

        await settings.Settings.SetAsync(ExtensionSettings.TurnedOn, [id]);
        host.Find();
        await host.StartAsync();

        Assert.AreEqual(0, host.Failures.Count, host.Failures.FirstOrDefault()?.Reason);
        Assert.AreEqual("Run", host.Running.Single().Commands.Single().Name);
    }

    [TestMethod]
    public void EveryExtensionHearsOfABuild_AlsoWhenOneFails()
    {
        var notifications = new RecordedNotifications();
        var builds = new LevelBuilds(new(new EditorExtensionMessages(notifications)));
        var level = new BuiltLevel("Level.ten", IsPreview: false);
        BuiltLevel? heard = null;

        builds.For("A").Finished += static _ => throw new InvalidOperationException("No disk.");
        builds.For("B").Finished += async built =>
        {
            await Task.Delay(50);
            heard = built;
        };

        builds.AnnounceFinished(level);

        Assert.AreSame(level, heard);
        Assert.AreEqual(PopupType.Error, notifications.All.Single().Type);
        StringAssert.Contains(notifications.All.Single().Text, "No disk.");
    }

    [TestMethod]
    public void AfterABuild_TheUserNeedNotWaitForAnExtensionThatNeverEnds()
    {
        var builds = new LevelBuilds(new(new EditorExtensionMessages(new RecordedNotifications())));
        using var cancellation = new CancellationTokenSource(TimeSpan.FromMilliseconds(50));

        builds.For("Endless").Finished += static _ => Task.Delay(Timeout.Infinite);

        Assert.ThrowsException<TaskCanceledException>(() => builds.AnnounceFinished(new BuiltLevel("Level.ten", IsPreview: false), cancellation.Token));
    }

    [TestMethod]
    public async Task ABuildOfAnExtension_IsTheCommandOfTheUser_AndEveryoneHearsHowItEnded()
    {
        var program = new BuildProgram();
        var builds = new LevelBuilds(new(new EditorExtensionMessages(new RecordedNotifications())), getCommands: () => program);
        var heard = new List<LevelBuildOutcome>();
        int lines = 0;

        program.Work = fileName =>
        {
            LevelBuildLog log = builds.Begin(fileName, isPreview: false);
            IProgressReporter reporter = log.Follow(new Log());

            reporter.ReportProgress(50.0f, "Rooms");
            reporter.ReportWarn("No sky.");
            builds.End(log, BuildEnd.Done);

            return log.IsRequested;
        };
        builds.For("Other").Ended += outcome =>
        {
            heard.Add(outcome);

            return Task.CompletedTask;
        };

        LevelBuildOutcome own = await builds.For("Own").BuildAsync(new Listener(_ =>
        {
            lines++;
            throw new IOException("No disk.");
        }));

        Assert.AreEqual("BuildLevel", program.Ran.Single());
        Assert.AreEqual((BuildEnd.Done, true, 1), (own.End, own.HasWarnings, lines), "A listener that fails hears no more, and the build goes on.");
        CollectionAssert.AreEqual(new LevelBuildMessage[] { new("Rooms", MessageKind.Information) { Share = 0.5 }, new("No sky.", MessageKind.Warning) }, own.Messages.ToArray());
        Assert.IsFalse(program.Work("Level.ten"), "The next build is the one of the user.");
        Assert.AreEqual(2, heard.Count);

        program.Work = null;
        Assert.AreEqual((BuildEnd.Refused, "Busy."), await EndAsync());

        // What the user starts later is not taken for the build that was refused.
        Assert.IsFalse(builds.Begin("Level.ten", isPreview: false).IsRequested);

        async Task<(BuildEnd, string?)> EndAsync()
        {
            LevelBuildOutcome outcome = await builds.For("Own").BuildAsync();

            return (outcome.End, outcome.Reason);
        }
    }

    [TestMethod]
    public void TheStepsBeforeABuild_WriteIntoItsLogAndCanStopIt()
    {
        var builds = new LevelBuilds(new(new EditorExtensionMessages(new RecordedNotifications())));
        var log = new Log();

        builds.For("Names").AddStep(static run =>
        {
            run.Report($"Wrote the names for {run.FileName}, preview {run.IsPreview}.");

            return Task.CompletedTask;
        });
        builds.For("Broken").AddStep(static _ => throw new IOException("No disk."));
        builds.RunSteps("Level.ten", isPreview: true, log, CancellationToken.None);
        Assert.AreEqual("Names: Wrote the names for Level.ten, preview True.\n! Broken failed before the build: No disk.", string.Join("\n", log.Lines));

        log.Lines.Clear();
        builds.For("Rules").AddStep(static async run =>
        {
            await Task.Yield();
            run.Stop("The level has no secrets.");
        });
        builds.For("Last").AddStep(static run =>
        {
            run.Report("Checked.", MessageKind.Warning);

            return Task.CompletedTask;
        });

        var stopped = Assert.ThrowsException<InvalidOperationException>(() => builds.RunSteps("Level.ten", isPreview: false, log, CancellationToken.None));

        Assert.AreEqual("The build was stopped by Rules.", stopped.Message);
        CollectionAssert.AreEqual(new[] { "! Rules: The level has no secrets.", "! Last: Checked." }, log.Lines.TakeLast(2).ToArray());
        Assert.ThrowsException<OperationCanceledException>(() => builds.RunSteps("Level.ten", isPreview: false, log, new CancellationToken(canceled: true)));
    }

    [TestMethod]
    [Timeout(60000)]
    public void TheUserCanEndABuild_WhoseStepNeverEnds()
    {
        var builds = new LevelBuilds(new(new EditorExtensionMessages(new RecordedNotifications())));
        using var cancellation = new CancellationTokenSource();

        builds.For("Endless").AddStep(_ =>
        {
            cancellation.CancelAfter(20);

            return new TaskCompletionSource().Task;
        });

        try
        {
            builds.RunSteps("Level.ten", isPreview: false, new Log(), cancellation.Token);
            Assert.Fail("The build went on.");
        }
        catch (OperationCanceledException)
        { }
    }

    [TestMethod]
    [Timeout(60000)]
    public async Task TheUserCanEndABuild_WhoseStepKeepsItsThread_AndTheStepIsCutOff()
    {
        var builds = new LevelBuilds(new(new EditorExtensionMessages(new RecordedNotifications())));
        var log = new Log();
        var ended = new TaskCompletionSource();
        using var cancellation = new CancellationTokenSource();
        using var goOn = new ManualResetEventSlim();

        builds.For("Busy").AddStep(run =>
        {
            goOn.Wait();
            run.Report("Late.");
            run.Stop("Too late.");
            ended.SetResult();

            return Task.CompletedTask;
        });

        cancellation.CancelAfter(20);
        Task build = Task.Run(() => builds.RunSteps("Level.ten", isPreview: false, log, cancellation.Token));

        try
        {
            Assert.AreSame(build, await Task.WhenAny(build, Task.Delay(10000)), "The build waits for the step after the user ended it.");
            await Assert.ThrowsExceptionAsync<TaskCanceledException>(() => build);
        }
        finally
        {
            goOn.Set();
        }

        await ended.Task;
        Assert.AreEqual(0, log.Lines.Count);
    }

    [TestMethod]
    public async Task AnExtensionThatFailedToStart_TakesNoPartInABuild()
    {
        using var folder = new ExtensionFolder();
        using var settings = TombEditorSettingsHost.CreateInMemory();
        var notifications = new RecordedNotifications();

        folder.Add("Half", """
            using TombEditor.Extensions;

            public sealed class Entry(ILevelBuilds builds, IExtensionMessages messages) : IExtension
            {
                public void Register(IExtensionRegistration registration)
                {
                    builds.AddStep(run => { run.Stop("My settings were not read."); return Task.CompletedTask; });
                    builds.Finished += async _ => messages.Show("Finished");
                    throw new InvalidOperationException("No luck.");
                }
            }
            """, null, typeof(ILevelBuilds).Assembly.Location);

        using ServiceProvider program = new ServiceCollection()
            .AddSingleton(new ExtensionEnvironment(ExtensionFolder.Program, "Tomb Editor", folder.Path, Path.Combine(folder.Path, "Data"), static () => "en") { ProgramLibrary = typeof(ILevelBuilds).Assembly })
            .AddSingleton<IExtensionMessages>(new EditorExtensionMessages(notifications))
            .AddSingleton<IExtensionSettings>(new EditorExtensionSettings(settings.Settings))
            .AddSingleton<LevelBuilds>()
            .AddSingleton(static provider => ExtensionService.CreateForEach(extension => provider.GetRequiredService<LevelBuilds>().For(extension.Name)))
            .AddExtensionHosting()
            .BuildServiceProvider();
        ExtensionHost host = program.GetRequiredService<ExtensionHost>();
        LevelBuilds builds = program.GetRequiredService<LevelBuilds>();

        await settings.Settings.SetAsync(ExtensionSettings.TurnedOn, ["test.Half"]);
        host.Find();
        await host.StartAsync();
        Assert.AreEqual("No luck.", host.Failures.Single().Reason);

        builds.RunSteps("Level.ten", isPreview: false, new Log(), CancellationToken.None);
        builds.AnnounceFinished(new BuiltLevel("Level.ten", IsPreview: false));
        Assert.AreEqual(0, notifications.All.Count);
    }

    // The giver passes the checks of its users on to the build, and one user fails after it gave its check. A giver that fails itself gives its object to nobody.
    [TestMethod]
    [DataRow("", "Checks: Checked.", "", DisplayName = "The giver runs")]
    [DataRow("throw new InvalidOperationException(\"No luck.\");", "", "Failed", DisplayName = "The giver fails")]
    public async Task OnlyExtensionsThatRun_TakePartInABuild_AlsoThroughAnotherOne(string end, string log, string problem)
    {
        using var folder = new ExtensionFolder();
        using var settings = TombEditorSettingsHost.CreateInMemory();
        string editor = typeof(ILevelBuilds).Assembly.Location;
        string library = Path.Combine(folder.Path, "Checks.Shared.dll");

        ExtensionFolder.Compile(library, "public interface IChecks { void Add(System.Func<TombEditor.Extensions.LevelBuildRun, System.Threading.Tasks.Task> check); }", editor);

        string giver = folder.Add("Checks", $$"""
            using TombEditor.Extensions;

            public sealed class Entry(ILevelBuilds builds) : IExtension, IChecks
            {
                public void Add(Func<LevelBuildRun, Task> check) => builds.AddStep(check);

                public void Register(IExtensionRegistration registration)
                {
                    registration.Share<IChecks>(this);
                    {{end}}
                }
            }
            """, null, editor, library);

        File.Copy(library, Path.Combine(giver, "Checks.Shared.dll"));
        ExtensionFolder.AddToDescription(giver, "\"shares\": \"Checks.Shared.dll\"");

        foreach ((string name, string register) in new[] { ("Good", ""), ("Half", "throw new InvalidOperationException(\"No luck.\");") })
        {
            string user = folder.Add(name, $$"""
                public sealed class Entry(IChecks checks) : IExtension
                {
                    public void Register(IExtensionRegistration registration)
                    {
                        checks.Add(run => { run.Report("Checked."); return Task.CompletedTask; });
                        {{register}}
                    }
                }
                """, null, editor, library);

            ExtensionFolder.AddToDescription(user, "\"uses\": [{ \"id\": \"test.Checks\", \"version\": \"1.2\" }]");
        }

        using ServiceProvider program = new ServiceCollection()
            .AddSingleton(new ExtensionEnvironment(ExtensionFolder.Program, "Tomb Editor", folder.Path, Path.Combine(folder.Path, "Data"), static () => "en") { ProgramLibrary = typeof(ILevelBuilds).Assembly })
            .AddSingleton<IExtensionMessages>(new EditorExtensionMessages(new RecordedNotifications()))
            .AddSingleton<IExtensionSettings>(new EditorExtensionSettings(settings.Settings))
            .AddSingleton<LevelBuilds>()
            .AddSingleton(static provider => ExtensionService.CreateForEach(extension => provider.GetRequiredService<LevelBuilds>().For(extension.Name)))
            .AddExtensionHosting()
            .BuildServiceProvider();
        ExtensionHost host = program.GetRequiredService<ExtensionHost>();
        var lines = new Log();

        await settings.Settings.SetAsync(ExtensionSettings.TurnedOn, ["test.Checks", "test.Good", "test.Half"]);
        host.Find();
        await host.StartAsync();
        program.GetRequiredService<LevelBuilds>().RunSteps("Level.ten", isPreview: false, lines, CancellationToken.None);

        Assert.AreEqual("No luck.", host.Failures.Single().Reason);
        Assert.AreEqual(log, string.Join("\n", lines.Lines));
        Assert.AreEqual(problem, string.Join(", ", host.Links.FindProblems(host.Found.Single(static extension => extension.Name == "Good")).Select(static found => found.Kind)));
    }

    [TestMethod]
    public async Task TheSettingsTellOfNewOptions_WhenTheyAreInForce()
    {
        using var settings = TombEditorSettingsHost.CreateInMemory();
        var extensions = new EditorExtensionSettings(settings.Settings);
        var heard = new List<string>();

        extensions.OptionsChanged += () => heard.Add(string.Join(", ", extensions.Options.Values));

        await settings.Settings.SetAsync(ExtensionSettings.TurnedOn, ["test.Half"]);
        Assert.AreEqual(0, heard.Count);

        await settings.Settings.SetAsync(ExtensionSettings.Options, new Dictionary<string, string> { ["test.Half/Loud"] = "True" });
        Assert.AreEqual("True", string.Join("\n", heard));
    }

    private sealed class BuildProgram : IProgramCommands
    {
        public List<string> Ran { get; } = [];

        public Func<string, bool>? Work { get; set; }

        public IReadOnlyList<ProgramCommand> GetAll()
            => [];

        public Task<CommandOutcome> RunAsync(string id, IReadOnlyDictionary<string, object>? values = null, CancellationToken cancellationToken = default)
        {
            Ran.Add(id);

            if (Work is null)
                return Task.FromResult(new CommandOutcome(CommandOutcomeKind.Unavailable) { Reason = "Busy." });

            Work("Level.ten");

            return Task.FromResult(new CommandOutcome(CommandOutcomeKind.Done));
        }
    }

    private sealed class Listener(Action<LevelBuildMessage> listen) : IProgress<LevelBuildMessage>
    {
        public void Report(LevelBuildMessage value)
            => listen(value);
    }

    private sealed class Log : IProgressReporter
    {
        public List<string> Lines { get; } = [];

        public void ReportWarn(string message)
            => Lines.Add("! " + message);

        public void ReportInfo(string message)
            => Lines.Add(message);

        public void ReportProgress(float progress, string message)
            => Lines.Add(message);

        public void RaiseDialog(IDialogDescription description)
        { }
    }

    private sealed class TestLevel : IOpenLevel
    {
        public event Func<LevelNotice, Task>? Opened { add { } remove { } }

        public event Func<LevelNotice, Task>? Changed { add { } remove { } }

        public event Func<LevelNotice, Task>? Saved { add { } remove { } }

        public string? FileName { get; set; }

        public long Revision => 0;

        public Task<LevelChanges?> GetChangesSinceAsync(long revision, CancellationToken cancellationToken = default)
            => Task.FromResult<LevelChanges?>(null);

        public Task<LevelFileState?> ReadFileStateAsync(CancellationToken cancellationToken = default)
            => Task.FromResult<LevelFileState?>(null);

        public Task<bool> IsOpenElsewhereAsync(string path, CancellationToken cancellationToken = default)
            => Task.FromResult(false);

        public Task<LevelContent?> ReadAsync(CancellationToken cancellationToken = default)
            => Task.FromResult<LevelContent?>(null);

        public Task<LevelObjects?> ReadObjectsAsync(IReadOnlyCollection<ObjectId> objects, CancellationToken cancellationToken = default)
            => Task.FromResult<LevelObjects?>(null);

        public Task<RoomSectors?> ReadSectorsAsync(RoomId room, CancellationToken cancellationToken = default)
            => Task.FromResult<RoomSectors?>(null);

        public Task<DrawnRoom?> ReadDrawnAsync(RoomId room, CancellationToken cancellationToken = default)
            => Task.FromResult<DrawnRoom?>(null);
    }
}
