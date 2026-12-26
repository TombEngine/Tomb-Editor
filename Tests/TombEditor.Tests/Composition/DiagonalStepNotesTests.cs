using Nickelony.Toolkit.Commands;
using TestSupport;
using TombEditor.Commands;
using TombEditor.Tests.Characterization;
using TombEditor.Tests.Infrastructure;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;

namespace TombEditor.Tests.Composition;

/// <summary>What the sector commands tell an agent about a diagonal step that the engine of the level does not collide with as it is drawn: the edit is made, and its answer has a note.</summary>
[TestClass]
[DoNotParallelize]
public class DiagonalStepNotesTests
{
    private const string TiltTheStep = "{\"room\": 0, \"area\": {\"x0\": 6, \"z0\": 2, \"x1\": 6, \"z1\": 2}, \"amount\": 256, \"oppositeDiagonal\": true, \"arrow\": \"cornerNW\", \"allowTriangles\": true}";

    [TestMethod]
    public void ARaiseThatTiltsTheStepAnswersANote_ExceptInTombEngine()
    {
        IReadOnlyList<string>? notes = Raise(FixtureKind.Tr2);

        Assert.AreEqual(1, notes?.Count);
        StringAssert.Contains(notes![0], "(6, 2) floor has a tilted step half");
        StringAssert.Contains(notes[0], "TR2 writes one slope for a whole floor or ceiling");
        Assert.IsNull(Raise(FixtureKind.TombEngine), "Tomb Engine collides with such a step.");
    }

    private static IReadOnlyList<string>? Raise(FixtureKind kind)
    {
        IReadOnlyList<string>? notes = null;

        StaWorker.Run(
            "A raise of a step half",
            () =>
            {
                using var guard = new WindowCreationGuard();

                (Workspace workspace, FixtureHandles handles) = FixtureWorkspace.Create(kind);

                using (workspace)
                {
                    Sector sector = handles.Hall.Sectors[6, 2];
                    sector.Floor.SetHeight(0);
                    sector.Floor.DiagonalSplit = DiagonalSplit.XpZp;

                    // The step half has its apex at xnZn and shares the corners xnZp and xpZn with the main half.
                    CommandRunResult run = HostRuns.Run(workspace, SectorCommandIds.Raise, TiltTheStep, asAgent: true);

                    Assert.AreEqual(CommandRunOutcome.Completed, run.Outcome, run.Message);
                    Assert.AreEqual((256, 0), sector.Floor.GetStepRise());
                    notes = run.ReadValue<SectorEditResult>()?.Notes;
                }

                return 0;
            });

        return notes;
    }
}
