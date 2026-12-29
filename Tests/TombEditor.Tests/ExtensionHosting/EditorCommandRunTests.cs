using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.Commands;
using System.IO;
using TestSupport;
using TombEditor.Commands;
using TombEditor.Documents;
using TombEditor.Extensions;
using TombEditor.Modes;
using TombEditor.Notifications;
using TombEditor.Selection;
using TombEditor.Shell;
using TombEditor.Tests.Surfaces;
using TombLib;
using TombLib.Extensions;
using TombLib.Extensions.Hosting;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorStructs;
using TombLib.Utils;
using TombLib.Workbench.Commands;

namespace TombEditor.Tests.ExtensionHosting;

/// <summary>
/// The commands of the editor as an extension runs them: with values, and with an outcome that says whether they did their work.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class EditorCommandRunTests
{
    private static readonly RectangleInt2 s_sectors = new(2, 2, 3, 3);

    [TestMethod]
    public void ARaiseWithANumber_IsOneStep_AndTheSameAsThatManyByHand()
        => Run(static rig =>
        {
            Room room = SelectSectors(rig);
            int before = room.Sectors[2, 2].Floor.Max;

            for (int i = 0; i < 3; i++)
                rig.Provider.GetRequiredService<InteractiveCommandRunner>().Run(CommandHandler.GetCommand("RaiseQA1Click"));

            int byHand = room.Sectors[2, 2].Floor.Max;

            for (int i = 0; i < 3; i++)
                rig.Workspace.Undo.Undo();

            Assert.AreEqual(before, room.Sectors[2, 2].Floor.Max);
            Assert.AreNotEqual(before, byHand);

            AssertDone(Execute(rig, "RaiseQA1Click", ("clicks", 3)));
            Assert.AreEqual(byHand, room.Sectors[2, 2].Floor.Max);

            rig.Workspace.Undo.Undo();
            Assert.AreEqual(before, room.Sectors[2, 2].Floor.Max);

            AssertDone(Execute(rig, "LowerQA1Click", ("clicks", 2)));
            Assert.AreEqual(before - (byHand - before) / 3 * 2, room.Sectors[2, 2].Floor.Max);
        });

    [TestMethod]
    public void AHalfThatAnExtensionSelects_IsRaisedAlone()
        => Run(static rig =>
        {
            var selection = rig.Workspace.Get<ISelectionService>();
            var shown = rig.Provider.GetForExtension<ILevelSelection>();
            Room room = SelectSectors(rig);
            SectorPart half = SectorPart.Half(SectorEdge.XpZp, SectorVerticalPart.QA);

            room.Sectors[2, 2].Floor.DiagonalSplit = DiagonalSplit.XnZn;

            SectorSurface before = room.Sectors[2, 2].Floor;

            selection.SelectSectors(new SectorSelection { Region = new SectorRegion(new RectangleInt2(2, 2, 2, 2)).WithPart(new VectorInt2(2, 2), half) });
            rig.Provider.GetRequiredService<InteractiveCommandRunner>().Run(CommandHandler.GetCommand("LowerQA1Click"));

            SectorSurface byHand = room.Sectors[2, 2].Floor;

            Assert.AreNotEqual(before.XpZp, byHand.XpZp);
            Assert.AreEqual((before.XnZn, before.XnZp, before.XpZn), (byHand.XnZn, byHand.XnZp, byHand.XpZn));

            rig.Workspace.Undo.Undo();
            selection.SelectSectors(SectorSelection.None);
            shown.SelectSectors([], [new HalfSector(2, 2, LevelFace.FloorHalf(SectorCorner.NorthEast))]);
            AssertDone(Execute(rig, "LowerQA1Click"));
            Assert.AreEqual(byHand, room.Sectors[2, 2].Floor);
        });

    // What the text about the selected halves says.
    [TestMethod]
    [DataRow("RaiseQA1Click", true)]
    [DataRow("LowerWS1Click", true)]
    [DataRow("RaiseQA1ClickSmooth", false)]
    [DataRow("FlattenFloor", false)]
    [DataRow("RaiseED1Click", false)]
    public void OnlyARaiseOrALowering_TakesTheSelectedHalf(string id, bool takesHalf)
        => Run(rig =>
        {
            Room room = rig.Workspace.Level.Rooms[0];
            Sector sector = room.Sectors[2, 2];
            LevelFace half = id.Contains("WS") ? LevelFace.CeilingHalf(SectorCorner.NorthEast) : LevelFace.FloorHalf(SectorCorner.NorthEast);

            sector.Floor.DiagonalSplit = sector.Ceiling.DiagonalSplit = DiagonalSplit.XnZn;
            sector.Floor.XpZp = 256;

            (SectorSurface, SectorSurface) ofHalf = Execute([], [new HalfSector(2, 2, half)]);
            rig.Workspace.Undo.Undo();
            (SectorSurface, SectorSurface) ofSector = Execute([new SectorArea(2, 2, 1, 1)], []);

            Assert.AreEqual(!takesHalf, ofHalf.Equals(ofSector));

            (SectorSurface, SectorSurface) Execute(IReadOnlyList<SectorArea> sectors, IReadOnlyList<HalfSector> halves)
            {
                rig.Provider.GetForExtension<ILevelSelection>().SelectSectors(sectors, halves);
                AssertDone(EditorCommandRunTests.Execute(rig, id));

                return (sector.Floor, sector.Ceiling);
            }
        });

    [TestMethod]
    public void ACommandWithTheStepHeight_TakesTheOneThatIsGiven()
        => Run(static rig =>
        {
            Room room = SelectSectors(rig);
            ProgramCommand command = Commands(rig).GetAll().Single(static command => command.Id == "RealignFloorToStepHeight");
            var step = (ChoiceOption)command.Values.Single();

            CollectionAssert.Contains(step.Choices.Select(static choice => choice.Value).ToArray(), step.Default);
            Assert.AreEqual(CommandOutcomeKind.InvalidValues, Execute(rig, "RealignFloorToStepHeight", ("step", "100")).Kind);

            room.Sectors[2, 2].Floor.XnZn = 300;
            AssertDone(Execute(rig, "RealignFloorToStepHeight", ("step", "256")));
            Assert.AreEqual(0, room.Sectors[2, 2].Floor.XnZn % 256);
        });

    [TestMethod]
    public void RoomsAreSelectedByTags_WithoutAWindow()
        => Run(static rig =>
        {
            Room[] rooms = [.. rig.Workspace.Level.ExistingRooms.Take(2)];

            rooms[0].Properties.Tags = ["cave", "wet"];
            rooms[1].Properties.Tags = ["cave"];

            AssertDone(Execute(rig, "SelectRoomsByTags", ("tags", "cave wet")));
            CollectionAssert.AreEquivalent(rooms, rig.Workspace.Get<ISelectionService>().Rooms.ToArray());

            AssertDone(Execute(rig, "SelectRoomsByTags", ("tags", "cave wet"), ("allTags", true)));
            CollectionAssert.AreEqual(new[] { rooms[0] }, rig.Workspace.Get<ISelectionService>().Rooms.ToArray());
        });

    [TestMethod]
    public void ACommandThatDoesNothing_IsNotDone()
        => Run(static rig =>
        {
            var selection = rig.Workspace.Get<ISelectionService>();

            selection.SelectSectors(SectorSelection.None);
            selection.SelectObject(null);
            rig.Workspace.Document.MarkSaved();

            foreach (string id in new[] { "RaiseQA1Click", "SmoothFloor", "EditObject", "Delete", "RotateObject45", "MoveObjectToCurrentRoom" })
            {
                CommandOutcome outcome = Execute(rig, id);

                Assert.AreNotEqual(CommandOutcomeKind.Done, outcome.Kind, id);
                Assert.IsFalse(string.IsNullOrEmpty(outcome.Reason), id);
            }

            Assert.IsFalse(rig.Workspace.Undo.UndoPossible);
        });

    [TestMethod]
    public void ACommandThatFoundNothing_IsNotDone()
        => Run(static rig =>
        {
            var selection = rig.Workspace.Get<ISelectionService>();
            Room[] selected = [rig.Workspace.Level.ExistingRooms.First()];

            selection.SelectRooms(selected);
            System.Windows.Clipboard.Clear();

            // It has no tenth tool.
            rig.Workspace.Get<IModeService>().SwitchMode(EditorMode.Lighting);

            foreach (Room room in rig.Workspace.Level.ExistingRooms)
            {
                room.Properties.Type = RoomType.Normal;
                room.Properties.FlagHorizon = false;
                room.Properties.FlagOutside = false;
            }

            AssertNotPossible(Execute(rig, "SelectRoomsByTags", ("tags", "nowhere")));

            foreach (string id in new[] { "SelectSkyRooms", "SelectWaterRooms", "SelectOutsideRooms", "SelectQuicksandRooms", "SwitchTool10", "Paste" })
                AssertNotPossible(Execute(rig, id));

            CollectionAssert.AreEqual(selected, selection.Rooms.ToArray());
            Assert.IsFalse(rig.Workspace.Undo.UndoPossible);
        });

    [TestMethod]
    public void ACutOfAllRooms_IsRefused()
        => Run(static rig =>
        {
            Room[] rooms = [.. rig.Workspace.Level.ExistingRooms];

            rig.Workspace.Get<IModeService>().SwitchMode(EditorMode.Map2D);
            rig.Workspace.Get<ISelectionService>().SelectRooms(rooms);
            rig.Workspace.Get<ISelectionService>().SelectObject(null);

            CommandOutcome outcome = Execute(rig, "Cut");

            Assert.AreEqual((CommandOutcomeKind.Unavailable, "You must have at least one room in your level."), (outcome.Kind, outcome.Reason));
            CollectionAssert.AreEqual(rooms, rig.Workspace.Level.ExistingRooms.ToArray());
        });

    [TestMethod]
    public void AReloadOfAFileThatIsGone_HasFailed()
        => Run(static rig =>
        {
            LevelSettings settings = rig.Workspace.Level.Settings;
            string wad = Path.Combine(Path.GetTempPath(), "gone", "gone.wad2");

            settings.Wads.Add(new ReferencedWad(settings, wad));

            CommandOutcome outcome = Execute(rig, "ReloadWads");

            Assert.AreEqual(CommandOutcomeKind.Failed, outcome.Kind);
            StringAssert.Contains(outcome.Reason, "gone.wad2");
        });

    [TestMethod]
    public void AUserWhoKeepsTheEditorOpen_CancelsTheQuit()
        => Run(static rig =>
        {
            var window = new RecordingShellWindow { ClosesOnQuit = false };

            using IDisposable attached = rig.Provider.GetRequiredService<ShellCommands>().Attach(window);

            Assert.AreEqual(CommandOutcomeKind.Cancelled, Execute(rig, "QuitEditor").Kind);
            window.ClosesOnQuit = true;
            AssertDone(Execute(rig, "QuitEditor"));
            Assert.AreEqual(2, window.Requests.Count);
        });

    [TestMethod]
    public void WhatTheUserIsTold_IsTheReason()
        => Run(static rig =>
        {
            var runner = rig.Provider.GetRequiredService<InteractiveCommandRunner>();
            var notifications = rig.Provider.GetRequiredService<INotificationService>();

            Assert.AreEqual("done", End(static _ => { }));
            Assert.AreEqual("done", End(_ => notifications.Notify("Copied.", PopupType.Info)), "News is no refusal.");
            Assert.AreEqual("Select a room.", End(_ => notifications.Refuse("Select a room.", PopupType.Info)));
            Assert.AreEqual("ReportedFailureException: It broke.", End(_ => notifications.Notify("It broke.", PopupType.Error)));
            Assert.AreEqual("OperationCanceledException: " + CommandEnd.Cancelled.Reason, End(static args => args.End = CommandEnd.Cancelled));
            Assert.AreEqual("Select a room.", End(args =>
            {
                notifications.Refuse("Select a room.", PopupType.Info);
                args.End = CommandEnd.Cancelled;
            }));
            Assert.AreEqual("done", End(args =>
            {
                notifications.Refuse("Not this one.", PopupType.Info);
                args.End = CommandEnd.Done;
            }), "The body knows best.");

            string End(Action<CommandArgs> body)
            {
                try
                {
                    runner.Run(new CommandObj { Name = "Test", FriendlyName = "Test", Execute = body });

                    return "done";
                }
                catch (CommandUnavailableException end)
                {
                    return (end.InnerException is { } cause ? cause.GetType().Name + ": " : string.Empty) + end.Message;
                }
            }
        });

    private static void AssertNotPossible(CommandOutcome outcome)
    {
        Assert.AreEqual(CommandOutcomeKind.Unavailable, outcome.Kind, outcome.Reason);
        Assert.IsFalse(string.IsNullOrEmpty(outcome.Reason));
    }

    private static Room SelectSectors(SurfaceRig rig)
    {
        var selection = rig.Workspace.Get<ISelectionService>();
        Room room = rig.Workspace.Level.ExistingRooms.First();

        selection.SelectRooms([room]);
        selection.SelectSectors(new SectorSelection { Region = s_sectors });

        return room;
    }

    private static IProgramCommands Commands(SurfaceRig rig)
        => rig.Provider.GetRequiredService<IProgramCommands>();

    private static CommandOutcome Execute(SurfaceRig rig, string id, params (string Name, object Value)[] values)
    {
        Task<CommandOutcome> run = Commands(rig).RunAsync(id, values.Length == 0 ? null : values.ToDictionary(static value => value.Name, static value => value.Value));

        while (!run.IsCompleted)
            SurfaceRig.Pump();

        return run.GetAwaiter().GetResult();
    }

    private static void AssertDone(CommandOutcome outcome)
        => Assert.AreEqual(CommandOutcomeKind.Done, outcome.Kind, outcome.Reason);

    private static void Run(Action<SurfaceRig> body)
        => StaUiThread.Run(() =>
        {
            using SurfaceRig rig = SurfaceRig.Create();

            rig.Provider.GetRequiredService<ExtensionProgram>().AnnounceReady();
            body(rig);
        });
}
