using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.Commands;
using System.IO;
using System.Text;
using TestSupport;
using TombEditor.Commands;
using TombEditor.Documents;
using TombEditor.Extensions;
using TombEditor.Modes;
using TombEditor.Notifications;
using TombEditor.Selection;
using TombEditor.Settings;
using TombEditor.Shell;
using TombEditor.Tests.Surfaces;
using TombLib;
using TombLib.Extensions;
using TombLib.Extensions.Hosting;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorStructs;
using TombLib.Rendering;
using TombLib.Utils;
using TombLib.Workbench.Commands;
using TombLib.Workbench.Settings;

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
    [DataRow("RaiseQA1Click", ArrowType.CornerNE, 0, "northEast", 1)]
    [DataRow("RaiseQA1Click", ArrowType.EdgeW, 0, "west", 1)]
    [DataRow("LowerQA1Click", ArrowType.EntireFace, 0, "all", 1)]
    [DataRow("LowerWS1ClickSmooth", ArrowType.EdgeN, 0, "north", 1)]
    [DataRow("RaiseQA1Click", ArrowType.EntireFace, 2, "all", 2)]
    [DataRow("LowerRF1Click", ArrowType.EntireFace, 1, "all", 1)]
    public void ARaiseOfCornersOrOfASplit_IsTheSameAsByHand(string command, ArrowType arrow, int highlighted, string corners, int split)
        => Run(rig =>
        {
            var selection = rig.Workspace.Get<ISelectionService>();
            var modes = rig.Workspace.Get<IModeService>();
            Room room = SelectSectors(rig);
            string before = Describe(room);

            selection.SelectSectors(new SectorSelection { Region = s_sectors, Arrow = arrow });
            modes.HighlightSplit(highlighted);
            rig.Provider.GetRequiredService<InteractiveCommandRunner>().Run(CommandHandler.GetCommand(command));

            string byHand = Describe(room);

            Assert.AreNotEqual(before, byHand);

            // Without the values the command does what the user would get.
            rig.Workspace.Undo.Undo();
            AssertDone(Execute(rig, command, ("clicks", 1)));
            Assert.AreEqual(byHand, Describe(room));

            rig.Workspace.Undo.Undo();
            Assert.AreEqual(before, Describe(room));
            selection.SelectSectors(new SectorSelection { Region = s_sectors, Arrow = ArrowType.CornerSW });
            modes.HighlightSplit(0);
            AssertDone(Execute(rig, command, ("corners", corners), ("split", split)));
            Assert.AreEqual(byHand, Describe(room));

            rig.Workspace.Undo.Undo();
            AssertDone(Execute(rig, command, ("corners", corners), ("split", split), ("step", "256"), ("clicks", 2)));
            rig.Workspace.Undo.Undo();
            Assert.AreEqual(before, Describe(room));
        });

    [TestMethod]
    public void TheStepOfARaise_IsTheOneThatIsGiven()
        => Run(static rig =>
        {
            rig.Provider.GetRequiredService<ISettings>().SetAsync(GeneralSettings.EnableStepHeightControlsForUnsupportedEngines, true).GetAwaiter().GetResult();

            Room room = SelectSectors(rig);
            int before = room.Sectors[2, 2].Floor.Max;

            AssertDone(Execute(rig, "RaiseQA1Click", ("clicks", 3), ("step", "32")));
            Assert.AreEqual(before + 96, room.Sectors[2, 2].Floor.Max);
            Assert.AreEqual(CommandOutcomeKind.InvalidValues, Execute(rig, "RaiseQA1Click", ("corners", "top")).Kind);
            Assert.AreEqual(CommandOutcomeKind.InvalidValues, Execute(rig, "RaiseQA1Click", ("split", 10)).Kind);
            Assert.AreEqual(before + 96, room.Sectors[2, 2].Floor.Max);
        });

    [TestMethod]
    public void ASurfaceIsFlattened_ToTheHeightThatIsGiven()
        => Run(static rig =>
        {
            Room room = SelectSectors(rig);
            string before = Describe(room);

            room.Sectors[5, 5].Floor.XnZn = -512;
            AssertDone(Execute(rig, "FlattenFloor", ("height", 768)));
            Assert.AreEqual((768, 768), (room.Sectors[2, 2].Floor.Min, room.Sectors[3, 3].Floor.Max));
            Assert.AreEqual(0, room.Sectors[4, 4].Floor.Max);

            rig.Workspace.Undo.Undo();
            AssertDone(Execute(rig, "FlattenFloor"));
            Assert.AreEqual(-512, room.Sectors[2, 2].Floor.Max);
            rig.Workspace.Undo.Undo();

            // It has no height, so it is the lowest corner of the room again.
            AssertDone(Wait(Commands(rig).RunAsync("FlattenFloor", new Dictionary<string, object>())));
            Assert.AreEqual(-512, room.Sectors[2, 2].Floor.Max);
            rig.Workspace.Undo.Undo();
            room.Sectors[5, 5].Floor.XnZn = 0;
            Assert.AreEqual(before, Describe(room));
        });

    [TestMethod]
    public void HalvesAreDetached_AtTheCornerThatIsGiven()
        => Run(static rig =>
        {
            var selection = rig.Workspace.Get<ISelectionService>();
            Room room = SelectSectors(rig);

            selection.SelectSectors(new SectorSelection { Region = s_sectors, Arrow = ArrowType.CornerSE });
            rig.Provider.GetRequiredService<InteractiveCommandRunner>().Run(CommandHandler.GetCommand("DetachFloorHalves"));

            string byHand = Describe(room);

            rig.Workspace.Undo.Undo();
            selection.SelectSectors(new SectorSelection { Region = s_sectors });
            AssertDone(Execute(rig, "DetachFloorHalves", ("corner", "southEast")));
            Assert.AreEqual(byHand, Describe(room));
            Assert.AreNotEqual(DiagonalSplit.None, room.Sectors[2, 2].Floor.DiagonalSplit);
        });

    [TestMethod]
    public void RoomsAreMerged_WithTheAnswersThatAreGiven()
        => Run(static rig =>
        {
            Level level = rig.Workspace.Level;
            Room[] rooms = [AddRoom("First", new VectorInt3(10, 0, 10)), AddRoom("Second", new VectorInt3(12, 0, 12))];
            int count = level.ExistingRooms.Count();

            rig.Workspace.Get<ISelectionService>().SelectRooms(rooms);

            CommandOutcome refused = Execute(rig, "MergeRoomsHorizontally", ("overlap", false));

            Assert.AreEqual(CommandOutcomeKind.Unavailable, refused.Kind);
            StringAssert.Contains(refused.Reason, rooms[1].Name);
            Assert.AreEqual((count, false), (level.ExistingRooms.Count(), rig.Workspace.Undo.UndoPossible));

            AssertDone(Execute(rig, "MergeRoomsHorizontally", ("overlap", true)));
            Assert.AreEqual(count - 1, level.ExistingRooms.Count());
            rig.Workspace.Undo.Undo();
            Assert.AreEqual(count, level.ExistingRooms.Count());

            // Tomb Engine has no limit.
            level.Settings.GameVersion = TRVersion.Game.TR4;
            rooms[1].Position = new VectorInt3(60, 0, 10);
            rig.Workspace.Get<ISelectionService>().SelectRooms(rooms);
            refused = Execute(rig, "MergeRoomsHorizontally", ("overlap", true));
            Assert.AreEqual(CommandOutcomeKind.Unavailable, refused.Kind);
            StringAssert.Contains(refused.Reason, "engine allows");
            AssertDone(Execute(rig, "MergeRoomsHorizontally", ("oversize", true)));

            Room AddRoom(string name, VectorInt3 position)
            {
                var room = new Room(level, 6, 6, System.Numerics.Vector3.One, name) { Position = position };

                level.AssignRoomToFree(room);
                room.BuildGeometry();

                return room;
            }
        });

    [TestMethod]
    public void RoomsAreTurned_WithTheAnswerThatIsGiven()
        => Run(static rig =>
        {
            Room room = SelectSectors(rig);
            Room other = rig.Workspace.Level.ExistingRooms.Skip(1).First();

            other.Position = room.Position + new VectorInt3(0, room.GetHighestCorner(), 0);
            room.AddObject(rig.Workspace.Level, new PortalInstance(s_sectors, PortalDirection.Ceiling, other));

            int portals = room.Portals.Count();

            CommandOutcome refused = Execute(rig, "RotateRoomsClockwise", ("removePortals", false));

            Assert.AreEqual(CommandOutcomeKind.Unavailable, refused.Kind);
            StringAssert.Contains(refused.Reason, "portals");
            Assert.AreEqual((portals, false), (room.Portals.Count(), rig.Workspace.Undo.UndoPossible));

            AssertDone(Execute(rig, "RotateRoomsClockwise", ("removePortals", true)));
            Assert.IsFalse(rig.Workspace.Get<ISelectionService>().Rooms.Any(static turned => turned.Portals.Any()));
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
    public void ANewLevelHasTheEngineThatTheExtensionNames_AndNothingToUndo()
        => Run(static rig =>
        {
            rig.Workspace.Document.MarkSaved();

            foreach ((string name, TRVersion.Game engine) in new[] { ("TR2", TRVersion.Game.TR2), ("TombEngine", TRVersion.Game.TombEngine) })
            {
                Level before = rig.Workspace.Level;

                AssertDone(Execute(rig, "NewLevel", ("engine", name)));
                Assert.AreNotSame(before, rig.Workspace.Level);
                Assert.AreEqual((engine, 1), (rig.Workspace.Level.Settings.GameVersion, rig.Workspace.Level.ExistingRooms.Count));
                Assert.AreEqual((false, false), (rig.Workspace.Undo.UndoPossible, rig.Workspace.Document.HasUnsavedChanges));
            }

            // Without a value it is the one of the user, as in the menu.
            AssertDone(Execute(rig, "NewLevel"));
            Assert.AreEqual(rig.Workspace.Settings.Get(GeneralSettings.DefaultGameVersion), rig.Workspace.Level.Settings.GameVersion);
            Assert.AreEqual(CommandOutcomeKind.InvalidValues, Execute(rig, "NewLevel", ("engine", "TR9")).Kind);
        });

    [TestMethod]
    public void FilesAreSavedAndExported_WhereTheExtensionSays()
        => Run(static rig =>
        {
            string folder = Directory.CreateTempSubdirectory("commandfiles").FullName;
            string level = Path.Combine(folder, "level.prj2");
            string model = Path.Combine(folder, "room.obj");

            try
            {
                SelectSectors(rig);
                AssertDone(Execute(rig, "SaveLevelAs", ("path", level)));
                Assert.AreEqual((level, false), (rig.Workspace.Level.Settings.LevelFilePath, rig.Workspace.Document.HasUnsavedChanges));

                // The file is there when the run has ended.
                AssertDone(Execute(rig, "ExportRooms", ("path", model)));
                Assert.IsTrue(new FileInfo(model).Length > 0);

                CommandOutcome kept = Execute(rig, "ExportRooms", ("path", model), ("replace", false));

                Assert.AreEqual(CommandOutcomeKind.Unavailable, kept.Kind);
                StringAssert.Contains(kept.Reason, model);

                foreach (string id in new[] { "SaveLevelAs", "ExportRooms", "ImportRooms", "ImportPrj" })
                    Assert.AreEqual(CommandOutcomeKind.InvalidValues, Execute(rig, id, ("path", "level.prj2")).Kind, id);

                Assert.AreEqual(CommandOutcomeKind.InvalidValues, Execute(rig, "ExportRooms", ("path", model), ("preset", "Another")).Kind);

                foreach (string id in new[] { "ImportRooms", "ImportPrj" })
                    AssertNotPossible(Execute(rig, id, ("path", Path.Combine(folder, "gone"))));

                List<ImportedGeometry> models = rig.Workspace.Level.Settings.ImportedGeometries;
                int count = models.Count;

                AssertDone(Execute(rig, "ImportRooms", ("path", model)));
                Assert.AreEqual((count + 1, model), (models.Count, models[^1].Info.Path));
                rig.Workspace.Undo.Undo();
                Assert.AreEqual(count, rig.Workspace.Level.Settings.ImportedGeometries.Count);
            }
            finally
            {
                Directory.Delete(folder, true);
            }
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

    private static string Describe(Room room)
    {
        var text = new StringBuilder();

        foreach (Sector sector in room.Sectors)
        {
            text.Append(sector.Floor.DiagonalSplit).Append(sector.Ceiling.DiagonalSplit);

            foreach (SectorVerticalPart part in sector.GetVerticals())
            {
                for (SectorEdge edge = 0; edge < SectorEdge.Count; edge++)
                    text.Append(' ').Append(sector.GetHeight(part, edge));
            }

            text.AppendLine();
        }

        return text.ToString();
    }

    private static IProgramCommands Commands(SurfaceRig rig)
        => rig.Provider.GetRequiredService<IProgramCommands>();

    private static CommandOutcome Execute(SurfaceRig rig, string id, params (string Name, object Value)[] values)
    {
        return Wait(Commands(rig).RunAsync(id, values.Length == 0 ? null : values.ToDictionary(static value => value.Name, static value => value.Value)));
    }

    private static CommandOutcome Wait(Task<CommandOutcome> run)
    {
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
