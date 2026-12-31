using CharacterizationRunner = TombEditor.Tests.Characterization.CommandRunner;
using Nickelony.Toolkit.Commands;
using System.Text.RegularExpressions;
using TestSupport;
using TombEditor.Commands;
using TombEditor.Documents;
using TombEditor.Settings;
using TombEditor.Tests.Characterization;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.RoomEditing;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorStructs;
using TombLib.Rendering;

namespace TombEditor.Tests.Composition;

/// <summary>
/// The Geometry and Sectors command groups: the interactive ids that they claim, the changes of sectors that form no rectangle and of diagonal halves, their refusals and undo steps, and the choice
/// of the room that a new portal leads to.
/// </summary>
[TestClass]
[DoNotParallelize]
public class SectorGroupTests
{
    private static readonly RectangleInt2 s_area = new(2, 2, 5, 4);

    // The two outer columns of the area: the two columns between them are not part of the change.
    private static readonly SectorRegion s_columns = SectorRegion.FromRectangles([new RectangleInt2(2, 2, 2, 4), new RectangleInt2(5, 2, 5, 4)]);

    // The changes that work on each sector on its own. Smoothing is left out: it averages each corner with the corners of the sectors around it, so it also moves the corners that the changed
    // sectors share with their neighbours.
    private static readonly (string Name, Action<SectorServices, Room, SectorRegion> Change)[] s_changesOfEachSector =
    [
        ("raise", static (sectors, room, region) => sectors.Raise(room, region, 256, SectorVerticalPart.QA, false, false, ArrowType.EntireFace)),
        ("realign", static (sectors, room, region) => sectors.Realign(room, region, SectorLayer.Floor, 256)),
        ("convert to quads", static (sectors, room, region) => sectors.ConvertToQuads(room, region, SectorLayer.Floor, 256)),
        ("average", static (sectors, room, region) => sectors.Average(room, region, SectorLayer.Floor, 256)),
        ("flip split", static (sectors, room, region) => sectors.FlipSplit(room, region, SectorLayer.Floor)),
        ("grid walls", static (sectors, room, region) => sectors.GridWalls(room, region, false, false)),
        ("flatten", static (sectors, room, region) => sectors.Flatten(room, region, SectorLayer.Floor)),
        ("reset", static (sectors, room, region) => sectors.Reset(room, region)),
        ("detach halves", static (sectors, room, region) => sectors.DetachHalves(room, region, SectorLayer.Floor, SectorEdge.XpZp)),
        ("set kind", static (sectors, room, region) => sectors.SetKind(room, region, SectorKind.Wall)),
        ("toggle flag", static (sectors, room, region) => sectors.ToggleFlag(room, region, SectorFlag.Box)),
        ("set diagonal", static (sectors, room, region) => sectors.SetDiagonal(room, region, DiagonalTarget.FloorStep)),
        ("force the floor solid", static (sectors, room, region) => sectors.ToggleForceFloorSolid(room, region))
    ];

    [TestMethod]
    public void TheGroupsDeclareTheInteractiveIdsOfTheirTypes_AsInteractiveWrappersWithTheTitlesOfBefore()
    {
        StaUiThread.Run(() =>
        {
            using var rig = GroupHostRig.Create(null);

            // The Sectors group claims the commands of the selected portal too: the toggle of its classic mirror, typed Rooms, and the three settings of its opacity, typed Textures.
            string[] portal = ["ToggleClassicPortalMirror", .. SectorsCommandContributor.PortalOpacityCommandIds];
            string[] geometry = [.. CommandHandler.Commands.Where(static command => command.Type == CommandType.Geometry).Select(static command => command.Name)];
            string[] sectors = [.. CommandHandler.Commands.Where(static command => command.Type == CommandType.Sectors).Select(static command => command.Name)];

            Assert.AreEqual(70, geometry.Length);
            Assert.AreEqual(17, sectors.Length);
            InteractiveClaim.Verify<GeometryCommandContributor>(rig, geometry);
            InteractiveClaim.Verify<SectorsCommandContributor>(rig, [.. sectors, .. portal]);
        });
    }

    [TestMethod]
    public void AChangeOfTwoColumnsLeavesTheSectorsBetweenThemAsTheyWere()
    {
        foreach ((string name, Action<SectorServices, Room, SectorRegion> change) in s_changesOfEachSector)
        {
            List<Step> steps = RunInTurn([(sectors, hall) => change(sectors, hall, s_columns)]);

            Assert.IsNull(steps[0].Refusal, name);
            CollectionAssert.AreEqual(LinesOfTheGap(steps[0].Before), LinesOfTheGap(steps[0].After), name + " changed a sector between the columns.");
        }
    }

    [TestMethod]
    public void ASmoothRaiseOfTwoColumnsAlsoMovesTheCornersThatTheSectorsBetweenThemShareWithThem()
    {
        List<Step> steps = RunInTurn([static (sectors, hall) => sectors.Raise(hall, s_columns, 256, SectorVerticalPart.QA, true, false, ArrowType.EntireFace)]);

        CollectionAssert.AreNotEqual(LinesOfTheGap(steps[0].Before), LinesOfTheGap(steps[0].After), "The sectors between the columns kept the corners that they share with them.");
    }

    [TestMethod]
    public void ARaiseOfAHalfMovesTheCornersOfThatHalfOnly()
    {
        int[] before = [];
        int[] after = [];

        _ = RunInTurn(
            [
                (sectors, hall) =>
                {
                    Sector sector = hall.Sectors[3, 3];

                    // The sloped half of the step XpZn has its right angle at XpZn and reads every corner but XnZp, the corner of the level half.
                    sector.Floor.DiagonalSplit = DiagonalSplit.XpZn;
                    before = Corners(sector.Floor);
                    sectors.Raise(hall, HalfOf(new VectorInt2(3, 3), SectorEdge.XpZn, SectorVerticalPart.QA), 256, SectorVerticalPart.QA, false, false, ArrowType.EntireFace);
                    after = Corners(sector.Floor);
                }
            ]);

        int[] expected = [.. before.Select((height, corner) => (SectorEdge)corner == SectorEdge.XnZp ? height : height + 256)];
        CollectionAssert.AreEqual(expected, after, "The sloped half moves its three corners and the level half stays.");
    }

    [TestMethod]
    [DataRow(SectorVerticalPart.QA, 512)]
    [DataRow(SectorVerticalPart.WS, -512)]
    public void OneCornerOfTheOpenHalfOfADiagonalWallCanBeRaised_AndTheWallStays(SectorVerticalPart part, int amount)
    {
        int[] before = [];
        int[] after = [];
        bool wasDetached = true;
        bool isDetached = false;

        _ = RunInTurn(
            [
                (sectors, hall) =>
                {
                    Sector wall = hall.Sectors[6, 3];

                    // The wall half of the sector has the corner xnZp, the open half the corner xpZn.
                    wall.Type = SectorType.Wall;
                    wall.Floor.DiagonalSplit = wall.Ceiling.DiagonalSplit = DiagonalSplit.XnZp;

                    SectorRegion open = HalfOf(new VectorInt2(6, 3), SectorEdge.XpZn, part);

                    // The open half goes no higher than the wall half, which nobody sees, so that one moves first.
                    sectors.Raise(hall, open, amount, part, false, true, ArrowType.EntireFace);
                    before = Corners(SurfaceOf(wall));
                    wasDetached = SurfaceOf(wall).StepHalfDetached;
                    sectors.Raise(hall, open, amount, part, false, false, ArrowType.CornerNE);
                    after = Corners(SurfaceOf(wall));
                    isDetached = SurfaceOf(wall).StepHalfDetached;
                }
            ]);

        CollectionAssert.AreEqual(before, after, "The four corners of the sector stay: those of the wall, and the corner of the open half that was not named.");
        Assert.IsFalse(wasDetached);
        Assert.IsTrue(isDetached, "The open half is no longer flat at its apex.");

        SectorSurface SurfaceOf(Sector sector)
            => part == SectorVerticalPart.QA ? sector.Floor : sector.Ceiling;
    }

    [TestMethod]
    [DataRow(SectorKind.Floor)]
    [DataRow(SectorKind.Ceiling)]
    public void ADiagonalWallThatBecomesOpenKeepsNoHalfInTheOtherSurface(SectorKind kind)
    {
        (DiagonalSplit Floor, DiagonalSplit Ceiling)? left = null;

        _ = RunInTurn(
            [
                (sectors, hall) =>
                {
                    Sector sector = hall.Sectors[6, 3];

                    sector.Type = SectorType.Wall;
                    sector.Floor.DiagonalSplit = DiagonalSplit.XnZp;
                    sector.Ceiling.DiagonalSplit = DiagonalSplit.XnZp;
                    sectors.SetKind(hall, new RectangleInt2(6, 3, 6, 3), kind);
                    left = (sector.Floor.DiagonalSplit, sector.Ceiling.DiagonalSplit);
                }
            ]);

        Assert.AreEqual((DiagonalSplit.None, DiagonalSplit.None), left);
    }

    [TestMethod]
    public void AChangeThatFindsNothingToChangeMakesNoStep()
    {
        List<Step> steps = RunInTurn(
            [
                static (sectors, hall) => sectors.Flatten(hall, s_area, SectorLayer.Floor),
                static (sectors, hall) => sectors.Flatten(hall, s_area, SectorLayer.Floor),
                static (sectors, hall) => sectors.Realign(hall, s_area, SectorLayer.Floor, 256)
            ]);

        Assert.IsTrue(steps[0].Changed);
        Assert.AreEqual(1, steps[0].UndoSteps);

        foreach (Step step in steps.Skip(1))
        {
            Assert.IsNull(step.Refusal);
            Assert.IsFalse(step.Changed);
            Assert.AreEqual(0, step.UndoSteps);
        }
    }

    [TestMethod]
    public void ARaiseByAnArrowThatNamesNoCornerOfTheMovingHalfIsRefused_WithNoStep()
    {
        List<Step> steps = RunInTurn(
            [
                // A surface with no split has no step half, so the keys for the diagonal step move nothing of it by an edge.
                static (sectors, hall) => sectors.Raise(hall, new RectangleInt2(5, 3, 5, 3), 256, SectorVerticalPart.QA, false, true, ArrowType.EdgeN),

                // The step at (3, 2) has its main half at xnZp; the corner xpZn is the apex of the step half only.
                static (sectors, hall) => sectors.Raise(hall, HalfOf(new VectorInt2(3, 2), SectorEdge.XnZp, SectorVerticalPart.QA), 256, SectorVerticalPart.QA, false, false, ArrowType.CornerSE)
            ]);

        foreach (Step step in steps)
        {
            StringAssert.Contains(step.Refusal ?? string.Empty, "choose another arrow");
            Assert.IsFalse(step.Changed);
            Assert.AreEqual(0, step.UndoSteps);
        }
    }

    [TestMethod]
    public void DetachingHalvesSkipsTheSurfacesWithNoSplitUnderAPortal_AndRefusesAnAreaWithNothingToDetach()
    {
        // The ceiling portal of the hall covers x 3 to 5 at z 6 and 7; the column x 2 beside it has a plain ceiling.
        var underThePortal = new RectangleInt2(3, 6, 5, 7);
        var mixed = new RectangleInt2(2, 6, 5, 7);
        bool[] detachedBeside = [];
        bool portalSectorsKept = false;

        List<Step> steps = RunInTurn(
            [
                (sectors, hall) => sectors.DetachHalves(hall, underThePortal, SectorLayer.Ceiling, SectorEdge.XpZp),
                (sectors, hall) =>
                {
                    sectors.DetachHalves(hall, mixed, SectorLayer.Ceiling, SectorEdge.XpZp);
                    detachedBeside = [hall.Sectors[2, 6].Ceiling.StepHalfDetached, hall.Sectors[2, 7].Ceiling.StepHalfDetached];
                    portalSectorsKept = Enumerable.Range(3, 3).SelectMany(x => new[] { hall.Sectors[x, 6], hall.Sectors[x, 7] }).All(static sector => sector.Ceiling.DiagonalSplit == DiagonalSplit.None);
                }
            ]);

        Assert.IsNotNull(steps[0].Refusal);
        Assert.IsFalse(steps[0].Changed, "An area under the portal only has nothing to detach.");
        Assert.AreEqual(0, steps[0].UndoSteps);

        Assert.IsNull(steps[1].Refusal);
        Assert.AreEqual(1, steps[1].UndoSteps);
        CollectionAssert.AreEqual(new[] { true, true }, detachedBeside, "The two plain sectors have a detached half.");
        Assert.IsTrue(portalSectorsKept, "The ceilings under the portal keep no split.");
    }

    [TestMethod]
    public void JoiningDetachedHalvesMakesEveryStepHalfFlatAgain_InOneUndoStep()
    {
        bool anyDetached = true;

        List<Step> steps = RunInTurn(
            [
                static (sectors, hall) => sectors.DetachHalves(hall, s_area, SectorLayer.Floor, SectorEdge.XpZp),
                (sectors, hall) =>
                {
                    sectors.JoinHalves(hall, s_area, SectorLayer.Floor);
                    anyDetached = Enumerable.Range(2, 4).SelectMany(x => Enumerable.Range(2, 3).Select(z => hall.Sectors[x, z])).Any(static sector => sector.Floor.StepHalfDetached);
                },
                static (sectors, hall) => sectors.JoinHalves(hall, s_area, SectorLayer.Floor)
            ]);

        Assert.IsNull(steps[0].Refusal);
        Assert.IsNull(steps[1].Refusal);
        Assert.AreEqual(1, steps[0].UndoSteps);
        Assert.AreEqual(1, steps[1].UndoSteps);
        Assert.IsTrue(steps[1].Changed);
        Assert.IsFalse(anyDetached, "Every step half is flat at its apex again.");

        Assert.IsNotNull(steps[2].Refusal, "A second join has nothing to join.");
        Assert.IsFalse(steps[2].Changed);
        Assert.AreEqual(0, steps[2].UndoSteps);
    }

    [TestMethod]
    public void ACommandWhoseEditorEventFails_KeepsTheChangeAsOneUndoStep()
    {
        // A view that fails when it hears the change is the outside world that fails after the level changed: the run is Failed, and the change stays one step that undo can take back.
        CommandRunResult? result = null;
        int steps = 0;

        var commandCase = new CommandCase("SwitchTool3", string.Empty, Characterization.Selection.InSectors, Action: (workspace, _) =>
        {
            int stepsBefore = workspace.Undo.Bridge.History.UndoDescriptions.Count;

            workspace.Hear(eventObject =>
            {
                if (eventObject is RoomSectorPropertiesChangedMessage)
                    throw new InvalidOperationException("The view failed.");
            });

            result = HostRuns.Run(workspace, "SetWall");
            steps = workspace.Undo.Bridge.History.UndoDescriptions.Count - stepsBefore;
        });

        _ = CharacterizationRunner.Run(commandCase, static execution => execution.Exception);

        Assert.AreEqual(CommandRunOutcome.Failed, result?.Outcome);
        StringAssert.Contains(result?.Exception?.Message ?? string.Empty, "The view failed.");
        Assert.AreEqual(1, steps, "The change stays as one step.");
    }

    [TestMethod]
    public void AChangeOfARoomThatIsNotSelectedIsOneUndoStepOfThatRoom()
    {
        // The hall is selected and the annex is changed: the undo step must restore the annex.
        string before = string.Empty;
        string changed = string.Empty;
        string undone = string.Empty;
        int steps = 0;

        var commandCase = new CommandCase("SwitchTool3", string.Empty, Characterization.Selection.InSectors, Action: (workspace, _) =>
        {
            before = LevelTextDump.Create(workspace.Level, LevelDumpOptions.WithoutUiState);

            int stepsBefore = workspace.Undo.Bridge.History.UndoDescriptions.Count;

            workspace.Get<SectorServices>().SetKind(workspace.Level.Rooms[FixtureLevel.AnnexSlot]!, new RectangleInt2(3, 3, 3, 3), SectorKind.Wall);
            changed = LevelTextDump.Create(workspace.Level, LevelDumpOptions.WithoutUiState);
            steps = workspace.Undo.Bridge.History.UndoDescriptions.Count - stepsBefore;

            HostRuns.RunToCompletion(workspace, "edit.undo");
            undone = LevelTextDump.Create(workspace.Level, LevelDumpOptions.WithoutUiState);
        });

        Exception? failure = CharacterizationRunner.Run(commandCase, static execution => execution.Exception);

        Assert.IsNull(failure, failure?.ToString());
        Assert.AreNotEqual(before, changed);
        Assert.AreEqual(1, steps);
        Assert.AreEqual(before, undone, "The undo restored the level.");
    }

    // What one change did: the message of its refusal, the undo steps that it recorded, and the level before and after it.
    private sealed record Step(string? Refusal, int UndoSteps, string Before, string After)
    {
        public bool Changed => Before != After;
    }

    // Runs changes one after another on the hall of the fixture.
    private static List<Step> RunInTurn(Action<SectorServices, Room>[] changes)
    {
        var steps = new List<Step>(changes.Length);

        var commandCase = new CommandCase("SwitchTool3", string.Empty, Characterization.Selection.InSectors, Action: (workspace, _) =>
        {
            foreach (Action<SectorServices, Room> change in changes)
            {
                string before = LevelTextDump.Create(workspace.Level, LevelDumpOptions.WithoutUiState);
                int stepsBefore = workspace.Undo.Bridge.History.UndoDescriptions.Count;
                string? refusal = null;

                try
                {
                    change(workspace.Get<SectorServices>(), workspace.Level.Rooms[FixtureLevel.HallSlot]!);
                }
                catch (CommandRefusedException exception)
                {
                    refusal = exception.Message;
                }

                steps.Add(new Step(refusal, workspace.Undo.Bridge.History.UndoDescriptions.Count - stepsBefore, before, LevelTextDump.Create(workspace.Level, LevelDumpOptions.WithoutUiState)));
            }
        });
        Exception? failure = CharacterizationRunner.Run(commandCase, static execution => execution.Exception);

        Assert.IsNull(failure, failure?.ToString());
        Assert.AreEqual(changes.Length, steps.Count);

        return steps;
    }

    private static SectorRegion HalfOf(VectorInt2 position, SectorEdge corner, SectorVerticalPart part)
        => new SectorRegion(new RectangleInt2(position, position)).WithPart(position, SectorPart.Half(corner, part));

    private static int[] Corners(SectorSurface surface)
        => [.. Enumerable.Range(0, 4).Select(corner => surface.GetHeight((SectorEdge)corner))];

    // The lines of the level dump for the sectors of the hall between the two columns.
    private static List<string> LinesOfTheGap(string dump)
        => [.. dump.Split('\n').Where(static line => Regex.IsMatch(line, @"^room\[0\] sector\[[34],[234]\] "))];

    // The free ceiling of the hall has one room above it. A second room at the same place (a copy of the upper room, in the first free slot) makes two candidates.
    private const int TwinSlot = 5;

    private sealed record ChooserRun(bool Offered, bool Changed, bool PortalToTwin, int Steps, int Toasts);

    // The interactive command that the menu runs, over two candidates, with the answer of the chooser given by the test (the dialog needs a window of the application, which no test has).
    private static ChooserRun RunTheWrapperWithTwoCandidates(Func<Room, Room?> answer)
    {
        bool offered = false;
        bool portalToTwin = false;
        int steps = 0;

        var commandCase = new CommandCase(
            "SwitchTool3",
            string.Empty,
            CommandCases.Find("AddPortal").Selection,
            Setup: (workspace, _) => Assert.AreEqual(TwinSlot, workspace.Level.AssignRoomToFree(RoomCopy.Create(workspace.Level.Rooms[FixtureLevel.UpperSlot], workspace.Level))),
            Action: (workspace, _) =>
            {
                Room twin = workspace.Level.Rooms[TwinSlot];
                int stepsBefore = workspace.Undo.Bridge.History.UndoDescriptions.Count;
                workspace.Get<GeometryInteractiveCommands>().AddPortal(
                    candidates =>
                    {
                        offered = candidates.Contains(twin) && candidates.Contains(workspace.Level.Rooms[FixtureLevel.UpperSlot]);

                        return answer(twin);
                    });

                steps = workspace.Undo.Bridge.History.UndoDescriptions.Count - stepsBefore;
                portalToTwin = workspace.Level.Rooms[FixtureLevel.HallSlot].Portals.Any(portal => portal.AdjoiningRoom == twin);
            });

        return CharacterizationRunner.Run(commandCase, execution => new ChooserRun(offered, execution.DumpBefore != execution.DumpAfter, portalToTwin, steps, execution.Messages.Count));
    }

    [TestMethod]
    public void TheWrapperOfAddPortalOffersTheCandidates_AndLeadsTheRoomThatTheUserChose()
    {
        ChooserRun run = RunTheWrapperWithTwoCandidates(static twin => twin);

        Assert.IsTrue(run.Offered, "Both rooms were offered.");
        Assert.IsTrue(run.Changed);
        Assert.IsTrue(run.PortalToTwin, "The portal leads to the room that was chosen.");
        Assert.AreEqual(1, run.Steps);
        Assert.AreEqual(0, run.Toasts);
    }

    [TestMethod]
    public void TheWrapperOfAddPortalDoesNothingWhenTheUserCancelsTheChoice()
    {
        ChooserRun run = RunTheWrapperWithTwoCandidates(static _ => null);

        Assert.IsTrue(run.Offered);
        Assert.IsFalse(run.Changed, "A cancelled choice changes nothing.");
        Assert.AreEqual(0, run.Steps);
        Assert.AreEqual(0, run.Toasts, "And says nothing, as before.");
    }

    [TestMethod]
    public void TheRaiseKeyMovesTheConnectedStepHalvesOfTheSelectionInOneStep_OnlyWithTheOptionOn()
    {
        // The step at (3, 2) of the fixture: its level half (apex XpZn) meets the selected floor east of it at the same height, its sloped half meets nothing.
        foreach ((bool option, int expectedApex) in new[] { (true, 256), (false, 0) })
        {
            int apex = int.MinValue;
            int steps = -1;

            var commandCase = new CommandCase("SwitchTool3", string.Empty, Characterization.Selection.InSectors, Action: (workspace, _) =>
            {
                workspace.Settings.SetAsync(ViewportSettings.RaiseConnectedDiagonalHalves, option).Wait();
                int stepsBefore = workspace.Undo.Bridge.History.UndoDescriptions.Count;

                workspace.Get<GeometryInteractiveCommands>().Raise(SectorVerticalPart.QA, 1, false, false);

                apex = workspace.Level.Rooms[FixtureLevel.HallSlot]!.Sectors[3, 2].Floor.XpZn;
                steps = workspace.Undo.Bridge.History.UndoDescriptions.Count - stepsBefore;
            });
            Exception? failure = CharacterizationRunner.Run(commandCase, static execution => execution.Exception);

            Assert.IsNull(failure, failure?.ToString());
            Assert.AreEqual(expectedApex, apex, $"option {option}: the level half of the step");
            Assert.AreEqual(1, steps, $"option {option}: one undo step");
        }
    }
}
