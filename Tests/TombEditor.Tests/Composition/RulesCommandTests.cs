using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.Commands;
using TestSupport;
using TombEditor.Commands;
using TombEditor.Commands.Rules;
using TombEditor.Commands.Spatial;
using TombEditor.Tests.Characterization;
using TombEditor.Tests.Infrastructure;
using TombLib.LevelData;
using TombLib.LevelData.Analysis.Spatial;

namespace TombEditor.Tests.Composition;

/// <summary>
/// The Rules command group: <c>rules.get</c> answers the movement limits of the level and the moves and limits of its engine, <c>rules.set-movement</c> and
/// <c>rules.reset-movement</c> change the level setting as one undo step that undo and redo restore, the spatial queries follow the setting, and bad values,
/// a crawl height for an engine without crawling and an empty change are refused without a change.
/// </summary>
[TestClass]
[DoNotParallelize]
public class RulesCommandTests
{
    private static readonly GroupCommandRow[] s_rows =
    [
        new(RulesCommandIds.Get, CommandKind.Query, "Rules.Get"),
        new(RulesCommandIds.SetMovement, CommandKind.Action, "Rules.SetMovement"),
        new(RulesCommandIds.ResetMovement, CommandKind.Action, "Rules.ResetMovement"),
        new(RulesCommandIds.SetOnlySquares, CommandKind.Action, "Rules.SetOnlySquares")
    ];

    // The take-off and the target of a running jump over one open sector of the hall, which the default limits land.
    private const string HallJump = "{\"from\": {\"room\": 0, \"x\": 1, \"z\": 7}, \"to\": {\"room\": 0, \"x\": 1, \"z\": 5}}";

    [TestMethod]
    public void TheCoresHaveTheirKindsAndEnglishTexts_AndTheGroupClaimsNoInteractiveCommand()
    {
        StaUiThread.Run(() =>
        {
            using var rig = GroupHostRig.Create(null, localized: true);

            GroupCommandRow.Verify(rig.Host, s_rows);
            Assert.AreEqual(0, rig.Services.GetServices<ICommandGroup>().OfType<RulesCommandContributor>().Single().ClaimedIds.Count);
        });
    }

    [TestMethod]
    public void TheRulesOfALevelGiveTheMovementLimitsAndTheLimitsOfItsEngine()
    {
        WithRig(rig =>
        {
            RulesAnswer rules = rig.Read<RulesAnswer>(RulesCommandIds.Get);

            Assert.AreEqual(TRVersion.Game.TombEngine, rules.Engine);
            Assert.IsTrue(rules.MovementIsDefault);
            Assert.AreEqual(rules.DefaultMovement, rules.Movement);
            Assert.IsTrue(rules.Moves.Crawl);
            Assert.IsNotNull(rules.Movement.CrawlHeight);
            Assert.AreEqual(1, rules.HeightGrain, "TombEngine collides at any height.");
            Assert.AreEqual(new EngineDiagonalSteps(Uneven: true, Crossing: true), rules.DiagonalSteps);
            Assert.AreEqual((954, 1824), (rules.Jumps.Up.Rise, rules.Jumps.Up.ClearCeiling));
            Assert.IsNull(rules.Limits.RoomSize, "TombEngine has no room size limit.");
            Assert.AreEqual(Level.MaxNumberOfRooms, rules.Limits.RoomCount);
            Assert.AreEqual(rules.Fingerprint, rig.Read<RulesAnswer>(RulesCommandIds.Get).Fingerprint, "An unchanged level reads the same.");
        });

        WithRig(rig =>
        {
            RulesAnswer rules = rig.Read<RulesAnswer>(RulesCommandIds.Get);

            Assert.IsFalse(rules.Moves.Crawl);
            Assert.AreEqual(256, rules.HeightGrain, "The classic engines collide at whole clicks.");
            Assert.AreEqual(new EngineDiagonalSteps(Uneven: false, Crossing: false), rules.DiagonalSteps);
            Assert.IsNull(rules.Movement.CrawlHeight, "TR2 has no crawling.");
            Assert.AreEqual(32, rules.Limits.RoomSize);
            Assert.AreEqual(256, rules.Limits.MoveableCount);
        }, FixtureKind.Tr2);
    }

    [TestMethod]
    public void ASetIsOneUndoStepOfTheLevelSettings_ThatUndoAndRedoRestore_AndTheSameValuesMakeNoStep()
    {
        WithRig(rig =>
        {
            int steps = rig.UndoSteps;
            MovementResult set = rig.Read<MovementResult>(RulesCommandIds.SetMovement, "{\"grabGap\": 3.15, \"stepHeight\": 384, \"headroom\": 768}");
            MovementProfile changed = rig.Workspace.Level.Settings.MovementProfile;

            CollectionAssert.AreEqual(new[] { "headroom", "grabGap" }, set.Changed.ToArray(), "The step height had that value already.");
            Assert.AreEqual(3.15f, changed.GrabGap);
            Assert.AreEqual(768, set.Movement.Headroom);
            Assert.IsFalse(set.MovementIsDefault);
            Assert.AreEqual(steps + 1, rig.UndoSteps);

            RulesAnswer after = rig.Read<RulesAnswer>(RulesCommandIds.Get);

            Assert.IsFalse(after.MovementIsDefault);
            Assert.AreEqual(after.Fingerprint, set.Fingerprint, "The edit answers the fingerprint that rules.get gives after it.");

            rig.RunUi("edit.undo").AssertCompleted();

            Assert.AreEqual(MovementProfile.Default, rig.Workspace.Level.Settings.MovementProfile, "The undo restores the defaults.");

            rig.RunUi("edit.redo").AssertCompleted();

            Assert.AreEqual(changed, rig.Workspace.Level.Settings.MovementProfile, "The redo restores the change.");

            steps = rig.UndoSteps;
            MovementResult same = rig.Read<MovementResult>(RulesCommandIds.SetMovement, "{\"grabGap\": 3.15}");

            Assert.AreEqual(0, same.Changed.Count);
            Assert.AreEqual(steps, rig.UndoSteps, "Nothing changed, so there is no undo step.");
        });
    }

    [TestMethod]
    public void AResetPutsTheDefaultsBackInOneStep_AndAResetOfTheDefaultsMakesNoStep()
    {
        WithRig(rig =>
        {
            int steps = rig.UndoSteps;
            MovementResult unchanged = rig.Read<MovementResult>(RulesCommandIds.ResetMovement);

            Assert.AreEqual(0, unchanged.Changed.Count);
            Assert.AreEqual(steps, rig.UndoSteps);

            rig.Read<MovementResult>(RulesCommandIds.SetMovement, "{\"landingGap\": 1.5, \"climbHeight\": 1536}");

            steps = rig.UndoSteps;
            MovementResult reset = rig.Read<MovementResult>(RulesCommandIds.ResetMovement);

            CollectionAssert.AreEqual(new[] { "climbHeight", "landingGap" }, reset.Changed.ToArray());
            Assert.IsTrue(reset.MovementIsDefault);
            Assert.AreEqual(rig.Read<RulesAnswer>(RulesCommandIds.Get).Fingerprint, reset.Fingerprint);
            Assert.AreEqual(MovementProfile.Default, rig.Workspace.Level.Settings.MovementProfile);
            Assert.AreEqual(steps + 1, rig.UndoSteps);
        });
    }

    [TestMethod]
    public void TheSpatialQueriesJudgeByTheMovementLimitsOfTheLevel()
    {
        WithRig(rig =>
        {
            JumpAnswer before = rig.Read<JumpAnswer>(SpatialCommandIds.Jump, HallJump);

            Assert.AreEqual(JumpOutcome.Lands, before.Outcome);
            StringAssert.Contains(before.Basis, "rules of thumb");

            rig.Read<MovementResult>(RulesCommandIds.SetMovement, "{\"landingGap\": 0.5, \"grabGap\": 0.75}");

            JumpAnswer after = rig.Read<JumpAnswer>(SpatialCommandIds.Jump, HallJump);

            Assert.AreEqual(JumpOutcome.CannotReach, after.Outcome, "A gap of one sector is beyond the grab gap of the level.");
            Assert.AreEqual(0.75f, after.Limits.GrabGap);
            StringAssert.Contains(after.Basis, "movement setting of the level");
        });
    }

    [TestMethod]
    public void AGameWithoutCrawlingIgnoresTheStoredCrawlHeight_SoAHeadroomBelowItIsSet()
    {
        WithRig(rig =>
        {
            int stored = rig.Workspace.Level.Settings.MovementProfile.CrawlHeight;

            Assert.IsTrue(stored > 384, "The fixture keeps the default crawl height, which is above the new headroom.");

            int steps = rig.UndoSteps;
            MovementResult set = rig.Read<MovementResult>(RulesCommandIds.SetMovement, "{\"headroom\": 384}");

            CollectionAssert.AreEqual(new[] { "headroom" }, set.Changed.ToArray());
            Assert.AreEqual(384, set.Movement.Headroom);
            Assert.IsNull(set.Movement.CrawlHeight, "TR2 has no crawling.");
            Assert.AreEqual(384, rig.Workspace.Level.Settings.MovementProfile.Headroom);
            Assert.AreEqual(steps + 1, rig.UndoSteps);
        }, FixtureKind.Tr2);
    }

    [TestMethod]
    public void TheCrawlingOfTheLevelIsSetAndReset_AndOnlyWhatDiffersFromTheEngineIsStored()
    {
        WithRig(rig =>
        {
            RulesAnswer before = rig.Read<RulesAnswer>(RulesCommandIds.Get);
            int steps = rig.UndoSteps;

            Assert.IsFalse(before.Moves.Crawl);
            Assert.IsTrue(before.Moves.CrawlInEngine);

            MovementResult on = rig.Read<MovementResult>(RulesCommandIds.SetMovement, "{\"crawl\": true, \"crawlHeight\": 512}");

            CollectionAssert.AreEqual(new[] { "crawl", "crawlHeight" }, on.Changed.ToArray());
            Assert.AreEqual(512, on.Movement.CrawlHeight);
            Assert.IsFalse(on.MovementIsDefault);
            Assert.IsTrue(rig.Read<RulesAnswer>(RulesCommandIds.Get).Moves.Crawl);
            Assert.AreEqual(steps + 1, rig.UndoSteps);

            rig.RunUi("edit.undo").AssertCompleted();

            Assert.IsNull(rig.Workspace.Level.Settings.LaraCanCrawl);
            Assert.IsFalse(rig.Read<RulesAnswer>(RulesCommandIds.Get).Moves.Crawl);

            rig.RunUi("edit.redo").AssertCompleted();

            Assert.IsTrue(rig.Workspace.Level.Settings.LaraCanCrawl);
            CollectionAssert.AreEqual(new[] { "crawl" }, rig.Read<MovementResult>(RulesCommandIds.SetMovement, "{\"crawl\": false}").Changed.ToArray());
            Assert.IsNull(rig.Workspace.Level.Settings.LaraCanCrawl, "Without crawling is what a level of TR1X starts with, so nothing is stored.");

            rig.Read<MovementResult>(RulesCommandIds.SetMovement, "{\"crawl\": true}");
            rig.Read<MovementResult>(RulesCommandIds.ResetMovement);

            Assert.IsNull(rig.Workspace.Level.Settings.LaraCanCrawl);
            Assert.IsTrue(rig.Read<RulesAnswer>(RulesCommandIds.Get).MovementIsDefault);
        }, FixtureKind.TombEngine, TRVersion.Game.TR1X);
    }

    [TestMethod]
    public void ALevelThatNeverCrawlsGetsAHeight_WhenCrawlingIsSwitchedOn()
    {
        WithRig(rig =>
        {
            Assert.IsNull(rig.Read<MovementResult>(RulesCommandIds.SetMovement, "{\"crawlHeight\": 0}").Movement.CrawlHeight);

            MovementResult on = rig.Read<MovementResult>(RulesCommandIds.SetMovement, "{\"crawl\": true}");

            Assert.AreEqual(MovementProfile.Default.CrawlHeight, on.Movement.CrawlHeight);
            Assert.IsTrue(on.MovementIsDefault);
        });
    }

    [TestMethod]
    public void TheBoxForSquaresIsSetAsOneUndoStep_AndTheGamesWithoutTrianglesRefuseIt()
    {
        WithRig(rig =>
        {
            int steps = rig.UndoSteps;

            Assert.AreEqual(new TriangleRules(true, false, true), rig.Read<RulesAnswer>(RulesCommandIds.Get).Triangles);

            OnlySquaresResult set = rig.Read<OnlySquaresResult>(RulesCommandIds.SetOnlySquares, "{\"onlySquares\": true}");

            Assert.AreEqual((true, new TriangleRules(true, true, false)), (set.Changed, set.Triangles));
            Assert.AreEqual(rig.Read<RulesAnswer>(RulesCommandIds.Get).Fingerprint, set.Fingerprint);
            Assert.IsFalse(rig.Read<OnlySquaresResult>(RulesCommandIds.SetOnlySquares, "{\"onlySquares\": true}").Changed);
            Assert.AreEqual(steps + 1, rig.UndoSteps, "The second call changed nothing.");

            rig.RunUi("edit.undo").AssertCompleted();

            Assert.IsFalse(rig.Workspace.Level.Settings.OnlySquareSurfaces);
        });

        WithRig(rig =>
        {
            Assert.AreEqual(new TriangleRules(false, false, false), rig.Read<RulesAnswer>(RulesCommandIds.Get).Triangles);
            Assert.AreEqual(CommandRunOutcome.Unavailable, rig.Run(RulesCommandIds.SetOnlySquares, "{\"onlySquares\": false}").Outcome);
        }, FixtureKind.Tr2);
    }

    [TestMethod]
    public void BadValuesAndACrawlHeightWithoutCrawlingAreRefused_WithoutAChangeOrAStep()
    {
        foreach ((string name, FixtureKind kind, CommandRunOutcome outcome, string arguments) in RefusalCases())
        {
            WithRig(rig =>
            {
                MovementProfile before = rig.Workspace.Level.Settings.MovementProfile;
                int steps = rig.UndoSteps;
                CommandRunResult run = rig.Run(RulesCommandIds.SetMovement, arguments);

                Assert.AreEqual(outcome, run.Outcome, name + ": " + run.Message);
                Assert.IsFalse(string.IsNullOrWhiteSpace(run.Message), name + " says why.");
                Assert.AreEqual(before, rig.Workspace.Level.Settings.MovementProfile, name + " changed nothing.");
                Assert.AreEqual(steps, rig.UndoSteps, name + " made no undo step.");
            }, kind);
        }
    }

    private static IEnumerable<(string Name, FixtureKind Kind, CommandRunOutcome Outcome, string Arguments)> RefusalCases()
    {
        const FixtureKind Ten = FixtureKind.TombEngine;
        const CommandRunOutcome Invalid = CommandRunOutcome.InvalidArguments;

        yield return ("nothing to change", Ten, Invalid, "{}");
        yield return ("a landing gap beyond the grab gap", Ten, Invalid, "{\"landingGap\": 3.5}");
        yield return ("a climb below the step", Ten, Invalid, "{\"climbHeight\": 256}");
        yield return ("a height out of range", Ten, Invalid, "{\"safeDropHeight\": -1}");
        yield return ("a crawl height in TR2", FixtureKind.Tr2, CommandRunOutcome.Unavailable, "{\"crawlHeight\": 512}");
        yield return ("crawling in TR2", FixtureKind.Tr2, CommandRunOutcome.Unavailable, "{\"crawl\": true}");
        yield return ("a crawl height without crawling", Ten, CommandRunOutcome.Unavailable, "{\"crawl\": false, \"crawlHeight\": 512}");
        yield return ("crawling with a height of 0", Ten, Invalid, "{\"crawl\": true, \"crawlHeight\": 0}");
        yield return ("a crawl height above the headroom", Ten, Invalid, "{\"headroom\": 384}");
    }

    private static void WithRig(Action<RulesRig> body, FixtureKind kind = FixtureKind.TombEngine, TRVersion.Game? game = null)
        => StaWorker.Run(
            "A rules test",
            () =>
            {
                using var guard = new WindowCreationGuard();

                (Workspace workspace, _) = FixtureWorkspace.Create(kind);

                try
                {
                    if (game is { } version)
                        workspace.Level.Settings.GameVersion = version;

                    using var rig = new RulesRig(workspace);

                    body(rig);

                    return 0;
                }
                finally
                {
                    workspace.Dispose();
                }
            });

    /// <summary>A workspace over the fixture with a command host: the agent runner for the cores and the runner of the surfaces for the undo.</summary>
    private sealed class RulesRig(Workspace workspace) : IDisposable
    {
        private readonly GroupHostRig _rig = GroupHostRig.Create(workspace);

        public Workspace Workspace { get; } = workspace;

        public int UndoSteps
            => Workspace.Undo.Bridge.History.UndoDescriptions.Count;

        public CommandRunResult Run(string id, string? argumentsJson = null)
            => _rig.Host.CreateRunner().RunAsync(GroupHostRig.CreateRequest(id, argumentsJson)).GetAwaiter().GetResult();

        public T Read<T>(string id, string? argumentsJson = null)
        {
            CommandRunResult run = Run(id, argumentsJson);

            Assert.AreEqual(CommandRunOutcome.Completed, run.Outcome, id + ": " + run.Message);

            return run.ReadValue<T>()!;
        }

        public CommandRunResult RunUi(string id)
            => _rig.Run(id);

        public void Dispose()
            => _rig.Dispose();
    }
}
