using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.Commands;
using Nickelony.Toolkit.MessageBox;
using System.IO;
using System.Text.RegularExpressions;
using TestSupport;
using TombEditor.Commands;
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
/// The Rooms command group: the interactive ids that it claims and their entries in the command table, the refusals that the wrappers show, and the locked rooms.
/// </summary>
[TestClass]
[DoNotParallelize]
public class RoomGroupTests
{
    // The interactive commands of the type Rooms that another group claims, each with the contributor of that group and the reason.
    private static readonly Dictionary<string, (string Contributor, string Reason)> s_ofOtherGroups = new(StringComparer.Ordinal)
    {
        ["EditAmbientLight"] = ("lights", "the ambient light is lighting"),
        ["ToggleClassicPortalMirror"] = ("sectors", "it works on the selected portal")
    };

    // The commands whose bodies in the command table are one call of the wrappers; the others call a method that holds a dialog, or open a window.
    private static readonly string[] s_wrapped =
    [
        "SelectPreviousRoom", "MoveRoomLeft", "MoveRoomRight", "MoveRoomForward", "MoveRoomBack", "MoveRoomUp", "MoveRoomDown", "MoveRoomUp4Clicks", "MoveRoomDown4Clicks", "AddNewRoom", "DuplicateRoom",
        "SelectConnectedRooms", "LockRoom", "HideRoom", "SplitRoom", "NewRoomUp", "NewRoomDown", "NewRoomLeft", "NewRoomRight", "NewRoomFront", "NewRoomBack", "EditRoomName", "ToggleFlipMap",
        "SetRoomOutside", "SetRoomSkybox", "SetRoomNoLensflare", "SetRoomNoPathfinding", "SetRoomCold", "SetRoomNoCaustics", "SetRoomDamage", "SelectSkyRooms", "SelectWaterRooms", "SelectOutsideRooms",
        "SelectQuicksandRooms"
    ];

    [TestMethod]
    public void TheGroupDeclaresTheInteractiveIdsOfTheTypeRooms_AsInteractiveWrappersWithTheTitlesOfBefore_AndLeavesTwoToOtherGroups()
    {
        StaUiThread.Run(() =>
        {
            using var rig = GroupHostRig.Create(null);

            CommandGroupContributor[] groups = [.. rig.Services.GetServices<ICommandGroup>().OfType<CommandGroupContributor>()];
            string[] claimed = [.. groups.OfType<RoomsCommandContributor>().Single().ClaimedIds];
            CommandObj[] rooms = [.. CommandHandler.Commands.Where(static command => command.Type == CommandType.Rooms)];
            CommandObj[] expected = [.. rooms.Where(static command => !s_ofOtherGroups.ContainsKey(command.Name))];

            Assert.AreEqual(rooms.Length - s_ofOtherGroups.Count, claimed.Length);
            CollectionAssert.AreEquivalent(expected.Select(static command => command.Name).ToArray(), claimed);
            CollectionAssert.DoesNotContain(claimed, "AddPortal", "AddPortal belongs to the Geometry group.");

            foreach ((string name, (string contributor, string reason)) in s_ofOtherGroups)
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
    public void ACommandWhoseEditorEventFails_KeepsTheChangeAsOneUndoStep()
    {
        // A view that fails when it hears the change is the outside world that fails after the level changed: the run is Failed, and the change stays one step that undo can take back.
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

            result = HostRuns.Run(workspace, "LockRoom");
            steps = workspace.Undo.Bridge.History.UndoDescriptions.Count - stepsBefore;
        });

        _ = CommandRunner.Run(commandCase, static execution => execution.Exception);

        Assert.AreEqual(CommandRunOutcome.Failed, result?.Outcome);
        StringAssert.Contains(result?.Exception?.Message ?? string.Empty, "The view failed.");
        Assert.AreEqual(1, steps, "The change stays as one step.");
    }

    [TestMethod]
    public void ASelectionOfAKindThatNoRoomHas_LeavesTheSelectionAlone()
    {
        int[] selectedAfter = [];

        var commandCase = new CommandCase("SwitchTool3", string.Empty, Characterization.Selection.InRoom, Action: (workspace, _) =>
        {
            foreach (Room room in workspace.Level.ExistingRooms)
                room.Properties.FlagHorizon = false;

            workspace.Get<RoomInteractiveCommands>().SelectWhere(RoomSelectionKind.Sky);
            selectedAfter = [.. workspace.Selection.Rooms.Select(room => Array.IndexOf(workspace.Level.Rooms, room))];
        });

        Exception? failure = CommandRunner.Run(commandCase, static execution => execution.Exception);

        Assert.IsNull(failure, failure?.ToString());
        CollectionAssert.AreEqual(new[] { FixtureLevel.HallSlot }, selectedAfter, "The selection stays as it was.");
    }

    [TestMethod]
    public void ASplitOfARoomWithAFlipRoomNeedsTwoFreeSlots()
    {
        CommandRefusedException? refused = null;
        Room? split = null;

        var commandCase = new CommandCase("SwitchTool3", string.Empty, Characterization.Selection.InRoom, Action: (workspace, _) =>
        {
            RoomSlots.Fill(workspace, keepFree: 1);

            var splitting = workspace.Get<RoomSplitting>();

            refused = Assert.ThrowsException<CommandRefusedException>(() => splitting.Split(workspace.Level.Rooms[0]!, new RectangleInt2(2, 2, 5, 4)));
            split = splitting.Split(workspace.Level.Rooms[1]!, new RectangleInt2(2, 2, 3, 3));
        });

        Exception? failure = CommandRunner.Run(commandCase, static execution => execution.Exception);

        Assert.IsNull(failure, failure?.ToString());
        StringAssert.Contains(refused?.Message ?? string.Empty, "Maximum amount of rooms");
        Assert.IsNotNull(split);
    }

    [TestMethod]
    public void TheEntryPointsOfTheOldCommandsShowTheSameToastWhenTheLevelIsFull()
    {
        string[] toasts = [];
        string before = string.Empty;
        string after = string.Empty;
        Exception? failure = null;

        var commandCase = new CommandCase("SwitchTool3", string.Empty, Characterization.Selection.InSectors, Action: (workspace, _) =>
        {
            RoomSlots.Fill(workspace);
            before = LevelTextDump.Create(workspace.Level, LevelDumpOptions.WithoutUiState);

            var wrappers = workspace.Get<RoomInteractiveCommands>();

            // The context menu of the sectors and the 3D view reach the same code as the key.
            wrappers.Split(null);
            wrappers.CreateAdjoining(PortalDirection.Ceiling);
            CommandRefusedException.ReportOn(workspace.Get<INotificationService>(), () => workspace.Get<AdjoiningRooms>().Make(workspace.Room, workspace.Selection.Sectors, PortalDirection.Ceiling, true, Room.DefaultHeight));
            wrappers.Duplicate();
            wrappers.Add();

            after = LevelTextDump.Create(workspace.Level, LevelDumpOptions.WithoutUiState);
        });

        (toasts, failure) = CommandRunner.Run(commandCase, static execution => (execution.Messages.ToArray(), execution.Exception));

        Assert.IsNull(failure, failure?.ToString());
        Assert.AreEqual(5, toasts.Length, string.Join("; ", toasts));
        Assert.AreEqual(before, after, "A refused command changed the level.");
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
        (string[] leftToasts, int leftRooms, Exception? leftFailure) = RunWithStaleSelection(static wrappers => wrappers.CreateAdjoining(PortalDirection.WallNegativeX));

        Assert.IsNull(leftFailure, leftFailure?.ToString());
        Assert.AreEqual(0, leftRooms);
        Assert.IsTrue(leftToasts.Any(static toast => toast.Contains("Select room border to attach it", StringComparison.Ordinal)), string.Join("; ", leftToasts));

        // A room at the right touches the border where the selection has moved to, so the old command made it there.
        (string[] rightToasts, int rightRooms, Exception? rightFailure) = RunWithStaleSelection(static wrappers => wrappers.CreateAdjoining(PortalDirection.WallPositiveX));

        Assert.IsNull(rightFailure, rightFailure?.ToString());
        Assert.AreEqual(1, rightRooms);
        Assert.AreEqual(0, rightToasts.Length, string.Join("; ", rightToasts));

        (string[] upToasts, _, Exception? upFailure) = RunWithStaleSelection(static wrappers => wrappers.CreateAdjoining(PortalDirection.Ceiling));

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
            workspace.Get<RoomInteractiveCommands>().CreateAdjoining(PortalDirection.WallNegativeX);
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
                workspace.Get<RoomServices>(),
                workspace.Get<RoomSplitting>(),
                workspace.Get<RoomNames>(),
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
