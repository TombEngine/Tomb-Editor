using Microsoft.Extensions.DependencyInjection;
using System.IO;
using TestSupport;
using TombEditor.Extensions;
using TombEditor.Sessions;
using TombEditor.Tests.Infrastructure;
using TombEditor.Tests.Surfaces;
using TombLib.Extensions;
using TombLib.Extensions.Hosting;
using TombLib.LevelData;
using TombLib.Wad;
using LevelBuilds = TombEditor.ExtensionHosting.LevelBuilds;

namespace TombEditor.Tests.ExtensionHosting;

/// <summary>
/// The builds that an extension starts and hears of, with the command, the window and the compiler of the editor.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class LevelBuildsTests
{
    [TestMethod]
    [Timeout(120000)]
    public void AnExtensionBuildsTheLevel_AndHearsHowItEnded()
        => Run(static work =>
        {
            work.Builds.AddStep(static run =>
            {
                run.Report("The sky is missing.", MessageKind.Warning);

                return Task.CompletedTask;
            });

            var lines = new List<LevelBuildMessage>();
            LevelBuildOutcome outcome = work.Build(new Listener(lines.Add));

            Assert.AreEqual((BuildEnd.Done, null, work.File, false, true), (outcome.End, outcome.Reason, outcome.FileName, outcome.IsPreview, outcome.HasWarnings), string.Join("\n", outcome.Messages));
            Assert.IsTrue(File.Exists(work.File));
            Assert.AreEqual("A: The sky is missing.", outcome.Messages.First(static message => message.Kind == MessageKind.Warning).Text);
            CollectionAssert.AreEqual(outcome.Messages.ToArray(), lines.Where(static line => line.Text.Length > 0).ToArray());
            Assert.IsTrue(lines.Any(static line => line.Share > 0.5));
            Assert.AreSame(outcome, work.Heard.Single());
            Assert.AreEqual(CommandOutcomeKind.Done, work.AfterEnd, "The level can be changed again when the end is told.");
        });

    [TestMethod]
    [Timeout(120000)]
    public void ABuildThatFails_TellsWhy_AndAnExtensionCanEndOne()
        => Run(static work =>
        {
            string? reason = "The key is missing.";
            CancellationTokenSource? cancellation = null;

            work.Builds.AddStep(run =>
            {
                if (reason is not null)
                    run.Stop(reason);

                cancellation?.Cancel();
                return Task.CompletedTask;
            });

            LevelBuildOutcome failed = work.Build(new Listener(static _ => throw new InvalidOperationException("Faulty")));

            Assert.AreEqual((BuildEnd.Failed, "The build was stopped by A."), (failed.End, failed.Reason));
            Assert.IsTrue(failed.Messages.Any(static message => message.Text == "A: The key is missing."));

            reason = null;
            cancellation = new CancellationTokenSource();
            LevelBuildOutcome cancelled = work.Build(cancellationToken: cancellation.Token);

            Assert.AreEqual((BuildEnd.Cancelled, null), (cancelled.End, cancelled.Reason));
            Assert.AreEqual(BuildEnd.Cancelled, work.Build(cancellationToken: cancellation.Token).End, "It ended before it began.");
            CollectionAssert.AreEqual(new[] { failed, cancelled }, work.Heard);
            Assert.IsFalse(File.Exists(work.File));
        });

    [TestMethod]
    [Timeout(120000)]
    public void TheWindowOfABuildThatFails_ClosesByItself_WhenTheExtensionAsksForIt()
        => Run(static work =>
        {
            work.Builds.AddStep(static run =>
            {
                run.Stop("The key is missing.");

                return Task.CompletedTask;
            });

            LevelBuildOutcome outcome = work.Build(options: new LevelBuildOptions { ClosesWhenFailed = true });

            Assert.AreEqual((BuildEnd.Failed, "The build was stopped by A."), (outcome.End, outcome.Reason));
            Assert.IsTrue(outcome.Messages.Any(static message => message.Text == "A: The key is missing."));
            Assert.AreSame(outcome, work.Heard.Single());
            Assert.AreEqual(CommandOutcomeKind.Done, work.AfterEnd);
            CollectionAssert.AreEqual(new[] { "operation 'Build level'" }, work.Windows, "Nobody has closed the window.");

            // The next one is another build, and the user sees why it failed.
            Assert.AreEqual(BuildEnd.Failed, work.Build().End);
            StringAssert.StartsWith(work.Windows[^1], "operation ended: Failed");
        });

    [TestMethod]
    [Timeout(120000)]
    public void AnExtensionAsksForTheFastBuild_AndTheNextOneIsFullAgain()
        => Run(static work =>
        {
            List<bool> steps = [];

            work.Builds.AddStep(run =>
            {
                steps.Add(run.IsPreview && work.Settings.FastMode);

                return Task.CompletedTask;
            });

            LevelBuildOutcome fast = work.Build(options: new LevelBuildOptions { IsPreview = true });

            Assert.AreEqual((BuildEnd.Done, true, false), (fast.End, fast.IsPreview, work.Settings.FastMode), fast.Reason);

            LevelBuildOutcome full = work.Build();

            Assert.AreEqual((BuildEnd.Done, false), (full.End, full.IsPreview), full.Reason);
            CollectionAssert.AreEqual(new[] { true, false }, steps);
        });

    [TestMethod]
    [Timeout(120000)]
    public void ABuildIsRefused_WhileAnotherCommandRuns_AndTheNextOneOfTheUserIsNotTheOneOfTheExtension()
        => Run(static work =>
        {
            LevelBuildOutcome refused;

            using (work.Rig.Workspace.Undo.Bridge.BeginRun("Build level"))
                refused = work.Build();

            Assert.AreEqual((BuildEnd.Refused, "Another command is still running: Build level"), (refused.End, refused.Reason));
            Assert.AreEqual(0, work.Heard.Count);

            work.Settings.GameLevelFilePath = Path.Combine(work.File, "None", "level.ten");
            Assert.AreEqual(BuildEnd.Refused, work.Build().End);
            Assert.AreEqual(0, work.Heard.Count);

            Assert.IsFalse(work.Rig.Provider.GetRequiredService<LevelBuilds>().Begin(work.File, false).IsRequested);
        });

    private static void Run(Action<Work> body)
        => StaUiThread.Run(() =>
        {
            DarkUiTestApplication.Install(System.Windows.Application.Current);

            string folder = Directory.CreateTempSubdirectory("te-extension-build-").FullName;

            try
            {
                using SurfaceRig rig = SurfaceRig.Create();
                var windows = new List<string>();
                using var answers = new DialogAnswers([], windows.Add);

                rig.Provider.GetRequiredService<ExtensionProgram>().AnnounceReady();
                body(new Work(rig, folder, windows));
            }
            finally
            {
                Directory.Delete(folder, recursive: true);
            }
        });

    private sealed class Listener(Action<LevelBuildMessage> listen) : IProgress<LevelBuildMessage>
    {
        public void Report(LevelBuildMessage value)
            => listen(value);
    }

    private sealed class Work
    {
        public Work(SurfaceRig rig, string folder, List<string> windows)
        {
            Windows = windows;

            Level level = Level.CreateSimpleLevel(TRVersion.Game.TombEngine);
            LevelSettings settings = level.Settings;

            CatalogSetup.EnsureLoaded();
            settings.Wads.Add(new ReferencedWad(settings, Path.Combine(Golden.RepositoryRoot, "TombEditor", "Resources", "assets", "Wads", "TombEngine.wad2")));
            Rig = rig;
            File = Path.Combine(folder, "Data", "level.ten");
            Directory.CreateDirectory(Path.Combine(folder, "Data"));
            settings.GameDirectory = folder;
            settings.GameExecutableFilePath = Path.Combine(folder, "TombEngine.exe");
            settings.GameLevelFilePath = File;
            WadSounds.SaveToXml(Path.Combine(folder, "sounds.xml"), new WadSounds([new WadSoundInfo(300) { Name = "SOUND" }]));
            settings.SoundCatalogs.Add(new ReferencedSoundCatalog(settings, Path.Combine(folder, "sounds.xml")));
            settings.SelectedSounds.Add(300);
            rig.Provider.GetRequiredService<ILevelSessionHost>().Open(level);

            Builds = rig.Provider.GetRequiredService<LevelBuilds>().For("A");
            Builds.Ended += async outcome =>
            {
                Heard.Add(outcome);
                AfterEnd = (await rig.Provider.GetRequiredService<IProgramCommands>().RunAsync("AddNewRoom")).Kind;
            };
        }

        public SurfaceRig Rig { get; }

        public LevelSettings Settings => Rig.Provider.GetRequiredService<ILevelSessionHost>().Current!.Level.Settings;

        public string File { get; }

        public ILevelBuilds Builds { get; }

        public List<LevelBuildOutcome> Heard { get; } = [];

        // What the user would have seen of the windows.
        public List<string> Windows { get; }

        public CommandOutcomeKind? AfterEnd { get; private set; }

        public LevelBuildOutcome Build(IProgress<LevelBuildMessage>? progress = null, CancellationToken cancellationToken = default, LevelBuildOptions? options = null)
        {
            Task<LevelBuildOutcome> build = Task.Run(() => options is null ? Builds.BuildAsync(progress, cancellationToken) : Builds.BuildAsync(options, progress, cancellationToken));

            while (!build.IsCompleted)
                SurfaceRig.Pump();

            SurfaceRig.Pump();

            return build.GetAwaiter().GetResult();
        }
    }
}
