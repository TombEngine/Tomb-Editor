using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.Commands;
using Nickelony.Toolkit.MessageBox;
using System.IO;
using System.Text.RegularExpressions;
using TestSupport;
using TombEditor.Commands;
using TombEditor.Commands.Blueprints;
using TombEditor.Commands.TextViews;
using TombEditor.Documents;
using TombEditor.Notifications;
using TombEditor.Rooms;
using TombEditor.Selection;
using TombEditor.Settings;
using TombEditor.Tests.Characterization;
using TombLib;
using TombLib.LevelData;
using CommandRunner = TombEditor.Tests.Characterization.CommandRunner;

namespace TombEditor.Tests.Composition;

/// <summary>
/// The Rooms command group: the two ids of each command (the interactive id as an Interactive wrapper, the new id as an Action core), the cores with strict dialogs, the refusals and the wrong
/// arguments, the equal effect of a core and of the interactive command, and the undo step of a core.
/// </summary>
[TestClass]
[DoNotParallelize]
public class RoomGroupTests
{
    // The commands whose bodies in the command table are one call of the wrappers; the others call a method that holds a dialog and runs the same body as the core, or open a window.
    private static readonly string[] s_wrapped =
    [
        "SelectPreviousRoom", "MoveRoomLeft", "MoveRoomRight", "MoveRoomForward", "MoveRoomBack", "MoveRoomUp", "MoveRoomDown", "MoveRoomUp4Clicks", "MoveRoomDown4Clicks", "AddNewRoom", "DuplicateRoom",
        "SelectConnectedRooms", "LockRoom", "HideRoom", "SplitRoom", "NewRoomUp", "NewRoomDown", "NewRoomLeft", "NewRoomRight", "NewRoomFront", "NewRoomBack", "EditRoomName", "ToggleFlipMap",
        "SetRoomOutside", "SetRoomSkybox", "SetRoomNoLensflare", "SetRoomNoPathfinding", "SetRoomCold", "SetRoomNoCaustics", "SetRoomDamage", "SelectSkyRooms", "SelectWaterRooms", "SelectOutsideRooms",
        "SelectQuicksandRooms"
    ];

    // The rooms.* ids that other groups declare: the text views of a room belong to the text-views group, which TextViewQueryTests covers, and the build from a
    // blueprint to the blueprints group, which BlueprintCommandTests covers.
    private static readonly HashSet<string> s_ofOtherGroups = new(StringComparer.Ordinal) { TextViewCommandIds.Map, TextViewCommandIds.Section, BlueprintCommandIds.Build };

    // The cores that only read the level or change the selection of the editor are no step of the undo history, each with the arguments of a run and the reason.
    private static readonly Dictionary<string, (string Arguments, string Reason)> s_noStep = new(StringComparer.Ordinal)
    {
        [RoomCommandIds.List] = (string.Empty, "it only reads the rooms"),
        [RoomCommandIds.Get] = ("{\"room\": 0}", "it only reads the room"),
        [RoomCommandIds.SelectConnected] = ("{\"rooms\": [0]}", "it changes the selection only"),
        [RoomCommandIds.SelectWhere] = ("{\"kind\": \"water\"}", "it changes the selection only"),
        [RoomCommandIds.SelectByTags] = ("{\"tags\": [\"main\"]}", "it changes the selection only"),
        [RoomCommandIds.SwitchFlip] = ("{\"room\": 0}", "it changes the selection only"),
        [RoomCommandIds.SelectPrevious] = (string.Empty, "it changes the selection only")
    };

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
            [RoomCommandIds.Resize, "{\"room\": 4, \"east\": 2, \"south\": 1}", "room", true],
            [RoomCommandIds.CreateAdjoining, "{\"room\": 0, \"side\": \"up\", \"area\": {\"x0\": 2, \"z0\": 2, \"x1\": 5, \"z1\": 4}}", "room", true],
            [RoomCommandIds.SetFlag, "{\"room\": 0, \"flag\": \"outside\"}", "room", true],
            [RoomCommandIds.Rename, "{\"room\": 0, \"name\": \"Great hall\"}", "room", true],
            [RoomCommandIds.Edit, "{\"room\": 0, \"type\": \"water\", \"effect\": \"glow\", \"effectStrength\": 2, \"lightInterpolation\": \"noInterpolate\", \"reverberation\": 3, \"tags\": [\"wet\", \"Deep\"]}", "room", true],
            [RoomCommandIds.SelectConnected, "{\"rooms\": [0]}", "room", false],
            [RoomCommandIds.SelectWhere, "{\"kind\": \"water\"}", "room", false],
            [RoomCommandIds.SelectByTags, "{\"tags\": [\"main\"]}", "room", false],
            [RoomCommandIds.SelectPrevious, string.Empty, "previous", false],
            [RoomCommandIds.SwitchFlip, "{\"room\": 0}", "room", false]
        ];

    /// <summary>Gets the pairs of an interactive command and the core that does the same: the id of the interactive command, the core, and the arguments with {rooms}, {room} and {area} for the selection.</summary>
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
            [RoomCommandIds.Resize, "{\"room\": 4, \"west\": 1, \"north\": -1}"],
            [RoomCommandIds.CreateAdjoining, "{\"room\": 1, \"side\": \"down\"}"],
            [RoomCommandIds.SetFlag, "{\"room\": 1, \"flag\": \"locked\"}"],
            [RoomCommandIds.Rename, "{\"room\": 1, \"name\": \"Wing\"}"],
            [RoomCommandIds.Edit, "{\"room\": 1, \"type\": \"quicksand\", \"reverberation\": 1, \"tags\": []}"]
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
                rig.Host.Catalog.Descriptors.Select(static descriptor => descriptor.Id).Where(IsCoreOfTheGroup).ToArray(),
                "The table names every core of the group, and the group has no other.");

            Assert.AreEqual(RoomGroupTable.Rows.Count, RoomGroupTable.Rows.Select(static row => row.TextKey).Distinct(StringComparer.Ordinal).Count());
        });
    }

    [TestMethod]
    public void TheGroupDeclaresTheInteractiveIdsOfTheTypeRooms_AsInteractiveWrappersWithTheTitlesOfBefore_AndLeavesTwoToOtherGroups()
    {
        StaUiThread.Run(() =>
        {
            using var rig = GroupHostRig.Create(null);

            CommandGroupContributor[] groups = [.. rig.Services.GetServices<ICommandGroup>().OfType<CommandGroupContributor>()];
            string[] claimed = [.. groups.OfType<RoomsCommandContributor>().Single().ClaimedIds];
            CommandObj[] rooms = [.. CommandHandler.Commands.Where(static command => command.Type == CommandType.Rooms)];
            CommandObj[] expected = [.. rooms.Where(static command => !RoomGroupTable.OfOtherGroups.ContainsKey(command.Name))];

            Assert.AreEqual(rooms.Length - RoomGroupTable.OfOtherGroups.Count, claimed.Length);
            CollectionAssert.AreEquivalent(expected.Select(static command => command.Name).ToArray(), claimed);
            CollectionAssert.DoesNotContain(claimed, "AddPortal", "AddPortal belongs to the Geometry group.");

            foreach ((string name, (string contributor, string reason)) in RoomGroupTable.OfOtherGroups)
            {
                Assert.IsTrue(rooms.Any(command => command.Name == name), name + " is a command of the type Rooms.");
                Assert.AreEqual(contributor, groups.Single(group => ((ICommandGroup)group).ClaimedIds.Contains(name)).Contributor, name + " belongs to that group: " + reason + ".");
            }

            foreach (CommandObj command in rooms)
            {
                Assert.AreEqual(1, rig.Host.Catalog.Descriptors.Count(descriptor => descriptor.Id == command.Name), command.Name + " is declared once.");
                Assert.IsTrue(rig.Host.Catalog.TryGetDescriptor(command.Name, out CommandDescriptor? descriptor), command.Name);
                Assert.AreEqual(CommandKind.Interactive, descriptor.Kind, command.Name);
                Assert.AreEqual(command.FriendlyName, descriptor.Title, command.Name);
                Assert.AreEqual(command.Type.ToString(), descriptor.Category, command.Name);
                Assert.IsNull(descriptor.GetUnavailableReason(), command.Name + ": the availability rules of the interactive commands gate the surfaces only.");
                Assert.IsTrue(descriptor.IsSupported(), command.Name);
            }
        });
    }

    [TestMethod]
    public void TheEntryOfEveryInteractiveCommandOfTheTypeIsOneLineOfTheRoomsBlock_AndAWrappedOneIsOneCallOfTheWrappers()
    {
        string block = File.ReadAllText(Path.Combine(Golden.RepositoryRoot, "TombEditor", "Commands", "RoomInteractiveCommands.cs")).Replace("\r\n", "\n", StringComparison.Ordinal);

        foreach (CommandObj command in CommandHandler.Commands.Where(static command => command.Type == CommandType.Rooms))
        {
            Match match = Regex.Match(block, "table\\.Add\\(\"" + Regex.Escape(command.Name) + "\", \"[^\"\n]*\", CommandType\\.Rooms, (?<body>[^\n]*)\\);\n");

            Assert.IsTrue(match.Success, command.Name + ": one line in the block of the type.");

            if (s_wrapped.Contains(command.Name))
                StringAssert.Matches(match.Groups["body"].Value, new Regex("^static \\(rooms, (_|args)\\) => rooms\\."), command.Name);
        }
    }

    [TestMethod]
    [DynamicData(nameof(Cores), DynamicDataSourceType.Property, DynamicDataDisplayName = nameof(DisplayName))]
    public void ACoreRunsWithStrictDialogs_AndShowsNothing(string id, string argumentsJson, string selectionName, bool changesLevel)
    {
        Characterization.Selection selection = selectionName == "previous" ? CommandCases.Find("SelectPreviousRoom").Selection : Characterization.Selection.InRoom;
        StrictCoreRun run = StrictCoreRuns.Run(selection, id, argumentsJson.Length == 0 ? null : argumentsJson);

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
            StrictCoreRun run = StrictCoreRuns.Run(Characterization.Selection.InRoom, id, json);

            Assert.AreEqual(CommandRunOutcome.Completed, run.Result.Outcome, id + " " + json + ": " + run.Result.Message);

            Assert.IsTrue(check(run), id + " " + json);
        }
    }

    [TestMethod]
    public void ASetFlagToTheValueThatTheFlagHasChangesNothingAndMakesNoStep()
    {
        CommandRunResult? result = null;
        int steps = -1;
        string before = string.Empty;
        string after = string.Empty;

        var commandCase = new CommandCase("SwitchTool3", string.Empty, Characterization.Selection.InRoom, Action: (workspace, _) =>
        {
            before = LevelTextDump.Create(workspace.Level, LevelDumpOptions.WithoutUiState);

            int stepsBefore = workspace.Undo.Bridge.History.UndoDescriptions.Count;

            result = HostRuns.Run(workspace, RoomCommandIds.SetFlag, "{\"room\": 1, \"flag\": \"outside\", \"value\": true}", asAgent: true);
            steps = workspace.Undo.Bridge.History.UndoDescriptions.Count - stepsBefore;
            after = LevelTextDump.Create(workspace.Level, LevelDumpOptions.WithoutUiState);
        });

        Exception? failure = CommandRunner.Run(commandCase, static execution => execution.Exception);

        Assert.IsNull(failure, failure?.ToString());
        Assert.AreEqual(CommandRunOutcome.Completed, result?.Outcome, result?.Message);
        Assert.AreEqual(true, result?.ReadValue<RoomFlagResult>()?.Value);
        Assert.AreEqual(0, steps);
        Assert.AreEqual(before, after);
    }

    [TestMethod]
    public void ACoreThatIsGivenWrongArgumentsOrCannotRunEndsWithoutAnyBox()
    {
        const string Area = "{\"x0\": 0, \"z0\": 0, \"x1\": 4, \"z1\": 5}";

        (string Id, string Json, Characterization.Selection Selection, CommandRunOutcome Outcome, string Message)[] cases =
        [
            (RoomCommandIds.Rename, "{\"room\": 99, \"name\": \"x\"}", Characterization.Selection.InRoom, CommandRunOutcome.InvalidArguments, "Room 99 does not exist"),
            (RoomCommandIds.Rename, "{\"room\": 0}", Characterization.Selection.InRoom, CommandRunOutcome.InvalidArguments, "name"),
            (RoomCommandIds.Rename, "{\"room\": 0, \"name\": null}", Characterization.Selection.InRoom, CommandRunOutcome.InvalidArguments, "name"),
            (RoomCommandIds.Rename, "{\"room\": -1, \"name\": \"x\"}", Characterization.Selection.InRoom, CommandRunOutcome.InvalidArguments, "Room -1 does not exist"),
            (RoomCommandIds.Move, "{\"rooms\": [4], \"x\": 5000}", Characterization.Selection.InRoom, CommandRunOutcome.InvalidArguments, "too far"),
            (RoomCommandIds.Move, "{\"rooms\": [4], \"y\": -2147483648}", Characterization.Selection.InRoom, CommandRunOutcome.InvalidArguments, "too far"),
            (RoomCommandIds.Merge, "{\"rooms\": [0, 3]}", Characterization.Selection.InRoom, CommandRunOutcome.Unavailable, "at least 2 rooms"),
            (RoomCommandIds.CreateAdjoining, "{\"room\": 0, \"side\": \"left\", \"area\": {\"x0\": 0, \"z0\": 2, \"x1\": 0, \"z1\": 4}, \"depth\": 100000}", Characterization.Selection.InRoom, CommandRunOutcome.InvalidArguments, "from 1 to 253"),
            (RoomCommandIds.CreateAdjoining, "{\"room\": 0, \"side\": \"left\", \"depth\": 254}", Characterization.Selection.InRoom, CommandRunOutcome.InvalidArguments, "from 1 to 253"),
            (RoomCommandIds.CreateAdjoining, "{\"room\": 0, \"side\": \"left\", \"depth\": 31}", Characterization.Selection.Legacy, CommandRunOutcome.InvalidArguments, "from 1 to 30"),
            (RoomCommandIds.CreateAdjoining, "{\"room\": 0, \"side\": \"up\", \"depth\": 100}", Characterization.Selection.InRoom, CommandRunOutcome.InvalidArguments, "whole number of clicks"),
            (RoomCommandIds.CreateAdjoining, "{\"room\": 0, \"side\": \"down\", \"depth\": 1000000}", Characterization.Selection.InRoom, CommandRunOutcome.InvalidArguments, "whole number of clicks"),
            (RoomCommandIds.Delete, "{\"rooms\": []}", Characterization.Selection.InRoom, CommandRunOutcome.InvalidArguments, "at least one room"),
            (RoomCommandIds.Delete, "{\"rooms\": [4, 4]}", Characterization.Selection.InRoom, CommandRunOutcome.InvalidArguments, "named twice"),
            (RoomCommandIds.Delete, "{\"rooms\": [0, 1, 2, 3, 4]}", Characterization.Selection.InRoom, CommandRunOutcome.Unavailable, "at least one room in your level"),
            (RoomCommandIds.Add, "{\"slot\": 0}", Characterization.Selection.InRoom, CommandRunOutcome.InvalidArguments, "already holds a room"),
            (RoomCommandIds.Add, "{\"slot\": 5000}", Characterization.Selection.InRoom, CommandRunOutcome.InvalidArguments, "not a slot of the level"),
            (RoomCommandIds.Move, "{\"rooms\": [4]}", Characterization.Selection.InRoom, CommandRunOutcome.InvalidArguments, "no distance"),
            (RoomCommandIds.Move, "{\"rooms\": [1], \"x\": 1}", Characterization.Selection.InRoom, CommandRunOutcome.Unavailable, "connected to selected"),
            (RoomCommandIds.Transform, "{\"rooms\": [1], \"transformation\": \"mirrorX\"}", Characterization.Selection.InRoom, CommandRunOutcome.Unavailable, "portals to the outside"),
            (RoomCommandIds.Transform, "{\"rooms\": [1], \"transformation\": \"flip\"}", Characterization.Selection.InRoom, CommandRunOutcome.InvalidArguments, "transformation"),
            (RoomCommandIds.Merge, "{\"rooms\": [1]}", Characterization.Selection.InRoom, CommandRunOutcome.Unavailable, "at least 2 rooms"),
            (RoomCommandIds.Merge, "{\"rooms\": [0, 2]}", Characterization.Selection.InRoom, CommandRunOutcome.Unavailable, "overlap"),
            (RoomCommandIds.Split, "{\"room\": 0, \"area\": {\"x0\": 0, \"z0\": 0, \"x1\": 500, \"z1\": 1}}", Characterization.Selection.InRoom, CommandRunOutcome.InvalidArguments, "is not inside room 0"),
            (RoomCommandIds.Split, "{\"room\": 0, \"area\": {\"x0\": 5, \"z0\": 2, \"x1\": 2, \"z1\": 4}}", Characterization.Selection.InRoom, CommandRunOutcome.InvalidArguments, "is empty"),
            (RoomCommandIds.Crop, "{\"room\": 4, \"area\": {\"x0\": 1, \"z0\": 1, \"x1\": 2, \"z1\": 2}}", Characterization.Selection.InRoom, CommandRunOutcome.InvalidArguments, "at least 3 by 3"),
            (RoomCommandIds.Crop, "{\"room\": 0, \"area\": " + Area + "}", Characterization.Selection.InRoom, CommandRunOutcome.Unavailable, "removeOutside"),
            (RoomCommandIds.Resize, "{\"room\": 4}", Characterization.Selection.InRoom, CommandRunOutcome.InvalidArguments, "at least one side"),
            (RoomCommandIds.Resize, "{\"room\": 4, \"west\": -2, \"east\": -2}", Characterization.Selection.InRoom, CommandRunOutcome.InvalidArguments, "at least 3"),
            (RoomCommandIds.Resize, "{\"room\": 4, \"east\": 300, \"allowOversized\": true}", Characterization.Selection.InRoom, CommandRunOutcome.InvalidArguments, "at most 255"),
            (RoomCommandIds.Resize, "{\"room\": 0, \"east\": 30}", Characterization.Selection.Legacy, CommandRunOutcome.Unavailable, "allowOversized"),
            (RoomCommandIds.Resize, "{\"room\": 0, \"east\": -3}", Characterization.Selection.InRoom, CommandRunOutcome.Unavailable, "removeOutside"),
            (RoomCommandIds.Resize, "{\"room\": 9}", Characterization.Selection.InRoom, CommandRunOutcome.InvalidArguments, "does not exist"),
            (RoomCommandIds.CreateAdjoining, "{\"room\": 0, \"side\": \"up\", \"depth\": 0}", Characterization.Selection.InRoom, CommandRunOutcome.InvalidArguments, "depth"),
            (RoomCommandIds.CreateAdjoining, "{\"room\": 0, \"side\": \"left\", \"area\": {\"x0\": 3, \"z0\": 3, \"x1\": 4, \"z1\": 4}}", Characterization.Selection.InRoom, CommandRunOutcome.Unavailable, "Select room border"),
            (RoomCommandIds.CreateAdjoining, "{\"room\": 0, \"side\": \"roof\"}", Characterization.Selection.InRoom, CommandRunOutcome.InvalidArguments, "side"),
            (RoomCommandIds.SetFlag, "{\"room\": 0, \"flag\": \"noCaustics\"}", Characterization.Selection.Legacy, CommandRunOutcome.Unavailable, "No caustics is not supported in current game version."),
            (RoomCommandIds.SetFlag, "{\"room\": 0, \"flag\": \"shiny\"}", Characterization.Selection.InRoom, CommandRunOutcome.InvalidArguments, "flag"),
            (RoomCommandIds.SelectByTags, "{\"tags\": []}", Characterization.Selection.InRoom, CommandRunOutcome.InvalidArguments, "at least one tag"),
            (RoomCommandIds.SelectConnected, "{\"rooms\": [7]}", Characterization.Selection.InRoom, CommandRunOutcome.InvalidArguments, "Room 7 does not exist"),
            (RoomCommandIds.Edit, "{\"room\": 0, \"type\": \"rain\"}", Characterization.Selection.InRoom, CommandRunOutcome.Unavailable, "rain and snow rooms are TRNG only"),
            (RoomCommandIds.Edit, "{\"room\": 0, \"type\": \"quicksand\"}", Characterization.Selection.Legacy, CommandRunOutcome.Unavailable, "The room types of TR2: normal, water"),
            (RoomCommandIds.Edit, "{\"room\": 0, \"reverberation\": 1}", Characterization.Selection.Legacy, CommandRunOutcome.Unavailable, "from TR3 on"),
            (RoomCommandIds.Edit, "{\"room\": 0, \"reverberation\": 5}", Characterization.Selection.InRoom, CommandRunOutcome.InvalidArguments, "from 0 to 4"),
            (RoomCommandIds.Edit, "{\"room\": 0, \"type\": \"water\", \"typeStrength\": 2}", Characterization.Selection.InRoom, CommandRunOutcome.InvalidArguments, "has no strength"),
            (RoomCommandIds.Edit, "{\"room\": 0, \"effectStrength\": 5}", Characterization.Selection.InRoom, CommandRunOutcome.InvalidArguments, "from 0 to 4"),
            (RoomCommandIds.Edit, "{\"room\": 0, \"tags\": [\"two words\"]}", Characterization.Selection.InRoom, CommandRunOutcome.InvalidArguments, "two words")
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

    [TestMethod]
    public void ARoomThatIsLockedRefusesTheMove_AndAnExplicitUnlockLetsItMove()
    {
        CommandRunResult? refused = null;
        CommandRunResult? moved = null;

        var commandCase = new CommandCase("SwitchTool3", string.Empty, Characterization.Selection.InRoom, Action: (workspace, _) =>
        {
            HostRuns.RunToCompletion(workspace, RoomCommandIds.SetFlag, "{\"room\": 4, \"flag\": \"locked\"}");
            refused = HostRuns.Run(workspace, RoomCommandIds.Move, "{\"rooms\": [4], \"x\": 1}", asAgent: true);
            HostRuns.RunToCompletion(workspace, RoomCommandIds.SetFlag, "{\"room\": 4, \"flag\": \"locked\", \"value\": false}");
            moved = HostRuns.Run(workspace, RoomCommandIds.Move, "{\"rooms\": [4], \"x\": 1}", asAgent: true);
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

        var commandCase = new CommandCase("SwitchTool3", string.Empty, Characterization.Selection.InRoom, Action: (workspace, _) =>
        {
            before = LevelTextDump.Create(workspace.Level, LevelDumpOptions.WithoutUiState);

            int stepsBefore = workspace.Undo.Bridge.History.UndoDescriptions.Count;

            result = HostRuns.Run(workspace, RoomCommandIds.Transform, "{\"rooms\": [1], \"transformation\": \"mirrorX\", \"removeOutsidePortals\": true}", asAgent: true);
            steps = workspace.Undo.Bridge.History.UndoDescriptions.Count - stepsBefore;

            HostRuns.RunToCompletion(workspace, "edit.undo");
            undone = LevelTextDump.Create(workspace.Level, LevelDumpOptions.WithoutUiState);
        });

        Exception? failure = CommandRunner.Run(commandCase, static execution => execution.Exception);

        Assert.IsNull(failure, failure?.ToString());
        Assert.AreEqual(CommandRunOutcome.Completed, result?.Outcome, result?.Message);
        Assert.AreEqual(1, steps);
        Assert.AreEqual(before, undone);
    }

    [TestMethod]
    [DynamicData(nameof(Pairs), DynamicDataSourceType.Property, DynamicDataDisplayName = nameof(DisplayName))]
    public void TheCoreChangesTheLevelAsTheInteractiveCommandDoes(string interactive, string core, string template)
    {
        CommandCase commandCase = CommandCases.Find(interactive);
        Characterization.Selection selection = commandCase.Selection;
        string area = selection.Sectors is { } sectors ? "{\"x0\": " + sectors.X0 + ", \"z0\": " + sectors.Y0 + ", \"x1\": " + sectors.X1 + ", \"z1\": " + sectors.Y1 + "}" : "null";
        string json = "{" + template
            .Replace("{rooms}", "[" + string.Join(", ", selection.Rooms) + "]", StringComparison.Ordinal)
            .Replace("{room}", selection.Rooms[0].ToString(System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal)
            .Replace("{area}", area, StringComparison.Ordinal) + "}";

        // The command of the user selects the room that it made, which the core of an agent does not (the level remembers the selected room in its settings), so that line is left out of both.
        List<string> expected = [.. CommandRunner.Run(commandCase, static execution => LineDiff.Compare(execution.DumpBefore, execution.DumpAfter)).Where(static line => !line.Contains("settings LastSelectedRoom=", StringComparison.Ordinal))];
        StrictCoreRun run = StrictCoreRuns.Run(selection, core, json);

        Assert.AreEqual(CommandRunOutcome.Completed, run.Result.Outcome, core + ": " + run.Result.Message);
        Assert.IsTrue(expected.Count > 0, interactive + " changes the level, so the comparison says something.");
        CollectionAssert.AreEqual(expected, LineDiff.Compare(run.DumpBefore, run.DumpAfter).Where(static line => !line.Contains("settings LastSelectedRoom=", StringComparison.Ordinal)).ToList(), $"{core} {json} changed the level differently from {interactive}.");
    }

    [TestMethod]
    [DynamicData(nameof(UndoCores), DynamicDataSourceType.Property, DynamicDataDisplayName = nameof(DisplayName))]
    public void ACoreIsOneUndoStepThatUndoTakesBack(string id, string json)
    {
        string before = string.Empty;
        string changed = string.Empty;
        string undone = string.Empty;
        int steps = 0;

        var commandCase = new CommandCase("SwitchTool3", string.Empty, Characterization.Selection.InRoom, Action: (workspace, _) =>
        {
            before = LevelTextDump.Create(workspace.Level, LevelDumpOptions.WithoutUiState);

            int stepsBefore = workspace.Undo.Bridge.History.UndoDescriptions.Count;

            HostRuns.RunToCompletion(workspace, id, json);
            changed = LevelTextDump.Create(workspace.Level, LevelDumpOptions.WithoutUiState);
            steps = workspace.Undo.Bridge.History.UndoDescriptions.Count - stepsBefore;

            HostRuns.RunToCompletion(workspace, "edit.undo");
            undone = LevelTextDump.Create(workspace.Level, LevelDumpOptions.WithoutUiState);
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

        var commandCase = new CommandCase("SwitchTool3", string.Empty, Characterization.Selection.InRoom, Action: (workspace, _) =>
        {
            int stepsBefore = workspace.Undo.Bridge.History.UndoDescriptions.Count;

            workspace.Hear(eventObject =>
            {
                if (eventObject is RoomPropertiesChangedMessage)
                    throw new InvalidOperationException("The view failed.");
            });

            result = HostRuns.Run(workspace, RoomCommandIds.SetFlag, "{\"room\": 1, \"flag\": \"locked\"}", asAgent: true);
            steps = workspace.Undo.Bridge.History.UndoDescriptions.Count - stepsBefore;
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

    [TestMethod]
    public void TheSelectionsAnswerWhatTheyMatched_AndLeaveTheSelectionAloneWhenNothingMatches()
    {
        CommandRunResult? byTags = null;
        CommandRunResult? byKind = null;
        CommandRunResult? repeated = null;
        int[] selectedAfter = [];

        var commandCase = new CommandCase("SwitchTool3", string.Empty, Characterization.Selection.InRoom, Action: (workspace, _) =>
        {
            byTags = HostRuns.Run(workspace, RoomCommandIds.SelectByTags, "{\"tags\": [\"absent\"]}", asAgent: true);

            HostRuns.RunToCompletion(workspace, RoomCommandIds.SetFlag, "{\"room\": 4, \"flag\": \"skybox\", \"value\": false}");
            byKind = HostRuns.Run(workspace, RoomCommandIds.SelectWhere, "{\"kind\": \"sky\"}", asAgent: true);
            selectedAfter = [.. workspace.Selection.Rooms.Select(room => Array.IndexOf(workspace.Level.Rooms, room))];

            repeated = HostRuns.Run(workspace, RoomCommandIds.SelectByTags, "{\"tags\": [\"main\", \"main\"], \"all\": true}", asAgent: true);
        });

        Exception? failure = CommandRunner.Run(commandCase, static execution => execution.Exception);

        Assert.IsNull(failure, failure?.ToString());
        Assert.AreEqual(CommandRunOutcome.Completed, byTags?.Outcome, byTags?.Message);
        Assert.AreEqual(0, byTags?.ReadValue<RoomsResult>()?.Rooms.Count, "No room has the tag, so nothing matched.");
        Assert.AreEqual(CommandRunOutcome.Completed, byKind?.Outcome, byKind?.Message);
        Assert.AreEqual(0, byKind?.ReadValue<RoomsResult>()?.Rooms.Count, "No room shows the sky any more, so nothing matched.");
        CollectionAssert.AreEqual(new[] { FixtureLevel.HallSlot }, selectedAfter, "The selection stays as it was.");
        Assert.IsTrue(repeated?.ReadValue<RoomsResult>()?.Rooms.Contains(FixtureLevel.HallSlot), "A tag that is named twice is one tag.");
    }

    [TestMethod]
    public void ASplitAnswersTheSlotsOfTheNewRoomAndOfTheNewFlipRoom()
    {
        StrictCoreRun hall = StrictCoreRuns.Run(Characterization.Selection.InRoom, RoomCommandIds.Split, "{\"room\": 0, \"area\": {\"x0\": 2, \"z0\": 2, \"x1\": 5, \"z1\": 4}}");
        StrictCoreRun island = StrictCoreRuns.Run(Characterization.Selection.InRoom, RoomCommandIds.Split, "{\"room\": 4, \"area\": {\"x0\": 2, \"z0\": 2, \"x1\": 3, \"z1\": 3}}");

        Assert.AreEqual(CommandRunOutcome.Completed, hall.Result.Outcome, hall.Result.Message);
        Assert.AreEqual(5, hall.Result.ReadValue<SplitRoomResult>()?.Room);
        Assert.AreEqual(6, hall.Result.ReadValue<SplitRoomResult>()?.FlipRoom, "The hall has a flip room, which is split too.");
        Assert.AreEqual(CommandRunOutcome.Completed, island.Result.Outcome, island.Result.Message);
        Assert.AreEqual(5, island.Result.ReadValue<SplitRoomResult>()?.Room);
        Assert.IsNull(island.Result.ReadValue<SplitRoomResult>()?.FlipRoom);
    }

    [TestMethod]
    public void DeletingARoomThatATriggerPointsAtCountsTheTriggersThatWentWithIt()
    {
        int? baseline = RunDeleteOfTheHall(withTrigger: false);
        int? withTrigger = RunDeleteOfTheHall(withTrigger: true);

        Assert.IsNotNull(baseline);
        Assert.AreEqual(baseline + 1, withTrigger, "The trigger in the island that points at the hall is one more trigger that goes with it.");
    }

    [TestMethod]
    public void ACoreThatMakesARoomIsRefusedWithoutAnyChangeWhenTheLevelIsFull()
    {
        (string Id, string Json)[] cases =
        [
            (RoomCommandIds.Add, "{}"),
            (RoomCommandIds.Duplicate, "{\"room\": 1}"),
            (RoomCommandIds.Split, "{\"room\": 1, \"area\": {\"x0\": 2, \"z0\": 2, \"x1\": 3, \"z1\": 3}}"),
            (RoomCommandIds.CreateAdjoining, "{\"room\": 1, \"side\": \"up\"}")
        ];

        foreach ((string id, string json) in cases)
        {
            CommandRunResult? result = null;
            string before = string.Empty;
            string after = string.Empty;

            var commandCase = new CommandCase("SwitchTool3", string.Empty, Characterization.Selection.InRoom, Action: (workspace, _) =>
            {
                RoomSlots.Fill(workspace);
                before = LevelTextDump.Create(workspace.Level, LevelDumpOptions.WithoutUiState);
                result = HostRuns.Run(workspace, id, json, asAgent: true);
                after = LevelTextDump.Create(workspace.Level, LevelDumpOptions.WithoutUiState);
            });

            using var strict = new DialogServiceScope(strict: true);

            (int toasts, Exception? failure) = CommandRunner.Run(commandCase, static execution => (execution.Messages.Count, execution.Exception));

            Assert.IsNull(failure, failure?.ToString());
            Assert.AreEqual(CommandRunOutcome.Unavailable, result?.Outcome, id + ": " + result?.Message);
            StringAssert.Contains(result?.Message ?? string.Empty, "Maximum amount of rooms", id);
            Assert.AreEqual(before, after, id + " changed the level.");
            Assert.AreEqual(0, toasts, id);
            Assert.AreEqual(0, strict.Calls, id);
        }
    }

    [TestMethod]
    public void ASplitOfARoomWithAFlipRoomNeedsTwoFreeSlots()
    {
        CommandRunResult? hall = null;
        CommandRunResult? annex = null;

        var commandCase = new CommandCase("SwitchTool3", string.Empty, Characterization.Selection.InRoom, Action: (workspace, _) =>
        {
            RoomSlots.Fill(workspace, keepFree: 1);
            hall = HostRuns.Run(workspace, RoomCommandIds.Split, "{\"room\": 0, \"area\": {\"x0\": 2, \"z0\": 2, \"x1\": 5, \"z1\": 4}}", asAgent: true);
            annex = HostRuns.Run(workspace, RoomCommandIds.Split, "{\"room\": 1, \"area\": {\"x0\": 2, \"z0\": 2, \"x1\": 3, \"z1\": 3}}", asAgent: true);
        });

        Exception? failure = CommandRunner.Run(commandCase, static execution => execution.Exception);

        Assert.IsNull(failure, failure?.ToString());
        Assert.AreEqual(CommandRunOutcome.Unavailable, hall?.Outcome, hall?.Message);
        Assert.AreEqual(CommandRunOutcome.Completed, annex?.Outcome, annex?.Message);
    }

    [TestMethod]
    public void TheEntryPointsOfTheOldCommandsShowTheSameToastWhenTheLevelIsFull()
    {
        string[] toasts = [];
        Exception? failure = null;

        var commandCase = new CommandCase("SwitchTool3", string.Empty, Characterization.Selection.InSectors, Action: (workspace, _) =>
        {
            RoomSlots.Fill(workspace);

            var wrappers = workspace.Get<RoomInteractiveCommands>();

            // The context menu of the sectors and the 3D view reach the same code as the key.
            wrappers.Split(null);
            wrappers.CreateAdjoining(RoomSide.Up);
            CommandRefusedException.ReportOn(workspace.Get<INotificationService>(), () => workspace.Get<AdjoiningRooms>().Make(workspace.Room, workspace.Selection.Sectors, TombLib.LevelData.PortalDirection.Ceiling, true, Room.DefaultHeight));
            wrappers.Duplicate();
        });

        (toasts, failure) = CommandRunner.Run(commandCase, static execution => (execution.Messages.ToArray(), execution.Exception));

        Assert.IsNull(failure, failure?.ToString());
        Assert.AreEqual(4, toasts.Length, string.Join("; ", toasts));
        Assert.IsTrue(toasts.All(static toast => toast.Contains("Maximum amount of rooms reached", StringComparison.Ordinal)), string.Join("; ", toasts));
    }

    [TestMethod]
    public void TheWrappersNeverLetInvalidArgumentsOutToTheUser()
    {
        // A selection that sticks out of the room, as an older room size can leave it, for each kind of room that the wrappers make.
        (string[] splitToasts, int splitRooms, Exception? splitFailure) = RunWithStaleSelection(static wrappers => wrappers.Split(null));

        Assert.IsNull(splitFailure, splitFailure?.ToString());
        Assert.AreEqual(0, splitRooms, "Nothing is split off.");
        Assert.IsTrue(splitToasts.Any(static toast => toast.Contains("not suitable for splitting", StringComparison.Ordinal)), string.Join("; ", splitToasts));

        // The old selection was moved into the room the way the room does it for its side: a room at the left needs the border of the room, and the stale selection has moved to the other side.
        (string[] leftToasts, int leftRooms, Exception? leftFailure) = RunWithStaleSelection(static wrappers => wrappers.CreateAdjoining(RoomSide.Left));

        Assert.IsNull(leftFailure, leftFailure?.ToString());
        Assert.AreEqual(0, leftRooms);
        Assert.IsTrue(leftToasts.Any(static toast => toast.Contains("Select room border to attach it", StringComparison.Ordinal)), string.Join("; ", leftToasts));

        // A room at the right touches the border where the selection has moved to, so the old command made it there.
        (string[] rightToasts, int rightRooms, Exception? rightFailure) = RunWithStaleSelection(static wrappers => wrappers.CreateAdjoining(RoomSide.Right));

        Assert.IsNull(rightFailure, rightFailure?.ToString());
        Assert.AreEqual(1, rightRooms);
        Assert.AreEqual(0, rightToasts.Length, string.Join("; ", rightToasts));

        (string[] upToasts, _, Exception? upFailure) = RunWithStaleSelection(static wrappers => wrappers.CreateAdjoining(RoomSide.Up));

        Assert.IsNull(upFailure, upFailure?.ToString());
        Assert.AreEqual(0, upToasts.Length, string.Join("; ", upToasts));
    }

    [TestMethod]
    public void AMoveOfNoDistanceMakesNoStepAndNoToast()
    {
        string[] toasts = [];
        Exception? failure = null;

        var commandCase = new CommandCase("SwitchTool3", string.Empty, Characterization.Selection.OnIsland, Action: (workspace, _) =>
        {
            // The step height of the editor can be zero.
            int stepsBefore = workspace.Undo.Bridge.History.UndoDescriptions.Count;

            workspace.Get<RoomInteractiveCommands>().MoveSelected(VectorInt3.Zero);

            Assert.AreEqual(stepsBefore, workspace.Undo.Bridge.History.UndoDescriptions.Count, "A move of no distance makes no step.");
        });

        (toasts, failure) = CommandRunner.Run(commandCase, static execution => (execution.Messages.ToArray(), execution.Exception));

        Assert.IsNull(failure, failure?.ToString());
        Assert.AreEqual(0, toasts.Length, string.Join("; ", toasts));
    }

    [TestMethod]
    public void ARoomAtASideIsRefusedForItsBorderBeforeForAFullLevel()
    {
        string[] toasts = [];
        Exception? failure = null;

        var commandCase = new CommandCase("SwitchTool3", string.Empty, Characterization.Selection.InSectors, Action: (workspace, _) =>
        {
            RoomSlots.Fill(workspace);
            workspace.Get<RoomInteractiveCommands>().CreateAdjoining(RoomSide.Left);
        });

        (toasts, failure) = CommandRunner.Run(commandCase, static execution => (execution.Messages.ToArray(), execution.Exception));

        Assert.IsNull(failure, failure?.ToString());
        Assert.AreEqual(1, toasts.Length, string.Join("; ", toasts));
        StringAssert.Contains(toasts[0], "Select room border to attach it");
    }

    [TestMethod]
    public void MovingALockedRoomWithTheOldCommand_FollowsTheSettingAndTheAnswerOfTheQuestion()
    {
        // The small message: a toast, no question, nothing moves.
        (string[] smallToasts, int smallQuestions, bool smallMoved, bool smallLocked) = RunLockedMove(small: true, answer: MessageBoxOutcome.Yes);

        Assert.IsTrue(smallToasts.Any(static toast => toast.Contains("Can't move rooms because some rooms are locked", StringComparison.Ordinal)), string.Join("; ", smallToasts));
        Assert.AreEqual(0, smallQuestions);
        Assert.IsFalse(smallMoved);
        Assert.IsTrue(smallLocked);

        // The question answered with No: nothing moves, the room stays locked.
        (string[] noToasts, int noQuestions, bool noMoved, bool noLocked) = RunLockedMove(small: false, answer: MessageBoxOutcome.No);

        Assert.AreEqual(0, noToasts.Length, string.Join("; ", noToasts));
        Assert.AreEqual(1, noQuestions);
        Assert.IsFalse(noMoved);
        Assert.IsTrue(noLocked);

        // The question answered with Yes: the room is unlocked and moves.
        (string[] yesToasts, int yesQuestions, bool yesMoved, bool yesLocked) = RunLockedMove(small: false, answer: MessageBoxOutcome.Yes);

        Assert.AreEqual(0, yesToasts.Length, string.Join("; ", yesToasts));
        Assert.AreEqual(1, yesQuestions);
        Assert.IsTrue(yesMoved, "The question says that the command continues.");
        Assert.IsFalse(yesLocked);
    }

    [TestMethod]
    public void EveryCoreOfTheCatalogIsInTheTableOfTheUndoStepsOrInTheSetOfTheCoresThatMakeNone_AndTheSetMakesNone()
    {
        string[] inTable = [.. UndoCores.Select(static row => (string)row[0])];
        string[] catalog = [];

        StaUiThread.Run(() =>
        {
            using var rig = GroupHostRig.Create(null);

            catalog = [.. rig.Host.Catalog.Descriptors.Select(static descriptor => descriptor.Id).Where(IsCoreOfTheGroup)];
        });

        foreach (string id in catalog)
        {
            Assert.IsTrue(inTable.Contains(id) ^ s_noStep.ContainsKey(id), id + " is in the table of the undo steps or in the set of the cores that make none, and not in both. A new core needs a decision.");
        }

        foreach ((string id, (string arguments, string reason)) in s_noStep)
        {
            CommandRunResult? result = null;
            int steps = -1;

            var commandCase = new CommandCase("SwitchTool3", string.Empty, Characterization.Selection.InRoom, Action: (workspace, _) =>
            {
                int stepsBefore = workspace.Undo.Bridge.History.UndoDescriptions.Count;

                result = HostRuns.Run(workspace, id, arguments.Length == 0 ? null : arguments, asAgent: true);
                steps = workspace.Undo.Bridge.History.UndoDescriptions.Count - stepsBefore;
            });

            Exception? failure = CommandRunner.Run(commandCase, static execution => execution.Exception);

            Assert.IsNull(failure, failure?.ToString());
            Assert.AreEqual(CommandRunOutcome.Completed, result?.Outcome, id + ": " + result?.Message);
            Assert.AreEqual(0, steps, id + " makes no step: " + reason);
        }
    }

    // The cores of the catalog that the group declares: the rooms.* ids that no other group declares.
    private static bool IsCoreOfTheGroup(string id)
        => id.StartsWith("rooms.", StringComparison.Ordinal) && !s_ofOtherGroups.Contains(id);

    private static int? RunDeleteOfTheHall(bool withTrigger)
    {
        CommandRunResult? result = null;

        var commandCase = new CommandCase("SwitchTool3", string.Empty, Characterization.Selection.InRoom, Action: (workspace, handles) =>
        {
            if (withTrigger)
            {
                handles.Island.AddObject(workspace.Level, new TriggerInstance(new RectangleInt2(2, 2, 2, 2))
                {
                    TriggerType = TriggerType.Trigger,
                    TargetType = TriggerTargetType.FlipEffect,
                    Target = new TriggerParameterUshort(176),
                    Timer = handles.Hall
                });
            }

            result = HostRuns.Run(workspace, RoomCommandIds.Delete, "{\"rooms\": [0]}", asAgent: true);
        });

        Exception? failure = CommandRunner.Run(commandCase, static execution => execution.Exception);

        Assert.IsNull(failure, failure?.ToString());
        Assert.AreEqual(CommandRunOutcome.Completed, result?.Outcome, result?.Message);

        return result?.ReadValue<DeleteRoomsResult>()?.TriggersRemoved;
    }

    private static (string[] Toasts, int NewRooms, Exception? Failure) RunWithStaleSelection(Action<RoomInteractiveCommands> command)
    {
        int roomsBefore = 0;
        int roomsAfter = 0;

        var commandCase = new CommandCase("SwitchTool3", string.Empty, Characterization.Selection.InSectors, Action: (workspace, _) =>
        {
            roomsBefore = workspace.Level.ExistingRooms.Count;
            workspace.Selection.SelectSectors(new SectorSelection { Start = new VectorInt2(40, 40), End = new VectorInt2(42, 42) });

            command(workspace.Get<RoomInteractiveCommands>());

            roomsAfter = workspace.Level.ExistingRooms.Count;
        });

        (string[] toasts, Exception? failure) = CommandRunner.Run(commandCase, static execution => (execution.Messages.ToArray(), execution.Exception));

        return (toasts, roomsAfter - roomsBefore, failure);
    }

    private static (string[] Toasts, int Questions, bool Moved, bool Locked) RunLockedMove(bool small, MessageBoxOutcome answer)
    {
        int questions = 0;
        bool moved = false;
        bool locked = false;

        var commandCase = new CommandCase("SwitchTool3", string.Empty, Characterization.Selection.OnIsland, Action: (workspace, handles) =>
        {
            handles.Island.Properties.Locked = true;
            _ = workspace.Settings.SetAsync(InterfaceSettings.OnlyShowSmallMessageWhenRoomIsLocked, small).Result;

            var wrappers = new RoomInteractiveCommands(
                workspace.Get<ISelectionService>(),
                workspace.Get<INotificationService>(),
                workspace.Get<ILevelDocument>(),
                workspace.Get<LockedRooms>(),
                workspace.Get<UserRoomServices>(),
                workspace.Get<RoomShapeServices>(),
                workspace.Get<RoomPropertyServices>(),
                workspace.Get<RoomSelectionServices>(),
                question =>
                {
                    questions++;
                    StringAssert.Contains(question, "Unlock and continue?");

                    return answer;
                });
            VectorInt3 before = handles.Island.Position;

            wrappers.MoveSelected(new VectorInt3(1, 0, 0));
            moved = handles.Island.Position != before;
            locked = handles.Island.Properties.Locked;
        });

        (string[] toasts, Exception? failure) = CommandRunner.Run(commandCase, static execution => (execution.Messages.ToArray(), execution.Exception));

        Assert.IsNull(failure, failure?.ToString());

        return (toasts, questions, moved, locked);
    }
}
