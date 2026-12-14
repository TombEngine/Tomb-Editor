using CommandRunner = TombEditor.Tests.Characterization.CommandRunner;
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
/// The Rooms command group: the two ids of each command (the legacy id as an Interactive wrapper, the new id as an Action core), the cores with strict dialogs, the refusals and the wrong
/// arguments, the equal effect of a core and of the legacy command, and the undo step of a core.
/// </summary>
[TestClass]
[DoNotParallelize]
public class RoomGroupTests
{
    // The commands whose bodies in the legacy table are one call of the wrappers; the others call a method of EditorActions that holds a dialog and runs the same body as the core.
    private static readonly string[] s_wrapped =
    [
        "SelectPreviousRoom", "MoveRoomLeft", "MoveRoomRight", "MoveRoomForward", "MoveRoomBack", "MoveRoomUp", "MoveRoomDown", "MoveRoomUp4Clicks", "MoveRoomDown4Clicks", "AddNewRoom", "DuplicateRoom",
        "SelectConnectedRooms", "LockRoom", "HideRoom", "SplitRoom", "NewRoomUp", "NewRoomDown", "NewRoomLeft", "NewRoomRight", "NewRoomFront", "NewRoomBack", "EditRoomName", "ToggleFlipMap",
        "SetRoomOutside", "SetRoomSkybox", "SetRoomNoLensflare", "SetRoomNoPathfinding", "SetRoomCold", "SetRoomNoCaustics", "SetRoomDamage", "SelectSkyRooms", "SelectWaterRooms", "SelectOutsideRooms",
        "SelectQuicksandRooms"
    ];

    /// <summary>Gets the cores with arguments that work on the fixture: the id, the arguments, the selection and whether the level changes.</summary>
    public static IEnumerable<object[]> Cores
        =>
        [
            [RoomCommandIds.Add, "{}", "room", true],
            [RoomCommandIds.Delete, "{\"rooms\": [4]}", "room", true],
            [RoomCommandIds.Duplicate, "{\"room\": 0}", "room", true],
            [RoomCommandIds.Move, "{\"rooms\": [4], \"x\": 2, \"z\": -1}", "room", true],
            [RoomCommandIds.Transform, "{\"rooms\": [0, 1, 2, 3], \"transformation\": \"rotateClockwise\"}", "room", true],
            [RoomCommandIds.Merge, "{\"rooms\": [1, 2]}", "room", true],
            [RoomCommandIds.Split, "{\"room\": 0, \"area\": {\"x0\": 2, \"z0\": 2, \"x1\": 5, \"z1\": 4}}", "room", true],
            [RoomCommandIds.Crop, "{\"room\": 4, \"area\": {\"x0\": 0, \"z0\": 0, \"x1\": 4, \"z1\": 5}}", "room", true],
            [RoomCommandIds.CreateAdjoining, "{\"room\": 0, \"side\": \"up\", \"area\": {\"x0\": 2, \"z0\": 2, \"x1\": 5, \"z1\": 4}}", "room", true],
            [RoomCommandIds.SetFlag, "{\"room\": 0, \"flag\": \"outside\"}", "room", true],
            [RoomCommandIds.Rename, "{\"room\": 0, \"name\": \"Great hall\"}", "room", true],
            [RoomCommandIds.SelectConnected, "{\"rooms\": [0]}", "room", false],
            [RoomCommandIds.SelectWhere, "{\"kind\": \"water\"}", "room", false],
            [RoomCommandIds.SelectByTags, "{\"tags\": [\"main\"]}", "room", false],
            [RoomCommandIds.SelectPrevious, null!, "previous", false],
            [RoomCommandIds.SwitchFlip, "{\"room\": 0}", "room", false]
        ];

    /// <summary>Gets the pairs of a legacy command and the core that does the same: the id of the legacy command, the core, and the arguments with {rooms}, {room} and {area} for the selection.</summary>
    public static IEnumerable<object[]> Pairs
        =>
        [
            ["MoveRoomLeft", RoomCommandIds.Move, "\"rooms\": {rooms}, \"x\": -1"],
            ["MoveRoomRight", RoomCommandIds.Move, "\"rooms\": {rooms}, \"x\": 1"],
            ["MoveRoomForward", RoomCommandIds.Move, "\"rooms\": {rooms}, \"z\": 1"],
            ["MoveRoomBack", RoomCommandIds.Move, "\"rooms\": {rooms}, \"z\": -1"],
            ["SetRoomOutside", RoomCommandIds.SetFlag, "\"room\": {room}, \"flag\": \"outside\""],
            ["SetRoomSkybox", RoomCommandIds.SetFlag, "\"room\": {room}, \"flag\": \"skybox\""],
            ["SetRoomNoPathfinding", RoomCommandIds.SetFlag, "\"room\": {room}, \"flag\": \"noPathfinding\""],
            ["SetRoomNoCaustics", RoomCommandIds.SetFlag, "\"room\": {room}, \"flag\": \"noCaustics\""],
            ["LockRoom", RoomCommandIds.SetFlag, "\"room\": {room}, \"flag\": \"locked\""],
            ["HideRoom", RoomCommandIds.SetFlag, "\"room\": {room}, \"flag\": \"hidden\""],
            ["AddNewRoom", RoomCommandIds.Add, string.Empty],
            ["DuplicateRoom", RoomCommandIds.Duplicate, "\"room\": {room}"],
            ["DeleteRooms", RoomCommandIds.Delete, "\"rooms\": {rooms}"],
            ["RotateRoomsClockwise", RoomCommandIds.Transform, "\"rooms\": {rooms}, \"transformation\": \"rotateClockwise\""],
            ["RotateRoomsCounterClockwise", RoomCommandIds.Transform, "\"rooms\": {rooms}, \"transformation\": \"rotateCounterClockwise\""],
            ["MirrorRoomsX", RoomCommandIds.Transform, "\"rooms\": {rooms}, \"transformation\": \"mirrorX\""],
            ["MirrorRoomsZ", RoomCommandIds.Transform, "\"rooms\": {rooms}, \"transformation\": \"mirrorZ\""],
            ["SplitRoom", RoomCommandIds.Split, "\"room\": {room}, \"area\": {area}"],
            ["NewRoomUp", RoomCommandIds.CreateAdjoining, "\"room\": {room}, \"side\": \"up\", \"area\": {area}"],
            ["NewRoomDown", RoomCommandIds.CreateAdjoining, "\"room\": {room}, \"side\": \"down\", \"area\": {area}"],
            ["NewRoomLeft", RoomCommandIds.CreateAdjoining, "\"room\": {room}, \"side\": \"left\", \"area\": {area}"],
            ["NewRoomRight", RoomCommandIds.CreateAdjoining, "\"room\": {room}, \"side\": \"right\", \"area\": {area}"],
            ["NewRoomFront", RoomCommandIds.CreateAdjoining, "\"room\": {room}, \"side\": \"front\", \"area\": {area}"],
            ["NewRoomBack", RoomCommandIds.CreateAdjoining, "\"room\": {room}, \"side\": \"back\", \"area\": {area}"]
        ];

    /// <summary>Gets the cores whose step of the undo history is checked: the id and the arguments.</summary>
    public static IEnumerable<object[]> UndoCores
        =>
        [
            [RoomCommandIds.Add, "{}"],
            [RoomCommandIds.Delete, "{\"rooms\": [4]}"],
            [RoomCommandIds.Duplicate, "{\"room\": 0}"],
            [RoomCommandIds.Move, "{\"rooms\": [4], \"x\": 2}"],
            [RoomCommandIds.Transform, "{\"rooms\": [0, 1, 2, 3], \"transformation\": \"mirrorX\"}"],
            [RoomCommandIds.Merge, "{\"rooms\": [1, 2]}"],
            [RoomCommandIds.Split, "{\"room\": 0, \"area\": {\"x0\": 2, \"z0\": 2, \"x1\": 5, \"z1\": 4}}"],
            [RoomCommandIds.Crop, "{\"room\": 4, \"area\": {\"x0\": 0, \"z0\": 0, \"x1\": 4, \"z1\": 5}}"],
            [RoomCommandIds.CreateAdjoining, "{\"room\": 1, \"side\": \"down\"}"],
            [RoomCommandIds.SetFlag, "{\"room\": 1, \"flag\": \"locked\"}"],
            [RoomCommandIds.Rename, "{\"room\": 1, \"name\": \"Wing\"}"]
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

            GroupCommandRow.Verify(rig.Host, RoomGroupTable.Rows);
            CollectionAssert.AreEquivalent(
                RoomGroupTable.Rows.Select(static row => row.Id).ToArray(),
                rig.Host.Catalog.Descriptors.Select(static descriptor => descriptor.Id).Where(static id => id.StartsWith("rooms.", StringComparison.Ordinal)).ToArray(),
                "The table names every core of the group, and the group has no other.");

            Assert.AreEqual(RoomGroupTable.Rows.Count, RoomGroupTable.Rows.Select(static row => row.TextKey).Distinct(StringComparer.Ordinal).Count());
        });
    }

    [TestMethod]
    public void TheGroupDeclaresTheLegacyIdsOfTheTypeRooms_AsInteractiveWrappersWithTheTitlesOfBefore_AndLeavesTheOthersWithTheLegacyContributor()
    {
        StaUiThread.Run(() =>
        {
            using var rig = GroupHostRig.Create(null);

            string[] claimed = [.. rig.Services.GetServices<ICommandGroup>().OfType<RoomsCommandContributor>().Single().ClaimedIds];
            CommandObj[] rooms = [.. CommandHandler.Commands.Where(static command => command.Type == CommandType.Rooms)];
            CommandObj[] expected = [.. rooms.Where(static command => !RoomGroupTable.LeftLegacy.ContainsKey(command.Name))];

            Assert.AreEqual(rooms.Length - RoomGroupTable.LeftLegacy.Count, claimed.Length);
            CollectionAssert.AreEquivalent(expected.Select(static command => command.Name).ToArray(), claimed);
            CollectionAssert.DoesNotContain(claimed, "AddPortal", "AddPortal belongs to the Geometry group.");

            foreach (CommandObj command in rooms)
            {
                Assert.AreEqual(1, rig.Host.Catalog.Descriptors.Count(descriptor => descriptor.Id == command.Name), command.Name + " is declared once.");
                Assert.IsTrue(rig.Host.Catalog.TryGetDescriptor(command.Name, out CommandDescriptor? descriptor), command.Name);
                Assert.AreEqual(CommandKind.Interactive, descriptor.Kind, command.Name);
                Assert.AreEqual(command.FriendlyName, descriptor.Title, command.Name);
                Assert.AreEqual(command.Type.ToString(), descriptor.Category, command.Name);
                Assert.IsNull(descriptor.GetUnavailableReason(), command.Name + ": the old rules gate the surfaces only (H.39).");
                Assert.IsTrue(descriptor.IsSupported(), command.Name);
            }

            Assert.AreEqual(RoomGroupTable.LeftLegacy.Count, RoomGroupTable.LeftLegacy.Keys.Count(name => rooms.Any(command => command.Name == name)), "Each command that stays legacy is a command of the type Rooms.");
        });
    }

    [TestMethod]
    public void TheBodyOfEveryWrappedLegacyCommandIsOneCallOfTheWrappers()
    {
        string text = File.ReadAllText(Path.Combine(Golden.RepositoryRoot, "TombEditor", "Command.cs")).Replace("\r\n", "\n", StringComparison.Ordinal);

        foreach (string name in s_wrapped)
        {
            Match match = Regex.Match(text, "AddCommand\\(\"" + Regex.Escape(name) + "\",[^\n]*\n\\s*\\{\n(?<body>.*?)\n\\s*\\}\\);", RegexOptions.Singleline);

            Assert.IsTrue(match.Success, name);
            StringAssert.StartsWith(match.Groups["body"].Value.Trim(), "RoomCommandWrappers.For(args.Editor).", name);
            Assert.AreEqual(1, match.Groups["body"].Value.Trim().Split('\n').Length, name + ": a few lines, and here one.");
        }
    }

    [TestMethod]
    [DynamicData(nameof(Cores), DynamicDataSourceType.Property, DynamicDataDisplayName = nameof(DisplayName))]
    public void ACoreRunsWithStrictDialogs_AndShowsNothing(string id, string? argumentsJson, string selectionName, bool changesLevel)
    {
        Selection selection = selectionName == "previous" ? CommandCases.Find("SelectPreviousRoom").Selection : Selection.InRoom;
        StrictCoreRun run = StrictCoreRuns.Run(selection, id, argumentsJson);

        Assert.AreEqual(CommandRunOutcome.Completed, run.Result.Outcome, id + ": " + run.Result.Message);
        run.AssertShowedNothing(id);

        if (changesLevel)
            Assert.IsTrue(run.ChangedLevel, id + " changed nothing.");
    }

    [TestMethod]
    public void TheCoresAnswerWithTheSlotsThatTheyMadeOrSelected()
    {
        (string Id, string Json, Func<StrictCoreRun, bool> Check)[] cases =
        [
            (RoomCommandIds.Add, "{}", static run => run.Result.ReadValue<RoomResult>()?.Room == 5),
            (RoomCommandIds.Add, "{\"slot\": 9}", static run => run.Result.ReadValue<RoomResult>()?.Room == 9),
            (RoomCommandIds.Duplicate, "{\"room\": 0}", static run => run.Result.ReadValue<RoomResult>()?.Room == 5),
            (RoomCommandIds.Delete, "{\"rooms\": [0]}", static run => run.Result.ReadValue<DeleteRoomsResult>() is { } result && result.Rooms.SequenceEqual([0, 3])),
            (RoomCommandIds.SelectWhere, "{\"kind\": \"water\"}", static run => run.Result.ReadValue<RoomsResult>() is { } result && result.Rooms.SequenceEqual([2])),
            (RoomCommandIds.SelectWhere, "{\"kind\": \"quicksand\"}", static run => run.Result.ReadValue<RoomsResult>() is { } result && result.Rooms.SequenceEqual([4])),
            (RoomCommandIds.SelectByTags, "{\"tags\": [\"main\"]}", static run => run.Result.ReadValue<RoomsResult>() is { } result && result.Rooms.Contains(0) && !result.Rooms.Contains(1)),
            (RoomCommandIds.SwitchFlip, "{\"room\": 0}", static run => run.Result.ReadValue<RoomResult>()?.Room == FixtureLevel.FlippedSlot),
            (RoomCommandIds.SwitchFlip, "{\"room\": 1}", static run => run.Result.ReadValue<RoomResult>()?.Room == FixtureLevel.AnnexSlot),
            (RoomCommandIds.SetFlag, "{\"room\": 0, \"flag\": \"outside\"}", static run => run.Result.ReadValue<RoomFlagResult>() is { Room: 0, Value: true }),
            (RoomCommandIds.SetFlag, "{\"room\": 1, \"flag\": \"outside\"}", static run => run.Result.ReadValue<RoomFlagResult>() is { Room: 1, Value: false }),
            (RoomCommandIds.SetFlag, "{\"room\": 1, \"flag\": \"outside\", \"value\": false}", static run => run.Result.ReadValue<RoomFlagResult>() is { Room: 1, Value: false })
        ];

        foreach ((string id, string json, Func<StrictCoreRun, bool> check) in cases)
        {
            StrictCoreRun run = StrictCoreRuns.Run(Selection.InRoom, id, json);

            Assert.AreEqual(CommandRunOutcome.Completed, run.Result.Outcome, id + " " + json + ": " + run.Result.Message);

            Assert.IsTrue(check(run), id + " " + json);
        }
    }

    [TestMethod]
    public void ASetFlagToTheValueThatTheFlagHasChangesNothingAndMakesNoStep()
    {
        StrictCoreRun run = StrictCoreRuns.Run(Selection.InRoom, RoomCommandIds.SetFlag, "{\"room\": 1, \"flag\": \"outside\", \"value\": true}");

        Assert.AreEqual(CommandRunOutcome.Completed, run.Result.Outcome, run.Result.Message);
        Assert.IsFalse(run.ChangedLevel);
        Assert.AreEqual(true, run.Result.ReadValue<RoomFlagResult>()?.Value);
    }

    [TestMethod]
    public void ACoreThatIsGivenWrongArgumentsOrCannotRunFailsWithoutAnyBox()
    {
        const string Area = "{\"x0\": 0, \"z0\": 0, \"x1\": 4, \"z1\": 5}";

        (string Id, string Json, Selection Selection, CommandRunOutcome Outcome, string Message)[] cases =
        [
            (RoomCommandIds.Rename, "{\"room\": 99, \"name\": \"x\"}", Selection.InRoom, CommandRunOutcome.InvalidArguments, "Room 99 does not exist"),
            (RoomCommandIds.Rename, "{\"room\": 0}", Selection.InRoom, CommandRunOutcome.InvalidArguments, "name"),
            (RoomCommandIds.Delete, "{\"rooms\": []}", Selection.InRoom, CommandRunOutcome.InvalidArguments, "at least one room"),
            (RoomCommandIds.Delete, "{\"rooms\": [4, 4]}", Selection.InRoom, CommandRunOutcome.InvalidArguments, "named twice"),
            (RoomCommandIds.Delete, "{\"rooms\": [0, 1, 2, 3, 4]}", Selection.InRoom, CommandRunOutcome.Unavailable, "at least one room in your level"),
            (RoomCommandIds.Add, "{\"slot\": 0}", Selection.InRoom, CommandRunOutcome.InvalidArguments, "already holds a room"),
            (RoomCommandIds.Add, "{\"slot\": 5000}", Selection.InRoom, CommandRunOutcome.InvalidArguments, "not a slot of the level"),
            (RoomCommandIds.Move, "{\"rooms\": [4]}", Selection.InRoom, CommandRunOutcome.InvalidArguments, "no distance"),
            (RoomCommandIds.Move, "{\"rooms\": [1], \"x\": 1}", Selection.InRoom, CommandRunOutcome.Unavailable, "connected to selected"),
            (RoomCommandIds.Transform, "{\"rooms\": [1], \"transformation\": \"mirrorX\"}", Selection.InRoom, CommandRunOutcome.Unavailable, "portals to the outside"),
            (RoomCommandIds.Transform, "{\"rooms\": [1], \"transformation\": \"flip\"}", Selection.InRoom, CommandRunOutcome.InvalidArguments, "transformation"),
            (RoomCommandIds.Merge, "{\"rooms\": [1]}", Selection.InRoom, CommandRunOutcome.Unavailable, "at least 2 rooms"),
            (RoomCommandIds.Merge, "{\"rooms\": [0, 2]}", Selection.InRoom, CommandRunOutcome.Unavailable, "overlap"),
            (RoomCommandIds.Split, "{\"room\": 0, \"area\": {\"x0\": 0, \"z0\": 0, \"x1\": 500, \"z1\": 1}}", Selection.InRoom, CommandRunOutcome.InvalidArguments, "is not inside room 0"),
            (RoomCommandIds.Split, "{\"room\": 0, \"area\": {\"x0\": 5, \"z0\": 2, \"x1\": 2, \"z1\": 4}}", Selection.InRoom, CommandRunOutcome.InvalidArguments, "is empty"),
            (RoomCommandIds.Crop, "{\"room\": 4, \"area\": {\"x0\": 1, \"z0\": 1, \"x1\": 2, \"z1\": 2}}", Selection.InRoom, CommandRunOutcome.InvalidArguments, "at least 3 by 3"),
            (RoomCommandIds.Crop, "{\"room\": 0, \"area\": " + Area + "}", Selection.InRoom, CommandRunOutcome.Unavailable, "removeOutside"),
            (RoomCommandIds.CreateAdjoining, "{\"room\": 0, \"side\": \"up\", \"depth\": 0}", Selection.InRoom, CommandRunOutcome.InvalidArguments, "depth"),
            (RoomCommandIds.CreateAdjoining, "{\"room\": 0, \"side\": \"left\", \"area\": {\"x0\": 3, \"z0\": 3, \"x1\": 4, \"z1\": 4}}", Selection.InRoom, CommandRunOutcome.Unavailable, "Select room border"),
            (RoomCommandIds.CreateAdjoining, "{\"room\": 0, \"side\": \"roof\"}", Selection.InRoom, CommandRunOutcome.InvalidArguments, "side"),
            (RoomCommandIds.SetFlag, "{\"room\": 0, \"flag\": \"noCaustics\"}", Selection.Legacy, CommandRunOutcome.Unavailable, "No caustics is not supported in current game version."),
            (RoomCommandIds.SetFlag, "{\"room\": 0, \"flag\": \"shiny\"}", Selection.InRoom, CommandRunOutcome.InvalidArguments, "flag"),
            (RoomCommandIds.SelectByTags, "{\"tags\": []}", Selection.InRoom, CommandRunOutcome.InvalidArguments, "at least one tag"),
            (RoomCommandIds.SelectConnected, "{\"rooms\": [7]}", Selection.InRoom, CommandRunOutcome.InvalidArguments, "Room 7 does not exist")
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
    public void ARoomThatIsLockedRefusesTheMove_AndAnExplicitUnlockLetsItMove()
    {
        CommandRunResult? refused = null;
        CommandRunResult? moved = null;

        var commandCase = new CommandCase("SwitchTool3", string.Empty, Selection.InRoom, Action: (editor, _) =>
        {
            HostRuns.RunToCompletion(editor, RoomCommandIds.SetFlag, "{\"room\": 4, \"flag\": \"locked\"}");
            refused = HostRuns.Run(editor, RoomCommandIds.Move, "{\"rooms\": [4], \"x\": 1}", asAgent: true);
            HostRuns.RunToCompletion(editor, RoomCommandIds.SetFlag, "{\"room\": 4, \"flag\": \"locked\", \"value\": false}");
            moved = HostRuns.Run(editor, RoomCommandIds.Move, "{\"rooms\": [4], \"x\": 1}", asAgent: true);
        });

        using var strict = new DialogServiceScope(strict: true);

        (int toasts, int windows) = CommandRunner.Run(commandCase, static execution => (execution.Messages.Count, execution.RefusedWindows.Length));

        Assert.AreEqual(CommandRunOutcome.Unavailable, refused?.Outcome);
        StringAssert.Contains(refused?.Message ?? string.Empty, "locked");
        Assert.AreEqual(CommandRunOutcome.Completed, moved?.Outcome, moved?.Message);
        Assert.AreEqual(0, toasts);
        Assert.AreEqual(0, windows);
        Assert.AreEqual(0, strict.Calls);
    }

    [TestMethod]
    public void ATransformThatRemovesTheOutsidePortalsWhenAskedIsOneStepThatUndoTakesBack()
    {
        string before = string.Empty;
        string undone = string.Empty;
        int steps = 0;
        CommandRunResult? result = null;

        var commandCase = new CommandCase("SwitchTool3", string.Empty, Selection.InRoom, Action: (editor, _) =>
        {
            before = LevelTextDump.Create(editor.Level, LevelDumpOptions.WithoutUiState);

            int stepsBefore = editor.UndoManager.Bridge.History.UndoDescriptions.Count;

            result = HostRuns.Run(editor, RoomCommandIds.Transform, "{\"rooms\": [1], \"transformation\": \"mirrorX\", \"removeOutsidePortals\": true}", asAgent: true);
            steps = editor.UndoManager.Bridge.History.UndoDescriptions.Count - stepsBefore;

            HostRuns.RunToCompletion(editor, "edit.undo");
            undone = LevelTextDump.Create(editor.Level, LevelDumpOptions.WithoutUiState);
        });

        Exception? failure = CommandRunner.Run(commandCase, static execution => execution.Exception);

        Assert.IsNull(failure, failure?.ToString());
        Assert.AreEqual(CommandRunOutcome.Completed, result?.Outcome, result?.Message);
        Assert.AreEqual(1, steps);
        Assert.AreEqual(before, undone);
    }

    [TestMethod]
    [DynamicData(nameof(Pairs), DynamicDataSourceType.Property, DynamicDataDisplayName = nameof(DisplayName))]
    public void TheCoreChangesTheLevelAsTheLegacyCommandDoes(string legacy, string core, string template)
    {
        CommandCase commandCase = CommandCases.Find(legacy);
        Selection selection = commandCase.Selection;
        string area = selection.Sectors is { } sectors ? "{\"x0\": " + sectors.X0 + ", \"z0\": " + sectors.Y0 + ", \"x1\": " + sectors.X1 + ", \"z1\": " + sectors.Y1 + "}" : "null";
        string json = "{" + template
            .Replace("{rooms}", "[" + string.Join(", ", selection.Rooms) + "]", StringComparison.Ordinal)
            .Replace("{room}", selection.Rooms[0].ToString(System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal)
            .Replace("{area}", area, StringComparison.Ordinal) + "}";

        List<string> expected = CommandRunner.Run(commandCase, static execution => LineDiff.Compare(execution.DumpBefore, execution.DumpAfter));
        StrictCoreRun run = StrictCoreRuns.Run(selection, core, json);

        Assert.AreEqual(CommandRunOutcome.Completed, run.Result.Outcome, core + ": " + run.Result.Message);
        Assert.IsTrue(expected.Count > 0, legacy + " changes the level, so the comparison says something.");
        CollectionAssert.AreEqual(expected, LineDiff.Compare(run.DumpBefore, run.DumpAfter), $"{core} {json} changed the level differently from {legacy}.");
    }

    [TestMethod]
    [DynamicData(nameof(UndoCores), DynamicDataSourceType.Property, DynamicDataDisplayName = nameof(DisplayName))]
    public void ACoreIsOneUndoStepThatUndoTakesBack(string id, string json)
    {
        string before = string.Empty;
        string changed = string.Empty;
        string undone = string.Empty;
        int steps = 0;

        var commandCase = new CommandCase("SwitchTool3", string.Empty, Selection.InRoom, Action: (editor, _) =>
        {
            before = LevelTextDump.Create(editor.Level, LevelDumpOptions.WithoutUiState);

            int stepsBefore = editor.UndoManager.Bridge.History.UndoDescriptions.Count;

            HostRuns.RunToCompletion(editor, id, json);
            changed = LevelTextDump.Create(editor.Level, LevelDumpOptions.WithoutUiState);
            steps = editor.UndoManager.Bridge.History.UndoDescriptions.Count - stepsBefore;

            HostRuns.RunToCompletion(editor, "edit.undo");
            undone = LevelTextDump.Create(editor.Level, LevelDumpOptions.WithoutUiState);
        });

        Exception? failure = CommandRunner.Run(commandCase, static execution => execution.Exception);

        Assert.IsNull(failure, failure?.ToString());
        Assert.AreNotEqual(before, changed, id + " changed nothing.");
        Assert.AreEqual(1, steps, id + " is one step of the history.");
        Assert.AreEqual(before, undone, "The undo of " + id + " restored the level.");
    }

    [TestMethod]
    public void ACoreWhoseEditorEventFailsEndsTheRunAsFailedWithoutABox_AndKeepsTheChangeAsOneUndoStep()
    {
        // A view that fails when it hears the change is the outside world that fails after the level changed: the run is Failed, nothing is shown, and the change stays one step that undo can take back.
        CommandRunResult? result = null;
        int steps = 0;

        var commandCase = new CommandCase("SwitchTool3", string.Empty, Selection.InRoom, Action: (editor, _) =>
        {
            int stepsBefore = editor.UndoManager.Bridge.History.UndoDescriptions.Count;

            editor.EditorEventRaised += eventObject =>
            {
                if (eventObject is Editor.RoomPropertiesChangedEvent)
                    throw new InvalidOperationException("The view failed.");
            };

            result = HostRuns.Run(editor, RoomCommandIds.SetFlag, "{\"room\": 1, \"flag\": \"locked\"}", asAgent: true);
            steps = editor.UndoManager.Bridge.History.UndoDescriptions.Count - stepsBefore;
        });

        using var strict = new DialogServiceScope(strict: true);

        (int toasts, int windows) = CommandRunner.Run(commandCase, static execution => (execution.Messages.Count, execution.RefusedWindows.Length));

        Assert.AreEqual(CommandRunOutcome.Failed, result?.Outcome);
        StringAssert.Contains(result?.Exception?.Message ?? string.Empty, "The view failed.");
        Assert.AreEqual(1, steps, "The change stays as one step.");
        Assert.AreEqual(0, toasts);
        Assert.AreEqual(0, windows);
        Assert.AreEqual(0, strict.Calls);
    }
}
