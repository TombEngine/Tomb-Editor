using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.Commands;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using TestSupport;
using TombEditor.Commands.LevelBuild;
using TombEditor.Features.Dialogs.Operation;
using TombEditor.LevelBuild;
using TombEditor.Tests.Characterization;
using TombEditor.Tests.Infrastructure;
using TombEditor.Tests.RoomStructureUndo;
using TombLib.LevelData;
using TombLib.LevelData.Analysis.Checks;
using TombLib.Wad;
using TombLib.WPF.Dialogs;
using TombLib.WPF.Services;
using TombLib.WPF.Services.Abstract;
using CommandRunner = TombEditor.Tests.Characterization.CommandRunner;

namespace TombEditor.Tests.Composition;

/// <summary>
/// The Level build group: the claim of the build commands of the File menu, and its commands (<c>level.compile</c>, <c>level.compile-log</c> and <c>level.check</c>) on the fixture level: a compile that cannot start answers the reason of
/// Build level of the menu as data and writes nothing, its log is kept for the log query of the same editor, and the level checks answer their findings with room and sector, filtered and
/// paged; what a compile fills in the level settings is one undo step. The checks themselves are tested in <c>TombLib.Tests</c>.
/// </summary>
[TestClass]
[DoNotParallelize]
public class LevelBuildCommandTests
{
    private static readonly GroupCommandRow[] s_rows =
    [
        new(LevelBuildCommandIds.Compile, CommandKind.Action, "LevelBuild.Compile"),
        new(LevelBuildCommandIds.CompileLog, CommandKind.Query, "LevelBuild.CompileLog"),
        new(LevelBuildCommandIds.Check, CommandKind.Query, "LevelBuild.Check"),
        new(LevelBuildCommandIds.Play, CommandKind.Action, "LevelBuild.Play")
    ];

    [TestMethod]
    public void TheCoresOfTheGroupHaveTheirKindsAndEnglishTexts_AndTheGroupClaimsTheBuildCommandsOfTheFileMenu()
    {
        StaUiThread.Run(() =>
        {
            using var rig = GroupHostRig.Create(null, localized: true);

            GroupCommandRow.Verify(rig.Host, s_rows);
            InteractiveClaim.Verify<LevelBuildCommandContributor>(rig, ["BuildLevel", "BuildAndPlay", "BuildAndPlayPreview"]);
        });
    }

    [TestMethod]
    public void ACompileThatCannotStartAnswersTheReasonOfTheMenu_WritesNothing_AndTheLogQueryOfTheSameEditorReadsIt()
    {
        string missingFolder = Path.Combine(Path.GetTempPath(), "te-level-build-" + Guid.NewGuid().ToString("N"));

        var (before, compile, errors, nothing, reason, steps) = WithFixture(workspace =>
        {
            workspace.Level.Settings.GameLevelFilePath = Path.Combine(missingFolder, "fixture.ten");
            string? expected = LevelBuildServices.GetBuildRefusal(workspace.Level, out _);
            int history = workspace.Undo.Bridge.History.UndoDescriptions.Count;

            using var rig = GroupHostRig.Create(workspace);

            return (
                Run<CompileLogResult>(rig, LevelBuildCommandIds.CompileLog, "{}"),
                Run<CompileLevelResult>(rig, LevelBuildCommandIds.Compile, "{}"),
                Run<CompileLogResult>(rig, LevelBuildCommandIds.CompileLog, "{\"kinds\": [\"error\"]}"),
                Run<CompileLogResult>(rig, LevelBuildCommandIds.CompileLog, "{\"contains\": \"no line has this text\"}"),
                expected,
                workspace.Undo.Bridge.History.UndoDescriptions.Count - history);
        });

        Assert.IsNull(before.Compile, "No compile ran in this editor yet.");
        Assert.AreEqual(0, before.Total);

        Assert.IsNotNull(reason);
        Assert.AreEqual(CompileOutcome.NotStarted, compile.Outcome);
        Assert.AreEqual(reason.Replace('\n', ' '), compile.Errors.Single(), "The reason is the one that Build level of the menu shows, its lines joined.");
        Assert.AreEqual(1, compile.LogLines);
        Assert.AreEqual(Path.Combine(missingFolder, "fixture.ten"), compile.OutputFile);
        Assert.IsNull(compile.Statistics);
        Assert.AreEqual(0, compile.WarningCount);
        Assert.AreEqual(0, compile.Prepared.Count, "Nothing is filled in when the compile does not start.");
        Assert.IsFalse(Directory.Exists(missingFolder), "Nothing was written.");
        Assert.AreEqual(1, compile.Checks.Single(static check => check.Id == LaraCheck.CheckId).Errors, "The fixture has no Lara.");
        Assert.AreEqual(0, steps, "A compile that does not start makes no undo step.");

        Assert.AreEqual(compile.Compile, errors.Compile);
        Assert.AreEqual(CompileOutcome.NotStarted, errors.Outcome);
        Assert.AreEqual((CompileLogKind.Error, compile.Errors[0]), (errors.Lines.Single().Kind, errors.Lines[0].Message));
        Assert.AreEqual(0, nothing.Total);
    }

    [TestMethod]
    public void TheChecksFindTheMissingLara_ThenLaraMissingFromTheWadsAndTheIslandThatNoPortalJoins_FilteredAndPaged()
    {
        // Every check but the two of objects and triggers, which find a lot in the fixture: it has no wad and a trigger of every kind.
        const string Checks = "\"checks\": [\"lara\", \"portals\", \"reachability\", \"untextured\", \"playability\", \"seams\"]";

        var (untextured, everything, noLara, withLara, island, errorsOnly, portalsOnly, firstPage, unknown) = WithFixture(static workspace =>
        {
            LevelCheckResult untexturedResult = Run<LevelCheckResult>(workspace, LevelBuildCommandIds.Check, "{\"checks\": [\"untextured\"]}");

            FaceTextures.Fill(workspace.Level);

            LevelCheckResult everythingResult = Run<LevelCheckResult>(workspace, LevelBuildCommandIds.Check, "{}");
            LevelCheckResult noLaraResult = Run<LevelCheckResult>(workspace, LevelBuildCommandIds.Check, "{" + Checks + "}");

            Room hall = workspace.Level.Rooms[FixtureLevel.HallSlot] ?? throw new InvalidOperationException("The fixture has no hall.");
            hall.AddObject(workspace.Level, new MoveableInstance { WadObjectId = WadMoveableId.Lara, Position = hall.GetFloorMidpointPosition(7, 7) });

            return (
                untexturedResult,
                everythingResult,
                noLaraResult,
                Run<LevelCheckResult>(workspace, LevelBuildCommandIds.Check, "{" + Checks + "}"),
                Run<LevelCheckResult>(workspace, LevelBuildCommandIds.Check, "{" + Checks + ", \"room\": " + FixtureLevel.IslandSlot + "}"),
                Run<LevelCheckResult>(workspace, LevelBuildCommandIds.Check, "{" + Checks + ", \"severity\": \"error\"}"),
                Run<LevelCheckResult>(workspace, LevelBuildCommandIds.Check, "{\"checks\": [\"portals\"]}"),
                Run<LevelCheckResult>(workspace, LevelBuildCommandIds.Check, "{" + Checks + ", \"limit\": 1}"),
                HostRuns.Run(workspace, LevelBuildCommandIds.Check, "{\"checks\": [\"nothing\"]}", asAgent: true));
        });

        // Most faces of the fixture have no texture; with one on every face the check is quiet, as the other results show.
        Assert.IsTrue(untextured.Total > 0);
        Assert.IsTrue(untextured.Findings.All(static finding => finding is { Check: UntexturedCheck.CheckId, Severity: LevelFindingSeverity.Warning, Room: not null }));

        // The fixture's hall has a step beside a wall that splits the wall's edge, so the seams check finds it there and in the flip room of the hall: two warnings after the others.
        LevelFindingEntry start = noLara.Findings.Single(static finding => finding.Check != SeamLevelCheck.CheckId);
        Assert.AreEqual(2, noLara.Findings.Count(static finding => finding.Check == SeamLevelCheck.CheckId));
        Assert.AreEqual((LaraCheck.CheckId, LevelFindingSeverity.Error, (int?)null), (start.Check, start.Severity, start.Room), "No Lara concerns the level as a whole.");
        CollectionAssert.AreEqual(LevelChecks.All.Select(static check => check.Id).ToArray(), everything.Checks.Select(static check => check.Id).ToArray(), "Every check ran.");
        Assert.AreEqual((MissingObjectCheck.CheckId, LevelFindingSeverity.Error, (int?)FixtureLevel.IslandSlot),
            everything.Findings.Where(static finding => finding.Check == MissingObjectCheck.CheckId).Select(static finding => (finding.Check, finding.Severity, finding.Room)).Last(), "No wad has the static of the island.");

        Assert.AreEqual(5, withLara.Total);
        LevelFindingEntry lara = withLara.Findings[0];
        Assert.AreEqual((LaraCheck.CheckId, (int?)FixtureLevel.HallSlot, (int?)7, (int?)7), (lara.Check, lara.Room, lara.X, lara.Z), "The fixture has no wad, so Lara is left out: named at her sector.");
        LevelFindingEntry cutOff = withLara.Findings[1];
        Assert.AreEqual((ReachabilityCheck.CheckId, LevelFindingSeverity.Warning, (int?)FixtureLevel.IslandSlot), (cutOff.Check, cutOff.Severity, cutOff.Room), "The island has no portals; the flip room of the hall goes with the hall.");
        Assert.IsNull(cutOff.X);
        Assert.IsFalse(string.IsNullOrEmpty(cutOff.RoomName));

        LevelFindingEntry upper = withLara.Findings[2];
        Assert.AreEqual((PlayabilityCheck.CheckId, LevelFindingSeverity.Warning, (int?)FixtureLevel.UpperSlot), (upper.Check, upper.Severity, upper.Room),
            "A ceiling portal joins the water of the upper room to the hall, but Lara does not get up into it.");

        Assert.AreEqual(cutOff, island.Findings.Single());
        Assert.AreEqual(lara, errorsOnly.Findings.Single());
        Assert.AreEqual(PortalCheck.CheckId, portalsOnly.Checks.Single().Id);
        Assert.AreEqual(0, portalsOnly.Total, "The portals of the fixture were made the way the editor makes them.");

        Assert.AreEqual(lara, firstPage.Findings.Single());
        Assert.AreEqual((5, 4), (firstPage.Total, firstPage.Remaining));
        Assert.AreNotEqual(noLara.Fingerprint, withLara.Fingerprint);

        Assert.AreEqual(CommandRunOutcome.InvalidArguments, unknown.Outcome);
        StringAssert.Contains(unknown.Message, LevelChecks.All[0].Id, "The refusal lists the checks.");
    }

    [TestMethod]
    public void TheLogOfTheLastCompileAndItsNumberOutliveTheLevel()
    {
        string missing = Path.Combine(Path.GetTempPath(), "te-level-build-" + Guid.NewGuid().ToString("N"), "fixture.ten");

        var (first, kept, second) = WithFixture(workspace =>
        {
            using var rig = GroupHostRig.Create(workspace);

            workspace.Level.Settings.GameLevelFilePath = missing;

            CompileLevelResult first = Run<CompileLevelResult>(rig, LevelBuildCommandIds.Compile, "{}");

            workspace.Open(Level.CreateSimpleLevel());
            workspace.Level.Settings.GameLevelFilePath = missing;

            CompileLogResult kept = Run<CompileLogResult>(rig, LevelBuildCommandIds.CompileLog, "{}");
            CompileLevelResult second = Run<CompileLevelResult>(rig, LevelBuildCommandIds.Compile, "{}");

            return (first, kept, second);
        });

        Assert.AreEqual((1, first.LogLines), (kept.Compile, kept.Lines.Count));
        Assert.AreEqual(2, second.Compile);
    }

    [TestMethod]
    public void PlayRefusesALevelWithoutLaraOrAGameExecutable_AndStartsNoGameWhenTheCompileDoesNotSucceed()
    {
        string folder = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "te-level-play-" + Guid.NewGuid().ToString("N"))).FullName;
        string executable = Path.Combine(folder, "tomb.exe");
        var launcher = new RecordingLauncher();

        File.WriteAllText(executable, string.Empty);

        try
        {
            var (noLara, noExecutable, missingExecutable, notCompiled, fastMode) = WithFixture(workspace =>
            {
                using var rig = GroupHostRig.Create(workspace, configure: services => services.AddCoresWith<ILevelBuildServices, LevelBuildServices>(workspace, launcher));

                CommandRunResult withoutLara = rig.Host.CreateRunner().RunAsync(GroupHostRig.CreateRequest(LevelBuildCommandIds.Play, "{}")).GetAwaiter().GetResult();

                InMemoryWad.AddLara(workspace.Level.Settings);
                FixtureLevel.PlaceLara(workspace.Level);
                workspace.Level.Settings.GameExecutableFilePath = string.Empty;

                CommandRunResult withoutExecutable = rig.Host.CreateRunner().RunAsync(GroupHostRig.CreateRequest(LevelBuildCommandIds.Play, "{}")).GetAwaiter().GetResult();

                workspace.Level.Settings.GameExecutableFilePath = Path.Combine(folder, "missing.exe");

                CommandRunResult missing = rig.Host.CreateRunner().RunAsync(GroupHostRig.CreateRequest(LevelBuildCommandIds.Play, "{}")).GetAwaiter().GetResult();

                workspace.Level.Settings.GameExecutableFilePath = executable;
                workspace.Level.Settings.GameLevelFilePath = Path.Combine(folder, "no-such-folder", "fixture.ten");

                bool before = workspace.Level.Settings.FastMode;
                PlayLevelResult played = Run<PlayLevelResult>(rig, LevelBuildCommandIds.Play, "{\"preview\": true}");

                return (withoutLara, withoutExecutable, missing, played, before == workspace.Level.Settings.FastMode);
            });

            Assert.AreEqual(CommandRunOutcome.Unavailable, noLara.Outcome);
            StringAssert.Contains(noLara.Message, "No Lara found");
            Assert.AreEqual(CommandRunOutcome.Unavailable, noExecutable.Outcome);
            StringAssert.Contains(noExecutable.Message, "gameExecutableFilePath");
            Assert.AreEqual(CommandRunOutcome.Unavailable, missingExecutable.Outcome);
            StringAssert.Contains(missingExecutable.Message, "does not exist");

            Assert.AreEqual(CompileOutcome.NotStarted, notCompiled.Compile.Outcome);
            Assert.IsFalse(notCompiled.Started);
            Assert.AreEqual(executable, notCompiled.Executable);
            Assert.IsNotNull(notCompiled.Error);
            Assert.AreEqual(0, launcher.Launches, "No game starts after a compile that did not succeed.");
            Assert.IsTrue(fastMode, "The fast mode of the preview is set for the compile only.");
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [TestMethod]
    public void WhatACompileFillsInTheLevelSettingsIsOneUndoStep_ThatTheUndoTakesBack()
    {
        string folder = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "te-level-prepare-" + Guid.NewGuid().ToString("N"))).FullName;
        string legacy = Path.Combine(folder, "TombEngine.exe");
        string upgraded = Path.Combine(folder, "Bin", Environment.Is64BitOperatingSystem ? "x64" : "x86", "TombEngine.exe");

        // A game folder of the new layout, which the compile fills in for the executable path of the old layout.
        Directory.CreateDirectory(Path.GetDirectoryName(upgraded)!);
        Directory.CreateDirectory(Path.Combine(folder, "Data"));
        File.WriteAllText(upgraded, string.Empty);

        try
        {
            var (compile, steps, filledIn, undone) = WithFixture(workspace =>
            {
                LevelSettings settings = workspace.Level.Settings;

                settings.GameDirectory = folder;
                settings.GameExecutableFilePath = legacy;
                settings.GameLevelFilePath = Path.Combine(folder, "Data", "fixture.ten");

                int history = workspace.Undo.Bridge.History.UndoDescriptions.Count;

                using var rig = GroupHostRig.Create(workspace);

                CompileLevelResult compiled = Run<CompileLevelResult>(rig, LevelBuildCommandIds.Compile, "{}");
                int made = workspace.Undo.Bridge.History.UndoDescriptions.Count - history;
                string afterCompile = workspace.Level.Settings.MakeAbsolute(workspace.Level.Settings.GameExecutableFilePath);

                rig.Run("edit.undo", null).AssertCompleted();

                return (compiled, made, afterCompile, workspace.Level.Settings.MakeAbsolute(workspace.Level.Settings.GameExecutableFilePath));
            });

            Assert.AreNotEqual(CompileOutcome.NotStarted, compile.Outcome, string.Join(" ", compile.Errors));
            Assert.IsTrue(compile.Prepared.Any(static line => line.Contains("executable path", StringComparison.OrdinalIgnoreCase)), string.Join(" ", compile.Prepared));
            Assert.AreEqual(1, steps, "What the compile filled in is one undo step.");
            Assert.AreEqual(upgraded, filledIn, "The compile upgraded the executable path.");
            Assert.AreEqual(legacy, undone, "The undo takes the filled-in settings back.");
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [TestMethod]
    public void WhatBuildLevelOfTheMenuFillsIn_IsOneUndoStepToo()
    {
        string folder = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "te-level-build-menu-" + Guid.NewGuid().ToString("N"))).FullName;
        string legacy = Path.Combine(folder, "TombEngine.exe");
        string upgraded = Path.Combine(folder, "Bin", Environment.Is64BitOperatingSystem ? "x64" : "x86", "TombEngine.exe");

        Directory.CreateDirectory(Path.GetDirectoryName(upgraded)!);
        Directory.CreateDirectory(Path.Combine(folder, "Data"));
        File.WriteAllText(upgraded, string.Empty);

        try
        {
            StaUiThread.Run(() =>
            {
                // The view of the build is a fake that closes at once, so nothing is compiled.
                using var services = new DialogServiceScope();
                using ServiceProvider provider = new ServiceCollection()
                    .AddDialogHost(static catalog => catalog.Add<OperationDialogWindowViewModel, ClosingView>())
                    .AddSingleton<ILocalizationService>(static _ => new LocalizationService())
                    .AddSingleton(services.Messages)
                    .BuildServiceProvider();

                ServiceLocator.Configure(provider);

                using var scenario = new RoomStructureScenario(TRVersion.Game.TombEngine);
                Workspace workspace = scenario.Workspace;
                LevelSettings settings = workspace.Level.Settings;

                settings.GameDirectory = folder;
                settings.GameExecutableFilePath = legacy;
                settings.GameLevelFilePath = Path.Combine(folder, "Data", "fixture.ten");

                _ = workspace.Get<LevelBuildDialogs>().Build(true, null);

                Assert.AreEqual(1, workspace.Undo.Bridge.History.UndoDescriptions.Count);
                Assert.AreEqual(upgraded, ExecutableOf(workspace));

                workspace.Undo.Undo();

                Assert.AreEqual(legacy, ExecutableOf(workspace));
            });
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [TestMethod]
    public void APreviewPlaySetsTheFastModeForItsCompileOnly_AlsoWhenTheCompileFillsInTheSettings()
    {
        string folder = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "te-level-preview-" + Guid.NewGuid().ToString("N"))).FullName;
        string legacy = Path.Combine(folder, "TombEngine.exe");
        string upgraded = Path.Combine(folder, "Bin", Environment.Is64BitOperatingSystem ? "x64" : "x86", "TombEngine.exe");
        var launcher = new RecordingLauncher();

        // Both layouts exist, so play finds the executable, and the compile still fills in the path of the new layout and so replaces the settings.
        Directory.CreateDirectory(Path.GetDirectoryName(upgraded)!);
        Directory.CreateDirectory(Path.Combine(folder, "Data"));
        File.WriteAllText(legacy, string.Empty);
        File.WriteAllText(upgraded, string.Empty);

        try
        {
            var (played, replaced, fastMode) = WithFixture(workspace =>
            {
                LevelSettings settings = workspace.Level.Settings;

                InMemoryWad.AddLara(settings);
                FixtureLevel.PlaceLara(workspace.Level);
                settings.GameDirectory = folder;
                settings.GameExecutableFilePath = legacy;
                settings.GameLevelFilePath = Path.Combine(folder, "Data", "fixture.ten");
                settings.FastMode = false;

                using var rig = GroupHostRig.Create(workspace, configure: services => services.AddCoresWith<ILevelBuildServices, LevelBuildServices>(workspace, launcher));

                PlayLevelResult result = Run<PlayLevelResult>(rig, LevelBuildCommandIds.Play, "{\"preview\": true}");

                return (result, !ReferenceEquals(settings, workspace.Level.Settings), workspace.Level.Settings.FastMode);
            });

            Assert.AreNotEqual(CompileOutcome.NotStarted, played.Compile.Outcome, string.Join(" ", played.Compile.Errors));
            Assert.IsTrue(replaced, "The compile filled in the settings, so they were replaced: " + string.Join(" ", played.Compile.Prepared));
            Assert.IsFalse(fastMode, "The fast mode of the preview is set for the compile only, on the settings that the compile replaced.");
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    /// <summary>Counts the games it is asked to start and starts none.</summary>
    private sealed class RecordingLauncher : IGameLauncher
    {
        public int Launches { get; private set; }

        public string? Launch(LevelSettings settings)
        {
            Launches++;
            return null;
        }
    }

    private static T Run<T>(GroupHostRig rig, string id, string? argumentsJson)
    {
        CommandRunResult run = rig.Host.CreateRunner().RunAsync(GroupHostRig.CreateRequest(id, argumentsJson)).GetAwaiter().GetResult();

        Assert.AreEqual(CommandRunOutcome.Completed, run.Outcome, id + ": " + run.Message);

        return run.ReadValue<T>()!;
    }

    private static T Run<T>(Workspace workspace, string id, string? argumentsJson)
    {
        CommandRunResult run = HostRuns.Run(workspace, id, argumentsJson, asAgent: true);

        Assert.AreEqual(CommandRunOutcome.Completed, run.Outcome, id + ": " + run.Message);

        return run.ReadValue<T>()!;
    }

    // The view of a dialog that the user closes as soon as it shows.
    private sealed class ClosingView : UserControl
    {
        public ClosingView()
            => Loaded += (_, _) => Dispatcher.BeginInvoke(() => Window.GetWindow(this)?.Close());
    }

    private static string ExecutableOf(Workspace workspace) => workspace.Level.Settings.MakeAbsolute(workspace.Level.Settings.GameExecutableFilePath);

    private static T WithFixture<T>(Func<Workspace, T> body)
    {
        T? value = default;
        var commandCase = new CommandCase("SwitchTool3", string.Empty, Characterization.Selection.InRoom, Action: (workspace, _) => value = body(workspace));
        Exception? failure = CommandRunner.Run(commandCase, static execution => execution.Exception);

        Assert.IsNull(failure, failure?.ToString());

        return value!;
    }
}
