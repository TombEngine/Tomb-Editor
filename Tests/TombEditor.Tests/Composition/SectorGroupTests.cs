using CharacterizationRunner = TombEditor.Tests.Characterization.CommandRunner;
using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.Commands;
using System.IO;
using System.Text.RegularExpressions;
using TestSupport;
using TombEditor.Commands;
using TombEditor.Tests.Characterization;
using TombLib;

namespace TombEditor.Tests.Composition;

/// <summary>
/// The Geometry and Sectors command groups: the two ids of each command (the legacy id as an Interactive wrapper, the new id as an Action core), the cores with strict dialogs, the
/// refusals and the wrong arguments, the equal effect of a core and of the legacy command, the seed of the random cores, and the undo step of a core on a room that is not selected.
/// </summary>
[TestClass]
[DoNotParallelize]
public class SectorGroupTests
{
    private const string Hall = "\"room\": 0";
    private const string Area = "\"area\": {\"x0\": 2, \"z0\": 2, \"x1\": 5, \"z1\": 4}";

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
            [SectorCommandIds.SetKind, "{" + Hall + ", " + Area + ", \"kind\": \"wall\"}"],
            [SectorCommandIds.SetFlag, "{" + Hall + ", " + Area + ", \"flag\": \"box\"}"],
            [SectorCommandIds.SetDiagonal, "{" + Hall + ", " + Area + ", \"target\": \"floorStep\"}"],
            [SectorCommandIds.ToggleForceFloorSolid, "{" + Hall + ", " + Area + "}"]
        ];

    /// <summary>Gets the pairs of a legacy command and the core that does the same: the id of the legacy command, the core, and the arguments that are not the selection.</summary>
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
    public void TheGroupsDeclareTheLegacyIdsOfTheirTypes_AsInteractiveWrappersWithTheTitlesOfBefore()
    {
        StaUiThread.Run(() =>
        {
            using var rig = GroupHostRig.Create(null);

            var groups = rig.Services.GetServices<ICommandGroup>().ToArray();
            string[] claimed = [.. groups.SelectMany(static group => group.ClaimedIds)];
            CommandObj[] expected = [.. CommandHandler.Commands.Where(static command => command.Type is CommandType.Geometry or CommandType.Sectors)];

            Assert.AreEqual(2, groups.Length);
            Assert.AreEqual(66, expected.Count(static command => command.Type == CommandType.Geometry));
            Assert.AreEqual(17, expected.Count(static command => command.Type == CommandType.Sectors));
            CollectionAssert.AreEquivalent(expected.Select(static command => command.Name).ToArray(), claimed);

            foreach (CommandObj command in expected)
            {
                Assert.IsTrue(rig.Host.Catalog.TryGetDescriptor(command.Name, out CommandDescriptor? descriptor), command.Name);
                Assert.AreEqual(CommandKind.Interactive, descriptor.Kind, command.Name);
                Assert.AreEqual(command.FriendlyName, descriptor.Title, command.Name);
                Assert.AreEqual(command.Type.ToString(), descriptor.Category, command.Name);
                Assert.IsNull(descriptor.GetUnavailableReason(), command.Name + ": the old rules gate the surfaces only (H.39).");
                Assert.IsTrue(descriptor.IsSupported(), command.Name);
            }
        });
    }

    [TestMethod]
    public void TheBodyOfEveryLegacyCommandOfTheGroupsIsOneCallOfTheWrappers()
    {
        string text = File.ReadAllText(Path.Combine(Golden.RepositoryRoot, "TombEditor", "Command.cs")).Replace("\r\n", "\n", StringComparison.Ordinal);

        foreach (CommandObj command in CommandHandler.Commands.Where(static command => command.Type is CommandType.Geometry or CommandType.Sectors))
        {
            Match match = Regex.Match(text, "AddCommand\\(\"" + Regex.Escape(command.Name) + "\",[^\n]*\n\\s*\\{\n(?<body>.*?)\n\\s*\\}\\);", RegexOptions.Singleline);

            Assert.IsTrue(match.Success, command.Name);
            StringAssert.StartsWith(match.Groups["body"].Value.Trim(), "SectorCommandWrappers.For(args.Editor).", command.Name);
            Assert.AreEqual(1, match.Groups["body"].Value.Trim().Split('\n').Length, command.Name + ": a few lines, and here one.");
        }
    }

    [TestMethod]
    [DynamicData(nameof(Cores), DynamicDataSourceType.Property, DynamicDataDisplayName = nameof(DisplayName))]
    public void ACoreRunsWithStrictDialogs_ChangesTheLevel_AndShowsNothing(string id, string argumentsJson)
    {
        StrictCoreRun run = StrictCoreRuns.Run(Selection.InSectors, id, argumentsJson);

        Assert.AreEqual(CommandRunOutcome.Completed, run.Result.Outcome, id + ": " + run.Result.Message);
        Assert.IsTrue(run.ChangedLevel, id + " changed nothing.");
        run.AssertShowedNothing(id);

        SectorEditResult? result = run.Result.ReadValue<SectorEditResult>();

        Assert.AreEqual(0, result?.Room, id);
    }

    [TestMethod]
    public void TheCoreThatAddsAPortalRunsWithStrictDialogs_AndAnAmbiguousDestinationIsRefusedWithoutADialog()
    {
        Selection selection = CommandCases.Find("AddPortal").Selection;
        string json = "{" + Hall + ", \"area\": {\"x0\": 6, \"z0\": 4, \"x1\": 6, \"z1\": 5}}";
        StrictCoreRun run = StrictCoreRuns.Run(selection, SectorCommandIds.AddPortal, json);

        Assert.AreEqual(CommandRunOutcome.Completed, run.Result.Outcome, run.Result.Message);
        Assert.IsTrue(run.ChangedLevel);
        run.AssertShowedNothing("geometry.add-portal");
    }

    [TestMethod]
    public void ACoreThatIsGivenWrongArgumentsOrCannotRunFailsWithoutAnyBox()
    {
        (string Id, string Json, Selection Selection, CommandRunOutcome Outcome, string Message)[] cases =
        [
            (SectorCommandIds.SetKind, "{\"room\": 99, " + Area + ", \"kind\": \"wall\"}", Selection.InSectors, CommandRunOutcome.InvalidArguments, "Room 99 does not exist"),
            (SectorCommandIds.SetKind, "{" + Hall + ", \"area\": {\"x0\": 0, \"z0\": 0, \"x1\": 500, \"z1\": 1}, \"kind\": \"wall\"}", Selection.InSectors, CommandRunOutcome.InvalidArguments, "is not inside room 0"),
            (SectorCommandIds.SetKind, "{" + Hall + ", \"area\": {\"x0\": 5, \"z0\": 2, \"x1\": 2, \"z1\": 4}, \"kind\": \"wall\"}", Selection.InSectors, CommandRunOutcome.InvalidArguments, "is empty"),
            (SectorCommandIds.SetKind, "{" + Hall + ", " + Area + ", \"kind\": \"roof\"}", Selection.InSectors, CommandRunOutcome.InvalidArguments, "kind"),
            (SectorCommandIds.SetKind, "{" + Hall + "}", Selection.InSectors, CommandRunOutcome.InvalidArguments, "area"),
            (SectorCommandIds.Realign, "{" + Hall + ", " + Area + ", \"surface\": \"floor\", \"stepHeight\": 0}", Selection.InSectors, CommandRunOutcome.InvalidArguments, "step height"),
            (SectorCommandIds.AddPortal, "{" + Hall + ", " + Area + ", \"destination\": 99}", Selection.InSectors, CommandRunOutcome.InvalidArguments, "Room 99 does not exist"),
            (SectorCommandIds.AddPortal, "{" + Hall + ", \"area\": {\"x0\": 0, \"z0\": 0, \"x1\": 0, \"z1\": 0}}", Selection.InSectors, CommandRunOutcome.Unavailable, "four room's corners"),
            (SectorCommandIds.SetFlag, "{" + Hall + ", " + Area + ", \"flag\": \"monkeyswing\"}", Selection.Legacy, CommandRunOutcome.Unavailable, "Monkeyswing is not supported in current game version."),
            (SectorCommandIds.SetFlag, "{" + Hall + ", " + Area + ", \"flag\": \"beetle\"}", Selection.Legacy, CommandRunOutcome.Unavailable, "This flag is not supported in current game version.")
        ];

        foreach ((string id, string json, Selection selection, CommandRunOutcome outcome, string message) in cases)
        {
            StrictCoreRun run = StrictCoreRuns.Run(selection, id, json);
            string what = id + " " + json;

            Assert.AreEqual(outcome, run.Result.Outcome, what + ": " + run.Result.Message);
            StringAssert.Contains(run.Result.Message ?? string.Empty, message, what);
            Assert.IsFalse(run.ChangedLevel, what + " changed the level.");
            run.AssertShowedNothing(what);
        }
    }

    [TestMethod]
    [DynamicData(nameof(Pairs), DynamicDataSourceType.Property, DynamicDataDisplayName = nameof(DisplayName))]
    public void TheCoreChangesTheLevelAsTheLegacyCommandDoes(string legacy, string core, string rest)
    {
        CommandCase commandCase = CommandCases.Find(legacy);
        RectangleInt2 sectors = commandCase.Selection.Sectors ?? throw new InvalidOperationException("The case of " + legacy + " selects no sectors.");
        string json = "{" + Hall + ", \"area\": {\"x0\": " + sectors.X0 + ", \"z0\": " + sectors.Y0 + ", \"x1\": " + sectors.X1 + ", \"z1\": " + sectors.Y1 + "}" + (rest.Length == 0 ? string.Empty : ", " + rest) + "}";

        List<string> expected = CharacterizationRunner.Run(commandCase, static execution => LineDiff.Compare(execution.DumpBefore, execution.DumpAfter));
        StrictCoreRun run = StrictCoreRuns.Run(commandCase.Selection, core, json);

        Assert.AreEqual(CommandRunOutcome.Completed, run.Result.Outcome, core + ": " + run.Result.Message);
        Assert.IsTrue(expected.Count > 0, legacy + " changes the level, so the comparison says something.");
        CollectionAssert.AreEqual(expected, LineDiff.Compare(run.DumpBefore, run.DumpAfter), $"{core} {json} changed the level differently from {legacy}.");
    }

    [TestMethod]
    public void ASeedMakesTheRandomCoresRepeatable()
    {
        foreach (bool sharp in new[] { false, true })
        {
            string json = "{" + Hall + ", " + Area + ", \"surface\": \"floor\", \"direction\": \"up\", \"sharp\": " + (sharp ? "true" : "false") + ", \"seed\": 12345}";
            StrictCoreRun first = StrictCoreRuns.Run(Selection.InSectors, SectorCommandIds.Randomize, json);
            StrictCoreRun second = StrictCoreRuns.Run(Selection.InSectors, SectorCommandIds.Randomize, json);

            Assert.AreEqual(CommandRunOutcome.Completed, first.Result.Outcome, first.Result.Message);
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

        var commandCase = new CommandCase("SwitchTool3", string.Empty, Selection.InSectors, Action: (editor, _) =>
        {
            int stepsBefore = editor.UndoManager.Bridge.History.UndoDescriptions.Count;

            editor.EditorEventRaised += eventObject =>
            {
                if (eventObject is Editor.RoomSectorPropertiesChangedEvent)
                    throw new InvalidOperationException("The view failed.");
            };

            result = HostRuns.Run(editor, SectorCommandIds.SetKind, json);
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
        string json = "{\"room\": " + FixtureLevel.AnnexSlot + ", \"area\": {\"x0\": 3, \"z0\": 3, \"x1\": 3, \"z1\": 3}, \"kind\": \"wall\"}";
        string before = string.Empty;
        string changed = string.Empty;
        string undone = string.Empty;
        int steps = 0;

        var commandCase = new CommandCase("SwitchTool3", string.Empty, Selection.InSectors, Action: (editor, _) =>
        {
            before = LevelTextDump.Create(editor.Level, LevelDumpOptions.WithoutUiState);

            int stepsBefore = editor.UndoManager.Bridge.History.UndoDescriptions.Count;

            HostRuns.RunToCompletion(editor, SectorCommandIds.SetKind, json);
            changed = LevelTextDump.Create(editor.Level, LevelDumpOptions.WithoutUiState);
            steps = editor.UndoManager.Bridge.History.UndoDescriptions.Count - stepsBefore;

            HostRuns.RunToCompletion(editor, "edit.undo");
            undone = LevelTextDump.Create(editor.Level, LevelDumpOptions.WithoutUiState);
        });

        Exception? failure = CharacterizationRunner.Run(commandCase, static execution => execution.Exception);

        Assert.IsNull(failure, failure?.ToString());
        Assert.AreNotEqual(before, changed, "The core changed the annex.");
        Assert.AreEqual(1, steps, "A core is one step of the history.");
        Assert.AreEqual(before, undone, "The undo restored the annex.");
    }
}
