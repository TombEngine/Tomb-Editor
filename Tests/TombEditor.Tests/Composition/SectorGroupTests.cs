using CharacterizationRunner = TombEditor.Tests.Characterization.CommandRunner;
using Nickelony.Toolkit.Commands;
using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using TestSupport;
using TombEditor.Commands;
using TombEditor.Composition;
using TombEditor.Settings;
using TombEditor.Tests.Characterization;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.Analysis;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorStructs;

namespace TombEditor.Tests.Composition;

/// <summary>
/// The Geometry and Sectors command groups: the two ids of each command (the interactive id as an Interactive wrapper, the new id as an Action core), the cores with strict dialogs, the
/// refusals and the wrong arguments, the equal effect of a core and of the interactive command, the seed of the random cores, and the undo step of a core on a room that is not selected.
/// </summary>
[TestClass]
[DoNotParallelize]
public class SectorGroupTests
{
    private const string Hall = "\"room\": 0";
    private const string Area = "\"area\": {\"x0\": 2, \"z0\": 2, \"x1\": 5, \"z1\": 4}";

    // The two outer columns of the area: the area is their bounds, and the two columns between them are not part of the change.
    private const string Columns = "\"cells\": [{\"x0\": 2, \"z0\": 2, \"x1\": 2, \"z1\": 4}, {\"x0\": 5, \"z0\": 2, \"x1\": 5, \"z1\": 4}]";

    /// <summary>Gets the cores with arguments that work on the fixture, and the level that they change.</summary>
    public static IEnumerable<object[]> Cores
        =>
        [
            [SectorCommandIds.Raise, "{" + Hall + ", " + Area + ", \"amount\": 256}"],
            [SectorCommandIds.Realign, "{" + Hall + ", " + Area + ", \"surface\": \"floor\"}"],
            [SectorCommandIds.ConvertToQuads, "{" + Hall + ", " + Area + ", \"surface\": \"floor\"}"],
            [SectorCommandIds.Smooth, "{" + Hall + ", " + Area + ", \"surface\": \"floor\", \"stepHeight\": 128}"],
            [SectorCommandIds.Average, "{" + Hall + ", " + Area + ", \"surface\": \"floor\"}"],
            [SectorCommandIds.FlipSplit, "{" + Hall + ", " + Area + ", \"surface\": \"floor\"}"],
            [SectorCommandIds.GridWalls, "{" + Hall + ", " + Area + "}"],
            [SectorCommandIds.Flatten, "{" + Hall + ", " + Area + ", \"surface\": \"floor\"}"],
            [SectorCommandIds.Reset, "{" + Hall + ", " + Area + "}"],
            [SectorCommandIds.DetachHalves, "{" + Hall + ", " + Area + ", \"surface\": \"floor\"}"],
            [SectorCommandIds.SetKind, "{" + Hall + ", " + Area + ", \"kind\": \"wall\"}"],
            [SectorCommandIds.SetFlag, "{" + Hall + ", " + Area + ", \"flag\": \"box\"}"],
            [SectorCommandIds.SetDiagonal, "{" + Hall + ", " + Area + ", \"target\": \"floorStep\"}"],
            [SectorCommandIds.ToggleForceFloorSolid, "{" + Hall + ", " + Area + "}"]
        ];

    /// <summary>
    /// Gets the cores of <see cref="Cores"/> that change each sector on its own. Smoothing is left out: it averages each corner with the corners of the sectors around it, so it also moves the
    /// corners that the changed sectors share with their neighbours.
    /// </summary>
    public static IEnumerable<object[]> CoresOfEachSector
        => Cores.Where(static core => (string)core[0] != SectorCommandIds.Smooth);

    /// <summary>Gets the pairs of an interactive command and the core that does the same: the id of the interactive command, the core, and the arguments that are not the selection.</summary>
    public static IEnumerable<object[]> Pairs
        =>
        [
            ["RaiseQA1Click", SectorCommandIds.Raise, "\"amount\": 256, \"part\": \"qa\""],
            ["LowerWS4Click", SectorCommandIds.Raise, "\"amount\": -1024, \"part\": \"ws\""],
            ["RaiseED1ClickSmooth", SectorCommandIds.Raise, "\"amount\": 256, \"part\": \"floor2\", \"smooth\": true"],
            ["RaiseYH1Click", SectorCommandIds.Raise, "\"amount\": 256, \"part\": \"qa\", \"oppositeDiagonal\": true"],
            ["RealignFloorToStepHeight", SectorCommandIds.Realign, "\"surface\": \"floor\""],
            ["ConvertFloorToQuads", SectorCommandIds.ConvertToQuads, "\"surface\": \"floor\""],
            ["SmoothFloor", SectorCommandIds.Smooth, "\"surface\": \"floor\""],
            ["AverageFloor", SectorCommandIds.Average, "\"surface\": \"floor\""],
            ["FlipFloorSplit", SectorCommandIds.FlipSplit, "\"surface\": \"floor\""],
            ["GridWallsIn3", SectorCommandIds.GridWalls, "\"fiveDivisions\": false"],
            ["GridWallsIn5Squares", SectorCommandIds.GridWalls, "\"fiveDivisions\": true, \"squares\": true"],
            ["FlattenFloor", SectorCommandIds.Flatten, "\"surface\": \"floor\""],
            ["ResetGeometry", SectorCommandIds.Reset, string.Empty],
            ["DetachFloorHalves", SectorCommandIds.DetachHalves, "\"surface\": \"floor\""],
            ["DetachCeilingHalves", SectorCommandIds.DetachHalves, "\"surface\": \"ceiling\""],
            ["SetWall", SectorCommandIds.SetKind, "\"kind\": \"wall\""],
            ["SetFloor", SectorCommandIds.SetKind, "\"kind\": \"floor\""],
            ["SetCeiling", SectorCommandIds.SetKind, "\"kind\": \"ceiling\""],
            ["SetBox", SectorCommandIds.SetFlag, "\"flag\": \"box\""],
            ["SetDeath", SectorCommandIds.SetFlag, "\"flag\": \"death\""],
            ["SetClimbPositiveZ", SectorCommandIds.SetFlag, "\"flag\": \"climbNorth\""],
            ["SetDiagonalFloorStep", SectorCommandIds.SetDiagonal, "\"target\": \"floorStep\""],
            ["ToggleForceFloorSolid", SectorCommandIds.ToggleForceFloorSolid, string.Empty],
            ["AddPortal", SectorCommandIds.AddPortal, string.Empty]
        ];

    /// <summary>Gets the display name of a case: the first argument.</summary>
    public static string DisplayName(System.Reflection.MethodInfo method, object[] data)
        => (string)data[0];

    [TestMethod]
    public void TheCoresAreActionsWithTitlesAndDescriptionsInTheEnglishFile()
    {
        StaUiThread.Run(() =>
        {
            using var rig = GroupHostRig.Create(null, localized: true);

            GroupCommandRow.Verify(rig.Host, SectorGroupTable.Rows);
            CollectionAssert.AreEquivalent(
                SectorGroupTable.Rows.Select(static row => row.Id).ToArray(),
                rig.Host.Catalog.Descriptors.Select(static descriptor => descriptor.Id).Where(static id => id.StartsWith("geometry.", StringComparison.Ordinal) || id.StartsWith("sectors.", StringComparison.Ordinal)).ToArray(),
                "The table names every core of the groups, and the groups have no other.");

            Assert.AreEqual(SectorGroupTable.Rows.Count, SectorGroupTable.Rows.Select(static row => row.Id).Distinct(StringComparer.Ordinal).Count());
            Assert.AreEqual(SectorGroupTable.Rows.Count, SectorGroupTable.Rows.Select(static row => row.TextKey).Distinct(StringComparer.Ordinal).Count());
        });
    }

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
    [DynamicData(nameof(Cores), DynamicDataSourceType.Property, DynamicDataDisplayName = nameof(DisplayName))]
    public void ACoreRunsWithStrictDialogs_ChangesTheLevel_AndShowsNothing(string id, string argumentsJson)
    {
        StrictCoreRun run = StrictCoreRuns.Run(Characterization.Selection.InSectors, id, argumentsJson);

        Assert.AreEqual(CommandRunOutcome.Completed, run.Result.Outcome, id + ": " + run.Result.Message);
        Assert.IsTrue(run.ChangedLevel, id + " changed nothing.");
        run.AssertShowedNothing(id);

        SectorEditResult? result = run.Result.ReadValue<SectorEditResult>();

        Assert.AreEqual(0, result?.Room, id);
    }

    [TestMethod]
    [DynamicData(nameof(CoresOfEachSector), DynamicDataSourceType.Property, DynamicDataDisplayName = nameof(DisplayName))]
    public void ACoreGivenCellsLeavesTheSectorsOfTheAreaOutsideTheCellsAsTheyWere(string id, string argumentsJson)
    {
        string json = argumentsJson.Replace(Area, Area + ", " + Columns, StringComparison.Ordinal);
        StrictCoreRun run = StrictCoreRuns.Run(Characterization.Selection.InSectors, id, json);

        Assert.AreEqual(CommandRunOutcome.Completed, run.Result.Outcome, id + ": " + run.Result.Message);
        run.AssertShowedNothing(id);
        CollectionAssert.AreEqual(LinesOfTheGap(run.DumpBefore), LinesOfTheGap(run.DumpAfter), id + " changed a sector between the cells.");

        SectorEditResult? result = run.Result.ReadValue<SectorEditResult>();

        Assert.AreEqual(new SectorRect(2, 2, 5, 4), result?.Area, id);
        CollectionAssert.AreEqual(new[] { new SectorRect(2, 2, 2, 4), new SectorRect(5, 2, 5, 4) }, result?.Cells?.ToArray(), id);
    }

    [TestMethod]
    public void AFlagThatIsSetStaysOn_WhenItIsSetAgain()
    {
        List<bool> states = [];
        var commandCase = new CommandCase("SwitchTool3", string.Empty, Characterization.Selection.InRoom, Action: (editor, _) =>
        {
            Sector sector = editor.Level.Rooms[FixtureLevel.HallSlot]!.Sectors[3, 3];

            foreach (string on in new[] { ", \"on\": true", ", \"on\": true", string.Empty, ", \"on\": false" })
            {
                HostRuns.Run(editor, SectorCommandIds.SetFlag, "{" + Hall + ", \"area\": {\"x0\": 3, \"z0\": 3, \"x1\": 3, \"z1\": 3}, \"flag\": \"box\"" + on + "}", asAgent: true);
                states.Add(sector.HasFlag(SectorFlags.Box));
            }
        });

        Assert.IsNull(CharacterizationRunner.Run(commandCase, static execution => execution.Exception));
        CollectionAssert.AreEqual(new[] { true, true, false, false }, states, "Without on the flag is toggled.");
    }

    [TestMethod]
    public void ASmoothRaiseOfCellsAlsoMovesTheCornersThatTheSectorsBetweenThemShareWithTheCells()
    {
        string json = "{" + Hall + ", " + Area + ", " + Columns + ", \"amount\": 256, \"smooth\": true}";
        StrictCoreRun run = StrictCoreRuns.Run(Characterization.Selection.InSectors, SectorCommandIds.Raise, json);

        Assert.AreEqual(CommandRunOutcome.Completed, run.Result.Outcome, run.Result.Message);
        run.AssertShowedNothing(SectorCommandIds.Raise);
        CollectionAssert.AreNotEqual(LinesOfTheGap(run.DumpBefore), LinesOfTheGap(run.DumpAfter), "The sectors between the cells kept the corners that they share with the cells.");
    }

    [TestMethod]
    public void ARaiseOfAHalfMovesTheCornersOfThatHalfOnly_AndItsAnswerNamesTheHalf()
    {
        int[]? before = null;
        int[]? after = null;
        CommandRunResult? run = null;

        var commandCase = new CommandCase("SwitchTool3", string.Empty, Characterization.Selection.InRoom, Action: (editor, _) =>
        {
            Sector sector = editor.Level.Rooms[FixtureLevel.HallSlot]!.Sectors[3, 3];

            // The sloped half of the step XpZn has its right angle at XpZn and reads every corner but XnZp, the corner of the level half.
            sector.Floor.DiagonalSplit = DiagonalSplit.XpZn;
            before = [.. Enumerable.Range(0, 4).Select(corner => sector.Floor.GetHeight((SectorEdge)corner))];
            run = HostRuns.Run(editor, SectorCommandIds.Raise, "{" + Hall + ", \"area\": {\"x0\": 3, \"z0\": 3, \"x1\": 3, \"z1\": 3}, \"amount\": 256, \"part\": \"qa\", \"halves\": [{\"x\": 3, \"z\": 3, \"corner\": \"xpZn\"}]}", asAgent: true);
            after = [.. Enumerable.Range(0, 4).Select(corner => sector.Floor.GetHeight((SectorEdge)corner))];
        });
        Exception? failure = CharacterizationRunner.Run(commandCase, static execution => execution.Exception);

        Assert.IsNull(failure, failure?.ToString());
        Assert.IsNotNull(run);
        Assert.IsNotNull(before);
        Assert.AreEqual(CommandRunOutcome.Completed, run.Outcome, run.Message);
        CollectionAssert.AreEqual(new[] { new SectorHalfArgument(3, 3, SectorEdge.XpZn) }, run.ReadValue<SectorEditResult>()?.Halves?.ToArray());

        int[] expected = [.. before.Select((height, corner) => (SectorEdge)corner == SectorEdge.XnZp ? height : height + 256)];
        CollectionAssert.AreEqual(expected, after, "The sloped half moves its three corners and the level half stays.");
    }

    [TestMethod]
    [DataRow("qa", 512)]
    [DataRow("ws", -512)]
    public void OneCornerOfTheOpenHalfOfADiagonalWallCanBeRaised_AndTheWallStays(string part, int amount)
    {
        int[]? before = null;
        int[]? after = null;
        StepHalfHeights? open = null;
        CommandRunResult? run = null;

        var commandCase = new CommandCase("SwitchTool3", string.Empty, Characterization.Selection.InRoom, Action: (editor, _) =>
        {
            Sector wall = editor.Level.Rooms[FixtureLevel.HallSlot]!.Sectors[6, 3];

            // The wall half of the sector has the corner xnZp, the open half the corner xpZn.
            wall.Type = SectorType.Wall;
            wall.Floor.DiagonalSplit = wall.Ceiling.DiagonalSplit = DiagonalSplit.XnZp;
            string call = "{" + Hall + ", \"area\": {\"x0\": 6, \"z0\": 3, \"x1\": 6, \"z1\": 3}, \"part\": \"" + part + "\", \"amount\": " + amount + ", \"halves\": [{\"x\": 6, \"z\": 3, \"corner\": \"xpZn\"}]";

            // The open half goes no higher than the wall half, which nobody sees, so that one moves first, as the answer says.
            HostRuns.Run(editor, SectorCommandIds.Raise, call + ", \"oppositeDiagonal\": true}", asAgent: true);
            before = Corners(wall);
            run = HostRuns.Run(editor, SectorCommandIds.Raise, call + ", \"arrow\": \"cornerNE\"}", asAgent: true);
            after = Corners(wall);

            SectorInfo read = HostRuns.Run(editor, SectorCommandIds.Get, "{" + Hall + ", \"area\": {\"x0\": 6, \"z0\": 3, \"x1\": 6, \"z1\": 3}}", asAgent: true).ReadValue<SectorsResult>()!.Sectors.Single();
            open = (part == "qa" ? read.Floor : read.Ceiling).StepHalf;
        });
        Exception? failure = CharacterizationRunner.Run(commandCase, static execution => execution.Exception);

        Assert.IsNull(failure, failure?.ToString());
        Assert.AreEqual(CommandRunOutcome.Completed, run!.Outcome, run.Message);
        CollectionAssert.AreEqual(before, after, "The four corners of the sector stay: those of the wall, and the corner of the open half that was not named.");

        int apex = before![(int)SectorEdge.XpZn];
        Assert.AreEqual(new StepHalfHeights(apex, apex + amount), open, run.ReadValue<JsonElement>().GetRawText());

        int[] Corners(Sector sector)
            => [.. Enumerable.Range(0, 4).Select(corner => (part == "qa" ? sector.Floor : sector.Ceiling).GetHeight((SectorEdge)corner))];
    }

    [TestMethod]
    public void ASplitOfAWallInAnOpeningSaysWhenTheSectorBehindCoversIt()
    {
        string?[]? notes = null;

        var commandCase = new CommandCase("SwitchTool3", string.Empty, Characterization.Selection.InRoom, Action: (editor, _) =>
        {
            Room hall = editor.Level.Rooms[FixtureLevel.HallSlot]!;
            RectangleInt2 opening = hall.Portals.First(static portal => portal.Direction is not PortalDirection.Floor and not PortalDirection.Ceiling).Area;
            RoomSectorPair behind = hall.GetSectorTryThroughPortal(opening.Start);

            notes = [Raise(), null];
            behind.Sector!.ExtraCeilingSplits.Add(new SectorSplit(behind.Sector.Ceiling.Max));
            notes[1] = Raise();

            string? Raise()
            {
                CommandRunResult run = HostRuns.Run(editor, SectorCommandIds.Raise, FormattableString.Invariant(
                    $"{{{Hall}, \"area\": {{\"x0\": {opening.X0}, \"z0\": {opening.Y0}, \"x1\": {opening.X0}, \"z1\": {opening.Y0}}}, \"part\": \"ceiling2\", \"amount\": 256}}"), asAgent: true);

                Assert.AreEqual(CommandRunOutcome.Completed, run.Outcome, run.Message);
                return run.ReadValue<JsonElement>().GetRawText();
            }
        });
        Exception? failure = CharacterizationRunner.Run(commandCase, static execution => execution.Exception);

        Assert.IsNull(failure, failure?.ToString());
        Assert.IsFalse(notes![0]!.Contains("Move the split of the sector behind", StringComparison.Ordinal), notes[0]);
        StringAssert.Contains(notes[1], "Move the split of the sector behind");
    }

    [TestMethod]
    public void ARaiseThatTheOtherHalfStopsSaysSo_AndHowManySectorsMoved()
    {
        const string DiagonalWall = Hall + ", \"area\": {\"x0\": 6, \"z0\": 3, \"x1\": 6, \"z1\": 3}";
        const string Neighbor = Hall + ", \"area\": {\"x0\": 7, \"z0\": 3, \"x1\": 7, \"z1\": 3}";
        const string WithItsNeighbor = Hall + ", \"area\": {\"x0\": 6, \"z0\": 3, \"x1\": 7, \"z1\": 3}";

        // Each half moves toward the other one, which it already touches; then away from it; then half of the way back is free.
        (string Json, int Changed, string? Note)[] runs =
        [
            ("{" + DiagonalWall + ", \"amount\": -512, \"part\": \"ws\", \"oppositeDiagonal\": true}", 0, "1 of 1 sectors did not move: (6, 3). The wall half of the ceiling (corner xnZp) is in the way: move that half first, without oppositeDiagonal."),
            ("{" + DiagonalWall + ", \"amount\": 512, \"part\": \"qa\", \"oppositeDiagonal\": true}", 0, "The wall half of the floor"),
            ("{" + DiagonalWall + ", \"amount\": 512, \"part\": \"ws\"}", 0, "The open half of the ceiling (corner xpZn) is in the way: move that half first, with oppositeDiagonal."),
            ("{" + DiagonalWall + ", \"amount\": -512, \"part\": \"qa\"}", 0, "The open half of the floor"),
            ("{" + DiagonalWall + ", \"amount\": -512, \"part\": \"ws\"}", 1, null),
            ("{" + DiagonalWall + ", \"amount\": -512, \"part\": \"ws\", \"oppositeDiagonal\": true}", 1, null),
            ("{" + WithItsNeighbor + ", \"amount\": -256, \"part\": \"ws\", \"oppositeDiagonal\": true}", 0, "The ceiling has no diagonal split"),
            ("{" + Neighbor + ", \"amount\": 256, \"part\": \"floor2\"}", 0, "There is no wall for the split: the floor is not higher than those beside it"),
            ("{" + Neighbor + ", \"amount\": 256, \"part\": \"floor3\"}", 0, "The split before this one does not exist yet"),
            ("{" + Neighbor + ", \"amount\": 25600}", 1, "moved by less than the amount: (7, 3). The ceiling is in the way")
        ];

        var answers = new List<(CommandRunResult Run, bool Changed)>();
        var commandCase = new CommandCase("SwitchTool3", string.Empty, Characterization.Selection.InRoom, Action: (editor, _) =>
        {
            Sector sector = editor.Level.Rooms[FixtureLevel.HallSlot]!.Sectors[6, 3];

            sector.Type = SectorType.Wall;
            sector.Floor.DiagonalSplit = DiagonalSplit.XnZp;
            sector.Ceiling.DiagonalSplit = DiagonalSplit.XnZp;

            foreach (string json in runs.Select(static run => run.Json))
            {
                string before = LevelTextDump.Create(editor.Level, LevelDumpOptions.WithoutUiState);

                answers.Add((HostRuns.Run(editor, SectorCommandIds.Raise, json, asAgent: true), before != LevelTextDump.Create(editor.Level, LevelDumpOptions.WithoutUiState)));
            }
        });

        Exception? failure = CharacterizationRunner.Run(commandCase, static execution => execution.Exception);

        Assert.IsNull(failure, failure?.ToString());

        for (int index = 0; index < runs.Length; index++)
        {
            (string json, int changed, string? note) = runs[index];
            (CommandRunResult run, bool levelChanged) = answers[index];
            SectorEditResult? result = run.ReadValue<SectorEditResult>();
            string notes = string.Join("\n", result?.Notes ?? []);

            Assert.AreEqual(CommandRunOutcome.Completed, run.Outcome, json + ": " + run.Message);
            Assert.AreEqual(changed, result?.SectorsChanged, json + ": " + notes);
            Assert.AreEqual(changed > 0, levelChanged, json);

            if (note is null)
                Assert.IsFalse(notes.Contains("sectors did not move", StringComparison.Ordinal) || notes.Contains("less than the amount", StringComparison.Ordinal), json + ": " + notes);
            else
                StringAssert.Contains(notes, note, json);
        }
    }

    [TestMethod]
    [DataRow("floor")]
    [DataRow("ceiling")]
    public void ADiagonalWallThatBecomesOpenKeepsNoHalfInTheOtherSurface(string kind)
    {
        CommandRunResult? run = null;
        (DiagonalSplit Floor, DiagonalSplit Ceiling)? left = null;
        var commandCase = new CommandCase("SwitchTool3", string.Empty, Characterization.Selection.InRoom, Action: (editor, _) =>
        {
            Sector sector = editor.Level.Rooms[FixtureLevel.HallSlot]!.Sectors[6, 3];

            sector.Type = SectorType.Wall;
            sector.Floor.DiagonalSplit = DiagonalSplit.XnZp;
            sector.Ceiling.DiagonalSplit = DiagonalSplit.XnZp;
            run = HostRuns.Run(editor, SectorCommandIds.SetKind, "{" + Hall + ", \"area\": {\"x0\": 6, \"z0\": 3, \"x1\": 6, \"z1\": 3}, \"kind\": \"" + kind + "\"}", asAgent: true);
            left = (sector.Floor.DiagonalSplit, sector.Ceiling.DiagonalSplit);
        });

        Exception? failure = CharacterizationRunner.Run(commandCase, static execution => execution.Exception);

        Assert.IsNull(failure, failure?.ToString());
        Assert.AreEqual(CommandRunOutcome.Completed, run?.Outcome, run?.Message);
        Assert.AreEqual((DiagonalSplit.None, DiagonalSplit.None), left);
    }

    [TestMethod]
    public void ACommandThatFindsNothingToChangeAnswersThatNoSectorChanged()
    {
        string area = "{" + Hall + ", " + Area + ", \"surface\": \"floor\"}";
        List<CoreRun> runs = RunCoresInTurn([(SectorCommandIds.Flatten, area), (SectorCommandIds.Flatten, area), (SectorCommandIds.Realign, area)], static _ => { });

        Assert.IsTrue(runs[0].Changed);
        Assert.IsTrue(runs[0].Result.ReadValue<SectorEditResult>()?.SectorsChanged > 0);

        foreach (CoreRun run in runs.Skip(1))
        {
            Assert.AreEqual(CommandRunOutcome.Completed, run.Result.Outcome, run.Result.Message);
            Assert.IsFalse(run.Changed);
            Assert.AreEqual(0, run.Result.ReadValue<SectorEditResult>()?.SectorsChanged);
        }
    }

    [TestMethod]
    public void ARaiseByAnArrowThatNamesNoCornerOfTheMovingHalfIsRefused_WithNoStep()
    {
        (string Json, string Case)[] cases =
        [
            // A surface with no split has no step half, so the keys for the diagonal step move nothing of it by an edge.
            ("{" + Hall + ", \"area\": {\"x0\": 5, \"z0\": 3, \"x1\": 5, \"z1\": 3}, \"amount\": 256, \"part\": \"qa\", \"oppositeDiagonal\": true, \"arrow\": \"edgeN\"}", "step half of a plain floor"),

            // The step at (3, 2) has its main half at xnZp; the corner xpZn is the apex of the step half only.
            ("{" + Hall + ", \"area\": {\"x0\": 3, \"z0\": 2, \"x1\": 3, \"z1\": 2}, \"amount\": 256, \"part\": \"qa\", \"arrow\": \"cornerSE\", \"halves\": [{\"x\": 3, \"z\": 2, \"corner\": \"xnZp\"}]}", "main half by the apex of the step half")
        ];

        foreach ((string json, string what) in cases)
        {
            List<CoreRun> runs = RunCoresInTurn([(SectorCommandIds.Raise, json)], static _ => { });

            Assert.AreEqual(CommandRunOutcome.Unavailable, runs[0].Result.Outcome, what + ": " + runs[0].Result.Message);
            StringAssert.Contains(runs[0].Result.Message ?? string.Empty, "choose another arrow", what);
            Assert.IsFalse(runs[0].Changed, what);
            Assert.AreEqual(0, runs[0].Steps, what);
        }
    }

    [TestMethod]
    public void DetachingHalvesSkipsTheSurfacesWithNoSplitUnderAPortal_AndRefusesAnAreaWithNothingToDetach()
    {
        // The ceiling portal of the hall covers x 3 to 5 at z 6 and 7; the column x 2 beside it has a plain ceiling.
        const string Mixed = "\"area\": {\"x0\": 2, \"z0\": 6, \"x1\": 5, \"z1\": 7}";
        const string UnderThePortal = "\"area\": {\"x0\": 3, \"z0\": 6, \"x1\": 5, \"z1\": 7}";
        bool portalSectorsKept = false;

        List<CoreRun> runs = RunCoresInTurn(
            [
                (SectorCommandIds.DetachHalves, "{" + Hall + ", " + UnderThePortal + ", \"surface\": \"ceiling\"}"),
                (SectorCommandIds.DetachHalves, "{" + Hall + ", " + Mixed + ", \"surface\": \"ceiling\"}")
            ],
            level =>
            {
                Room hall = level.Rooms[FixtureLevel.HallSlot];
                portalSectorsKept = Enumerable.Range(3, 3).SelectMany(x => new[] { hall.Sectors[x, 6], hall.Sectors[x, 7] }).All(static sector => sector.Ceiling.DiagonalSplit == DiagonalSplit.None);
            });

        Assert.AreEqual(CommandRunOutcome.Unavailable, runs[0].Result.Outcome, runs[0].Result.Message);
        Assert.IsFalse(runs[0].Changed, "An area under the portal only has nothing to detach.");
        Assert.AreEqual(0, runs[0].Steps);

        Assert.AreEqual(CommandRunOutcome.Completed, runs[1].Result.Outcome, runs[1].Result.Message);
        Assert.AreEqual(1, runs[1].Steps);
        CollectionAssert.AreEqual(new[] { 6, 7 }, runs[1].Result.ReadValue<SectorEditResult>()?.Halves?.Select(static half => half.Z).ToArray(), "The answer names the two plain sectors.");
        Assert.IsTrue(runs[1].Result.ReadValue<SectorEditResult>()?.Halves?.All(static half => half.X == 2), "Only the column beside the portal changed.");
        Assert.IsTrue(portalSectorsKept, "The ceilings under the portal keep no split.");
    }

    [TestMethod]
    public void JoiningDetachedHalvesMakesEveryStepHalfFlatAgain_InOneUndoStepAndNamingTheSameHalves()
    {
        string json = "{" + Hall + ", " + Area + ", \"surface\": \"floor\"}";
        bool anyDetached = true;

        List<CoreRun> runs = RunCoresInTurn(
            [(SectorCommandIds.DetachHalves, json), (SectorCommandIds.JoinHalves, json), (SectorCommandIds.JoinHalves, json)],
            level =>
            {
                Room hall = level.Rooms[FixtureLevel.HallSlot];
                anyDetached = Enumerable.Range(2, 4).SelectMany(x => Enumerable.Range(2, 3).Select(z => hall.Sectors[x, z])).Any(static sector => sector.Floor.StepHalfDetached);
            });

        Assert.AreEqual(CommandRunOutcome.Completed, runs[0].Result.Outcome, runs[0].Result.Message);
        Assert.AreEqual(CommandRunOutcome.Completed, runs[1].Result.Outcome, runs[1].Result.Message);
        Assert.AreEqual(1, runs[0].Steps);
        Assert.AreEqual(1, runs[1].Steps);
        Assert.IsTrue(runs[1].Changed);
        CollectionAssert.AreEqual(runs[0].Result.ReadValue<SectorEditResult>()?.Halves?.ToArray(), runs[1].Result.ReadValue<SectorEditResult>()?.Halves?.ToArray(), "The join names the halves that the detach made.");
        Assert.IsFalse(anyDetached, "Every step half is flat at its apex again.");

        Assert.AreEqual(CommandRunOutcome.Unavailable, runs[2].Result.Outcome, "A second join has nothing to join.");
        Assert.IsFalse(runs[2].Changed);
        Assert.AreEqual(0, runs[2].Steps);
    }

    private sealed record CoreRun(CommandRunResult Result, int Steps, bool Changed);

    // Runs cores one after another on the fixture as an agent, with the sectors selected, and answers each run with the undo steps that it recorded and whether it changed the level.
    // The inspection reads the level after the last run.
    private static List<CoreRun> RunCoresInTurn((string Id, string Json)[] cores, Action<Level> inspect)
    {
        var runs = new List<CoreRun>(cores.Length);

        var commandCase = new CommandCase("SwitchTool3", string.Empty, Characterization.Selection.InSectors, Action: (editor, _) =>
        {
            foreach ((string id, string json) in cores)
            {
                string before = LevelTextDump.Create(editor.Level, LevelDumpOptions.WithoutUiState);
                int stepsBefore = editor.UndoManager.Bridge.History.UndoDescriptions.Count;
                CommandRunResult result = HostRuns.Run(editor, id, json, asAgent: true);

                runs.Add(new CoreRun(result, editor.UndoManager.Bridge.History.UndoDescriptions.Count - stepsBefore, before != LevelTextDump.Create(editor.Level, LevelDumpOptions.WithoutUiState)));
            }

            inspect(editor.Level);
        });
        Exception? failure = CharacterizationRunner.Run(commandCase, static execution => execution.Exception);

        Assert.IsNull(failure, failure?.ToString());
        Assert.AreEqual(cores.Length, runs.Count);
        return runs;
    }

    // The lines of the level dump for the sectors of the hall between the two columns of the cells.
    private static List<string> LinesOfTheGap(string dump)
        => [.. dump.Split('\n').Where(static line => Regex.IsMatch(line, @"^room\[0\] sector\[[34],[234]\] "))];

    [TestMethod]
    public void TheCoreThatAddsAPortalRunsWithStrictDialogs_WhenOneRoomCanBeConnected()
    {
        Characterization.Selection selection = CommandCases.Find("AddPortal").Selection;
        string json = "{" + Hall + ", \"area\": {\"x0\": 6, \"z0\": 4, \"x1\": 6, \"z1\": 5}}";
        StrictCoreRun run = StrictCoreRuns.Run(selection, SectorCommandIds.AddPortal, json);

        Assert.AreEqual(CommandRunOutcome.Completed, run.Result.Outcome, run.Result.Message);
        Assert.IsTrue(run.ChangedLevel);
        run.AssertShowedNothing("geometry.add-portal");
    }

    // The free ceiling of the hall has one room above it. A second room at the same place (a copy of the upper room, in the first free slot) makes two candidates.
    private const int TwinSlot = 5;
    private const string PortalArea = "\"area\": {\"x0\": 6, \"z0\": 4, \"x1\": 6, \"z1\": 5}";

    private sealed record PortalRun(CommandRunResult Result, bool Changed, bool PortalToTwin, bool PortalToUpper, int Steps, int Toasts, int Windows, int ServiceCalls);

    private static PortalRun RunAddPortalWithTwoCandidates(string rest)
    {
        using var strict = new DialogServiceScope(strict: true);

        CommandRunResult? result = null;
        bool portalToTwin = false;
        bool portalToUpper = false;
        int steps = 0;

        var commandCase = new CommandCase(
            "SwitchTool3",
            string.Empty,
            CommandCases.Find("AddPortal").Selection,
            Setup: (editor, _) =>
            {
                Room twin = editor.Level.Rooms[FixtureLevel.UpperSlot].Clone(editor.Level);

                Assert.AreEqual(TwinSlot, editor.Level.AssignRoomToFree(twin), "The copy of the upper room takes the first free slot.");
            },
            Action: (editor, _) =>
            {
                int stepsBefore = editor.UndoManager.Bridge.History.UndoDescriptions.Count;
                string json = "{" + Hall + ", " + PortalArea + (rest.Length == 0 ? string.Empty : ", " + rest) + "}";

                result = HostRuns.Run(editor, SectorCommandIds.AddPortal, json, asAgent: true);
                steps = editor.UndoManager.Bridge.History.UndoDescriptions.Count - stepsBefore;
                portalToTwin = editor.Level.Rooms[FixtureLevel.HallSlot].Portals.Any(portal => portal.AdjoiningRoom == editor.Level.Rooms[TwinSlot]);
                portalToUpper = editor.Level.Rooms[FixtureLevel.HallSlot].Portals.Any(portal => portal.AdjoiningRoom == editor.Level.Rooms[FixtureLevel.UpperSlot] && portal.Area.X0 == 6);
            });

        return CharacterizationRunner.Run(
            commandCase,
            execution => new PortalRun(
                result ?? throw new InvalidOperationException("The command did not run: " + execution.Exception),
                execution.DumpBefore != execution.DumpAfter,
                portalToTwin,
                portalToUpper,
                steps,
                execution.Messages.Count,
                execution.RefusedWindows.Length,
                strict.Calls));
    }

    [TestMethod]
    public void TheCoreThatAddsAPortalRefusesTwoCandidatesWithoutADestination_AndNamesBothSlots()
    {
        PortalRun run = RunAddPortalWithTwoCandidates(string.Empty);

        Assert.AreEqual(CommandRunOutcome.Unavailable, run.Result.Outcome, run.Result.Message);
        StringAssert.Contains(run.Result.Message ?? string.Empty, "destination");
        StringAssert.Contains(run.Result.Message ?? string.Empty, FixtureLevel.UpperSlot.ToString(CultureInfo.InvariantCulture));
        StringAssert.Contains(run.Result.Message ?? string.Empty, TwinSlot.ToString(CultureInfo.InvariantCulture));
        Assert.IsFalse(run.Changed, "Nothing changed.");
        Assert.AreEqual(0, run.Steps);
        Assert.AreEqual(0, run.Toasts + run.Windows + run.ServiceCalls, "No dialog and no toast: the destination is an argument, not a question.");
    }

    [TestMethod]
    public void TheCoreThatAddsAPortalLeadsToTheDestinationThatIsGiven_InOneUndoStep()
    {
        PortalRun run = RunAddPortalWithTwoCandidates("\"destination\": " + TwinSlot);

        Assert.AreEqual(CommandRunOutcome.Completed, run.Result.Outcome, run.Result.Message);
        Assert.IsTrue(run.Changed);
        Assert.IsTrue(run.PortalToTwin, "The portal leads to the destination.");
        Assert.IsFalse(run.PortalToUpper, "It does not lead to the other candidate.");
        Assert.AreEqual(1, run.Steps);
        Assert.AreEqual(0, run.Toasts + run.Windows + run.ServiceCalls);
    }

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
            Setup: (editor, _) => Assert.AreEqual(TwinSlot, editor.Level.AssignRoomToFree(editor.Level.Rooms[FixtureLevel.UpperSlot].Clone(editor.Level))),
            Action: (editor, _) =>
            {
                Room twin = editor.Level.Rooms[TwinSlot];
                int stepsBefore = editor.UndoManager.Bridge.History.UndoDescriptions.Count;
                GeometryInteractiveCommands.AddPortal(
                    new CommandArgs { Editor = editor, Window = null },
                    new SectorServices(new EditorAccessor(() => editor)),
                    (candidates, window) =>
                    {
                        offered = candidates.Contains(twin) && candidates.Contains(editor.Level.Rooms[FixtureLevel.UpperSlot]);

                        return answer(twin);
                    });

                steps = editor.UndoManager.Bridge.History.UndoDescriptions.Count - stepsBefore;
                portalToTwin = editor.Level.Rooms[FixtureLevel.HallSlot].Portals.Any(portal => portal.AdjoiningRoom == twin);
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

            var commandCase = new CommandCase("SwitchTool3", string.Empty, Characterization.Selection.InSectors, Action: (editor, _) =>
            {
                editor.Settings.SetAsync(ViewportSettings.RaiseConnectedDiagonalHalves, option).Wait();
                int stepsBefore = editor.UndoManager.Bridge.History.UndoDescriptions.Count;

                GeometryInteractiveCommands.Raise(new CommandArgs { Editor = editor, Window = null }, SectorVerticalPart.QA, 1, false, false);

                apex = editor.Level.Rooms[FixtureLevel.HallSlot]!.Sectors[3, 2].Floor.XpZn;
                steps = editor.UndoManager.Bridge.History.UndoDescriptions.Count - stepsBefore;
            });
            Exception? failure = CharacterizationRunner.Run(commandCase, static execution => execution.Exception);

            Assert.IsNull(failure, failure?.ToString());
            Assert.AreEqual(expectedApex, apex, $"option {option}: the level half of the step");
            Assert.AreEqual(1, steps, $"option {option}: one undo step");
        }
    }

    [TestMethod]
    public void TheCoreThatAddsAPortalRefusesADestinationThatIsNoCandidate()
    {
        PortalRun run = RunAddPortalWithTwoCandidates("\"destination\": " + FixtureLevel.IslandSlot);

        Assert.AreEqual(CommandRunOutcome.Unavailable, run.Result.Outcome, run.Result.Message);
        StringAssert.Contains(run.Result.Message ?? string.Empty, "no possible room candidates");
        Assert.IsFalse(run.Changed);
        Assert.AreEqual(0, run.Toasts + run.Windows + run.ServiceCalls);
    }

    [TestMethod]
    public void ACoreThatIsGivenWrongArgumentsOrCannotRunEndsWithoutAnyBox()
    {
        (string Id, string Json, Characterization.Selection Selection, CommandRunOutcome Outcome, string Message)[] cases =
        [
            (SectorCommandIds.SetKind, "{\"room\": 99, " + Area + ", \"kind\": \"wall\"}", Characterization.Selection.InSectors, CommandRunOutcome.InvalidArguments, "Room 99 does not exist"),
            (SectorCommandIds.SetKind, "{" + Hall + ", \"area\": {\"x0\": 0, \"z0\": 0, \"x1\": 500, \"z1\": 1}, \"kind\": \"wall\"}", Characterization.Selection.InSectors, CommandRunOutcome.InvalidArguments, "is not inside room 0"),
            (SectorCommandIds.SetKind, "{" + Hall + ", \"area\": {\"x0\": 5, \"z0\": 2, \"x1\": 2, \"z1\": 4}, \"kind\": \"wall\"}", Characterization.Selection.InSectors, CommandRunOutcome.InvalidArguments, "is empty"),
            (SectorCommandIds.SetKind, "{" + Hall + ", " + Area + ", \"kind\": \"roof\"}", Characterization.Selection.InSectors, CommandRunOutcome.InvalidArguments, "kind"),
            (SectorCommandIds.SetKind, "{" + Hall + "}", Characterization.Selection.InSectors, CommandRunOutcome.InvalidArguments, "area"),
            (SectorCommandIds.Raise, "{" + Hall + ", " + Area + ", \"amount\": 0}", Characterization.Selection.InSectors, CommandRunOutcome.InvalidArguments, "must not be zero"),
            (SectorCommandIds.Realign, "{" + Hall + ", " + Area + ", \"surface\": \"floor\", \"stepHeight\": 0}", Characterization.Selection.InSectors, CommandRunOutcome.InvalidArguments, "step height"),
            (SectorCommandIds.AddPortal, "{" + Hall + ", " + Area + ", \"destination\": 99}", Characterization.Selection.InSectors, CommandRunOutcome.InvalidArguments, "Room 99 does not exist"),
            (SectorCommandIds.AddPortal, "{" + Hall + ", \"area\": {\"x0\": 0, \"z0\": 0, \"x1\": 0, \"z1\": 0}}", Characterization.Selection.InSectors, CommandRunOutcome.Unavailable, "four room's corners"),
            (SectorCommandIds.SetFlag, "{" + Hall + ", " + Area + ", \"flag\": \"monkeyswing\"}", Characterization.Selection.Legacy, CommandRunOutcome.Unavailable, "Monkeyswing is not supported in current game version."),
            (SectorCommandIds.SetFlag, "{" + Hall + ", " + Area + ", \"flag\": \"beetle\"}", Characterization.Selection.Legacy, CommandRunOutcome.Unavailable, "This flag is not supported in current game version."),
            (SectorCommandIds.SetKind, "{" + Hall + ", " + Area + ", \"cells\": [{\"x0\": 2, \"z0\": 2, \"x1\": 3, \"z1\": 3}], \"kind\": \"wall\"}", Characterization.Selection.InSectors, CommandRunOutcome.InvalidArguments, "must be the bounds of the cells"),
            (SectorCommandIds.SetKind, "{" + Hall + ", " + Area + ", \"cells\": [], \"kind\": \"wall\"}", Characterization.Selection.InSectors, CommandRunOutcome.InvalidArguments, "hold no rectangle"),
            (SectorCommandIds.SetKind, "{" + Hall + ", " + Area + ", \"cells\": [{\"x0\": 2, \"z0\": 2, \"x1\": 5, \"z1\": 4}, {\"x0\": 0, \"z0\": 0, \"x1\": 500, \"z1\": 0}], \"kind\": \"wall\"}", Characterization.Selection.InSectors, CommandRunOutcome.InvalidArguments, "is not inside room 0"),
            (SectorCommandIds.Flatten, "{" + Hall + ", " + Columns + ", \"surface\": \"floor\"}", Characterization.Selection.InSectors, CommandRunOutcome.InvalidArguments, "need the area")
        ];

        foreach ((string id, string json, Characterization.Selection selection, CommandRunOutcome outcome, string message) in cases)
        {
            StrictCoreRun run = StrictCoreRuns.Run(selection, id, json);
            string what = id + " " + json;

            Assert.AreEqual(outcome, run.Result.Outcome, what + ": " + run.Result.Message);
            StringAssert.Contains(run.Result.Message ?? string.Empty, message, what);
            Assert.IsFalse(run.ChangedLevel, what + " changed the level.");
            run.AssertShowedNothing(what);
        }
    }

    // The interactive command calls the same core, so this compares the core with the interactive command over the same core: it proves how the selection and the clicks become arguments. That the
    // interactive body still does what it did before the move is the business of the characterization goldens, which run through both drivers.
    [TestMethod]
    [DynamicData(nameof(Pairs), DynamicDataSourceType.Property, DynamicDataDisplayName = nameof(DisplayName))]
    public void TheCoreChangesTheLevelAsTheInteractiveCommandDoes(string interactive, string core, string rest)
    {
        CommandCase commandCase = CommandCases.Find(interactive);
        RectangleInt2 sectors = commandCase.Selection.Sectors ?? throw new InvalidOperationException("The case of " + interactive + " selects no sectors.");
        string json = "{" + Hall + ", \"area\": {\"x0\": " + sectors.X0 + ", \"z0\": " + sectors.Y0 + ", \"x1\": " + sectors.X1 + ", \"z1\": " + sectors.Y1 + "}" + (rest.Length == 0 ? string.Empty : ", " + rest) + "}";

        List<string> expected = CharacterizationRunner.Run(commandCase, static execution => LineDiff.Compare(execution.DumpBefore, execution.DumpAfter));
        StrictCoreRun run = StrictCoreRuns.Run(commandCase.Selection, core, json);

        Assert.AreEqual(CommandRunOutcome.Completed, run.Result.Outcome, core + ": " + run.Result.Message);
        Assert.IsTrue(expected.Count > 0, interactive + " changes the level, so the comparison says something.");
        CollectionAssert.AreEqual(expected, LineDiff.Compare(run.DumpBefore, run.DumpAfter), $"{core} {json} changed the level differently from {interactive}.");
    }

    [TestMethod]
    public void ASeedMakesTheRandomCoresRepeatable()
    {
        foreach (bool sharp in new[] { false, true })
        {
            string json = "{" + Hall + ", " + Area + ", \"surface\": \"floor\", \"direction\": \"up\", \"sharp\": " + (sharp ? "true" : "false") + ", \"seed\": 12345}";
            StrictCoreRun first = StrictCoreRuns.Run(Characterization.Selection.InSectors, SectorCommandIds.Randomize, json);
            StrictCoreRun second = StrictCoreRuns.Run(Characterization.Selection.InSectors, SectorCommandIds.Randomize, json);

            Assert.AreEqual(CommandRunOutcome.Completed, first.Result.Outcome, first.Result.Message);
            Assert.IsTrue(first.ChangedLevel, "The run changed the level, so the comparison says something (sharp: " + sharp + ").");
            first.AssertShowedNothing("geometry.randomize");
            Assert.AreEqual(first.DumpAfter, second.DumpAfter, "The same seed gives the same level (sharp: " + sharp + ").");
        }
    }

    [TestMethod]
    public void ACoreWhoseEditorEventFailsEndsTheRunAsFailedWithoutABox_AndKeepsTheChangeAsOneUndoStep()
    {
        // A view that fails when it hears the change is the outside world that fails after the level changed: the run is Failed, nothing is shown, and the change stays one step that undo can take back.
        string json = "{" + Hall + ", " + Area + ", \"kind\": \"wall\"}";
        CommandRunResult? result = null;
        int steps = 0;

        var commandCase = new CommandCase("SwitchTool3", string.Empty, Characterization.Selection.InSectors, Action: (editor, _) =>
        {
            int stepsBefore = editor.UndoManager.Bridge.History.UndoDescriptions.Count;

            editor.EditorEventRaised += eventObject =>
            {
                if (eventObject is Editor.RoomSectorPropertiesChangedEvent)
                    throw new InvalidOperationException("The view failed.");
            };

            result = HostRuns.Run(editor, SectorCommandIds.SetKind, json, asAgent: true);
            steps = editor.UndoManager.Bridge.History.UndoDescriptions.Count - stepsBefore;
        });

        using var strict = new DialogServiceScope(strict: true);

        (int toasts, int windows) = CharacterizationRunner.Run(commandCase, static execution => (execution.Messages.Count, execution.RefusedWindows.Length));

        Assert.AreEqual(CommandRunOutcome.Failed, result?.Outcome);
        StringAssert.Contains(result?.Exception?.Message ?? string.Empty, "The view failed.");
        Assert.AreEqual(1, steps, "The change stays as one step.");
        Assert.AreEqual(0, toasts);
        Assert.AreEqual(0, windows);
        Assert.AreEqual(0, strict.Calls);
    }

    [TestMethod]
    public void ACoreOnARoomThatIsNotSelectedIsOneUndoStepOfThatRoom()
    {
        // The hall is selected; the core edits the annex. The undo step must restore the annex (before, the edits pushed the undo step of the selected room).
        AssertOneUndoStep(SectorCommandIds.SetKind, "{\"room\": " + FixtureLevel.AnnexSlot + ", \"area\": {\"x0\": 3, \"z0\": 3, \"x1\": 3, \"z1\": 3}, \"kind\": \"wall\"}");

        // A smooth raise on the annex was tried here too: its undo restores every sector but leaves the mesh of the flipped room as the edit rebuilt it (room[3] geometry line). That gap of the
        // legacy undo of a smooth edit through portals is the same for the selected room; it is not a property of the core, so it is not pinned here.
    }

    private static void AssertOneUndoStep(string id, string json)
    {
        string before = string.Empty;
        string changed = string.Empty;
        string undone = string.Empty;
        int steps = 0;

        var commandCase = new CommandCase("SwitchTool3", string.Empty, Characterization.Selection.InSectors, Action: (editor, _) =>
        {
            before = LevelTextDump.Create(editor.Level, LevelDumpOptions.WithoutUiState);

            int stepsBefore = editor.UndoManager.Bridge.History.UndoDescriptions.Count;

            HostRuns.RunToCompletion(editor, id, json);
            changed = LevelTextDump.Create(editor.Level, LevelDumpOptions.WithoutUiState);
            steps = editor.UndoManager.Bridge.History.UndoDescriptions.Count - stepsBefore;

            HostRuns.RunToCompletion(editor, "edit.undo");
            undone = LevelTextDump.Create(editor.Level, LevelDumpOptions.WithoutUiState);
        });

        Exception? failure = CharacterizationRunner.Run(commandCase, static execution => execution.Exception);

        Assert.IsNull(failure, failure?.ToString());
        Assert.AreNotEqual(before, changed, id + " changed the annex.");
        Assert.AreEqual(1, steps, id + " is one step of the history.");
        Assert.AreEqual(before, undone, "The undo of " + id + " restored the level.");
    }
}
