using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.Commands;
using System.Diagnostics;
using System.IO;
using System.Numerics;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using TombEditor.ExtensionHosting;
using TombEditor.Extensions;
using TombEditor.Features.Panel3D.ToolPalette;
using TombEditor.Rooms;
using TombEditor.Tests.Infrastructure;
using TombEditor.Tests.Surfaces;
using TombLib;
using TombLib.Extensions;
using TombLib.Extensions.Hosting;
using TombLib.LevelData;
using TombLib.LevelData.IO;
using TombLib.LevelData.SectorStructs;
using static TombEditor.Tests.Controls.Panel3D.ViewportStage;
using LevelPanel = TombEditor.Controls.Panel3D.Panel3D;

namespace TombEditor.Tests.Controls.Panel3D;

/// <summary>
/// The tools of extensions in the 3D view: what they learn of a stroke, and that their work holds up nothing, is one undo step, and leaves nothing behind when the stroke is cancelled.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class ViewportExtensionToolTests
{
    private const int Patience = 60000;

    [TestMethod]
    [Timeout(Patience)]
    public void ATool_GetsWhatWasPressedAndEachMoveUntilTheRelease()
    {
        List<ToolPoint> points = [];

        WithTool(async stroke =>
        {
            Assert.IsFalse(Thread.CurrentThread.GetApartmentState() == ApartmentState.STA, "The tool works away from the UI thread.");

            await foreach (ToolPoint point in stroke.ReadAllAsync())
                points.Add(point);

            points.Add(stroke.Press);
        }, view =>
        {
            SectorSelection before = view.Workspace.Selection.Sectors;

            view.Press(2, 2);
            Assert.IsTrue(view.Panel.IsGestureRunning);
            view.Move(3, 2);
            view.Move(3, 2);
            view.Move(3, 4);
            view.Release(3, 4);
            Assert.IsFalse(view.Panel.IsGestureRunning);
            view.Move(5, 5, buttons: 0);
            view.WaitForWork();

            CollectionAssert.AreEqual(new[] { (2, 2), (3, 2), (3, 4), (2, 2) }, points.Select(static point => (point.SectorX, point.SectorZ)).ToArray());

            foreach (ToolPoint point in points)
            {
                Assert.AreEqual((view.IdOf(view.Room), ToolSurface.Floor, null), (point.Room, point.Surface, point.Object));
                Assert.AreEqual(point.Position, point.PositionInRoom + view.Room.WorldPos);
                Assert.AreEqual((point.SectorX, point.SectorZ), ((int)(point.PositionInRoom.X / Level.SectorSizeUnit), (int)(point.PositionInRoom.Z / Level.SectorSizeUnit)));

                SectorSurface floor = view.Room.Sectors[point.SectorX, point.SectorZ].Floor;

                Assert.IsTrue(point.PositionInRoom.Y >= floor.Min - 1 && point.PositionInRoom.Y <= floor.Max + 1);
            }

            Assert.AreEqual(before, view.Workspace.Selection.Sectors, "The tool selects nothing by itself.");
            Assert.IsFalse(view.Workspace.Undo.UndoPossible);
        });
    }

    [TestMethod]
    [Timeout(Patience)]
    public void ASlowTool_HoldsUpNothing_AndChoosesWhichMovesItGets()
    {
        List<int> all = [];
        List<int> latest = [];
        using var gate = new ManualResetEventSlim();

        LevelTool painter = Tool("Paint", async stroke =>
        {
            gate.Wait();

            await foreach (ToolPoint point in stroke.ReadAllAsync())
                all.Add(point.SectorX);
        });

        LevelTool tape = Tool("Measure", async stroke =>
        {
            gate.Wait();

            await foreach (ToolPoint point in stroke.ReadLatestAsync())
                latest.Add(point.SectorX);
        });

        WithTools([painter, tape], view =>
        {
            var watch = Stopwatch.StartNew();

            foreach (LevelTool tool in new[] { painter, tape })
            {
                view.Choose(tool);
                view.Press(1, 1);

                for (int x = 2; x < 8; x++)
                    view.Move(x, 1);

                view.Release(7, 1);
            }

            Assert.IsTrue(watch.ElapsedMilliseconds < Patience / 4);
            gate.Set();
            view.WaitForWork();

            CollectionAssert.AreEqual(new[] { 1, 2, 3, 4, 5, 6, 7 }, all);
            CollectionAssert.AreEqual(new[] { 7 }, latest);
        });
    }

    [TestMethod]
    [Timeout(Patience)]
    public void TheChangesOfAStroke_AreOneStepAndTheSameAsByHand()
    {
        WithTool(null, view =>
        {
            view.Work = async stroke =>
            {
                await foreach (ToolPoint point in stroke.ReadAllAsync())
                    Assert.AreEqual(LevelEditOutcomeKind.Applied, (await view.AddMemoAsync(point.PositionInRoom)).Kind);
            };

            string before = view.Save();

            view.Press(2, 2);
            view.WaitUntil(() => view.Room.Objects.Count == 1, "The tool changes the level while the button is held.");
            view.Workspace.Undo.Undo();
            Assert.AreEqual(1, view.Room.Objects.Count, "Nothing is undone in the middle of the stroke.");
            view.Move(3, 3);
            view.Release(3, 3);
            view.WaitForWork();

            string after = view.Save();

            Assert.AreEqual(2, view.Room.Objects.Count);
            Assert.AreEqual("Paint", view.Workspace.Undo.Bridge.NextUndoDescription);
            view.Workspace.Undo.Undo();
            Assert.AreEqual(before, view.Save());
            Assert.IsFalse(view.Workspace.Undo.UndoPossible);
            view.Workspace.Undo.Redo();
            Assert.AreEqual(after, view.Save());

            Vector3[] places = [.. view.Room.Objects.Select(static instance => instance.Position)];

            view.Workspace.Undo.Undo();

            foreach (Vector3 place in places)
                Assert.AreEqual(LevelEditOutcomeKind.Applied, view.AddMemoAsync(place).Result.Kind);

            Assert.AreEqual(after, view.Save(), "The same edits without a tool.");
        });
    }

    [TestMethod]
    [Timeout(Patience)]
    [DataRow("Escape")]
    [DataRow("Focus")]
    [DataRow("Escape after the release")]
    public void ACancelledStroke_LeavesNothingBehind(string way)
    {
        WithTool(null, view =>
        {
            Exception? end = null;
            Task<LevelEditOutcome>? late = null;
            using var gate = new ManualResetEventSlim();

            view.Work = async stroke =>
            {
                await view.AddMemoAsync(stroke.Press.PositionInRoom);

                try
                {
                    await foreach (ToolPoint point in stroke.ReadAllAsync())
                        await view.AddMemoAsync(point.PositionInRoom);

                    await Task.Delay(Timeout.Infinite, stroke.CancellationToken);
                }
                catch (OperationCanceledException exception)
                {
                    end = exception;

                    // A tool that does not hear of the cancel.
                    late = view.AddMemoAsync(stroke.Press.PositionInRoom);
                    gate.Wait();
                }
            };

            view.Workspace.Get<RoomNames>().Rename(view.Room, "One");
            view.Workspace.Get<RoomNames>().Rename(view.Room, "Two");
            view.Workspace.Undo.Undo();

            // As the next frame does, because the list of the rooms has changed.
            view.Panel.CollectVisibleRooms();

            string before = view.Save();

            view.Press(2, 2);
            view.Move(3, 3);
            view.WaitUntil(() => view.Room.Objects.Count == 3, "The changes of the press, of its point and of the move.");

            if (way == "Escape after the release")
                view.Release(3, 3);

            if (way == "Focus")
                Send(view.Panel, KillFocus, 0, 0);
            else
                view.Rig.Host.RunAsync(new CommandRunRequest("CancelAnyAction")).GetAwaiter().GetResult();

            Assert.AreEqual(before, view.Save(), "It is taken back at once, whatever the tool does.");
            view.WaitUntil(() => late is not null, "The tool hears of it.");
            Assert.IsTrue(late!.IsCanceled);
            Assert.IsInstanceOfType(end, typeof(OperationCanceledException));

            // The next stroke does not wait for the tool.
            int others = 0;
            view.Work = _ => Task.FromResult(others++);
            view.Release(3, 3);
            view.Press(4, 4);
            view.Release(4, 4);
            view.WaitUntil(() => others == 1, "The next stroke.");
            gate.Set();
            view.WaitForWork();

            Assert.AreEqual(before, view.Save());
            Assert.IsTrue(view.Workspace.Undo.RedoPossible, "What could be redone still can.");
            view.Workspace.Undo.Redo();
            Assert.AreEqual("Two", view.Room.Name);
            Assert.AreEqual(0, view.Errors.Count);
        });
    }

    [TestMethod]
    [Timeout(Patience)]
    public void AToolThatFails_LeavesNothingBehind_AndTheUserIsTold()
    {
        WithTool(null, view =>
        {
            string before = view.Save();

            view.Work = async stroke =>
            {
                await view.AddMemoAsync(stroke.Press.PositionInRoom);
                throw new InvalidOperationException("It broke.");
            };

            view.Press(2, 2);
            view.WaitUntil(() => view.Errors.Count == 1, "The failure while the button is held.");
            Assert.AreEqual("Test: Paint failed: It broke.", view.Errors.Single());
            Assert.AreEqual(before, view.Save());
            view.Move(3, 3);
            view.Release(3, 3);

            view.Work = async stroke =>
            {
                await view.AddMemoAsync(stroke.Press.PositionInRoom);
                throw new OperationCanceledException();
            };

            view.Press(2, 2);
            view.Release(2, 2);
            view.WaitForWork();
            Assert.AreEqual(before, view.Save(), "The tool gave up by itself.");
            Assert.AreEqual(1, view.Errors.Count);

            view.Work = stroke => view.AddMemoAsync(stroke.Press.PositionInRoom);
            view.Press(2, 2);
            view.Release(2, 2);
            view.WaitForWork();
            Assert.AreEqual(1, view.Room.Objects.Count, "The tool works on.");
            Assert.IsTrue(view.Workspace.Undo.UndoPossible);
        });
    }

    // The window of a build is over the main window while the build reads the level.
    [TestMethod]
    [Timeout(Patience)]
    public void WhileALevelIsBuilt_AStrokeThatIsLeftChangesNothing_AndItsFailureTakesNothingBack()
    {
        WithTool(null, view =>
        {
            LevelEditOutcome? refused = null;
            using var gate = new ManualResetEventSlim();

            view.Work = async stroke =>
            {
                await view.AddMemoAsync(stroke.Press.PositionInRoom);
                gate.Wait();
                refused = await view.AddMemoAsync(stroke.Press.PositionInRoom);
                throw new InvalidOperationException("It broke.");
            };

            view.Press(2, 2);
            view.Release(2, 2);
            view.WaitUntil(() => view.Room.Objects.Count == 1, "The first change.");
            view.User.IsWindowOpen = true;

            string during = view.Save();

            gate.Set();
            view.WaitForWork();

            Assert.AreEqual("Close the window that is open over the main window first.", refused?.Reason);
            Assert.AreEqual(during, view.Save());
            Assert.AreEqual("Test: Paint failed: It broke. What it has changed is a step that can be undone.", view.Errors.Single());
            Assert.AreEqual("Paint", view.Workspace.Undo.Bridge.NextUndoDescription);
        });
    }

    [TestMethod]
    [Timeout(Patience)]
    public void AfterTheRelease_TheCameraMayMoveButNothingElseBeDragged()
    {
        WithTool(null, view =>
        {
            List<string?> reasons = [];
            using var gate = new ManualResetEventSlim();

            view.Work = async stroke =>
            {
                gate.Wait();
                view.User.IsDragging = true;
                reasons.Add((await view.AddMemoAsync(stroke.Press.PositionInRoom)).Reason);
                view.User.IsDraggingWithLeftButton = true;
                reasons.Add((await view.AddMemoAsync(stroke.Press.PositionInRoom)).Reason);
            };

            view.Press(2, 2);
            view.Release(2, 2);
            gate.Set();
            view.WaitForWork();

            CollectionAssert.AreEqual(new[] { null, "Something is being dragged right now." }, reasons);
        });
    }

    [TestMethod]
    [Timeout(Patience)]
    public void WorkOfTheUserMeanwhile_EndsTheStepOfTheStroke()
    {
        WithTool(null, view =>
        {
            LevelEditOutcome? refused = null;
            string? name = null;
            using var gate = new ManualResetEventSlim();

            view.Work = async stroke =>
            {
                name = view.Room.Name;
                await view.AddMemoAsync(stroke.Press.PositionInRoom);
                gate.Wait();
                refused = await view.AddMemoAsync(stroke.Press.PositionInRoom);
            };

            view.Press(2, 2);
            view.Release(2, 2);
            view.WaitUntil(() => view.Room.Objects.Count == 1, "The first change.");
            view.Workspace.Get<RoomNames>().Rename(view.Room, "By hand");
            gate.Set();
            view.WaitForWork();

            Assert.AreEqual("Something else has changed the level since the stroke began.", refused?.Reason);
            view.Workspace.Undo.Undo();
            Assert.AreEqual((name, 1), (view.Room.Name, view.Room.Objects.Count));
            view.Workspace.Undo.Undo();
            Assert.AreEqual(0, view.Room.Objects.Count);
        });
    }

    [TestMethod]
    [Timeout(Patience)]
    public void AnotherLevel_EndsTheStroke()
    {
        WithTool(null, view =>
        {
            Task<LevelEditOutcome>? late = null;

            view.Work = async stroke =>
            {
                await view.AddMemoAsync(stroke.Press.PositionInRoom);

                try
                {
                    await foreach (ToolPoint _ in stroke.ReadAllAsync())
                    { }
                }
                catch (OperationCanceledException)
                {
                    late = view.AddMemoAsync(stroke.Press.PositionInRoom);
                    throw;
                }
            };

            Room old = view.Room;

            view.Press(2, 2);
            view.WaitUntil(() => old.Objects.Count == 1, "The first change.");
            view.Workspace.Open(Level.CreateSimpleLevel(TRVersion.Game.TombEngine));

            string opened = view.Save();

            view.WaitUntil(() => late is not null, "The tool hears of it.");
            Assert.IsTrue(late!.IsCanceled);
            view.Release(3, 3);
            view.WaitForWork();

            Assert.AreEqual(1, old.Objects.Count);
            Assert.AreEqual(opened, view.Save());
            Assert.IsFalse(view.Workspace.Undo.UndoPossible);
            Assert.IsFalse(view.Workspace.Document.HasUnsavedChanges);
            Assert.AreEqual(0, view.Errors.Count);
            Assert.IsNotNull(view.Workspace.Modes.Tool.ExtensionTool, "The tool stays.");
        });
    }

    [TestMethod]
    [Timeout(Patience)]
    [DataRow(true)]
    [DataRow(false)]
    public void AnotherToolOrMode_EndsTheStrokeLikeARelease(bool isTool)
    {
        WithTool(null, view =>
        {
            view.Work = async stroke =>
            {
                await foreach (ToolPoint point in stroke.ReadAllAsync())
                    await view.AddMemoAsync(point.PositionInRoom);
            };

            view.Press(2, 2);

            if (isTool)
                view.Workspace.Modes.SelectTool(new EditorTool { Tool = EditorToolType.Selection });
            else
                view.Workspace.Modes.SwitchMode(EditorMode.Lighting);

            Assert.IsNull(view.Workspace.Modes.Tool.ExtensionTool);
            Assert.IsFalse(view.Panel.IsGestureRunning);
            view.Move(3, 3);
            view.Release(3, 3);
            view.WaitForWork();

            Assert.AreEqual(1, view.Room.Objects.Count);
            view.Workspace.Undo.Undo();
            Assert.IsFalse(view.Workspace.Undo.UndoPossible);
        });
    }

    [TestMethod]
    [Timeout(Patience)]
    public void TheToolsOfTwoExtensions_WorkOneAfterTheOther_EachWithItsStep()
    {
        TestView? view = null;
        using var gate = new ManualResetEventSlim();

        LevelTool first = Tool("Scatter", async stroke =>
        {
            gate.Wait();
            await view!.AddMemoAsync(stroke.Press.PositionInRoom);
        });

        LevelTool second = Tool("Stamp", stroke => view!.AddMemoAsync(stroke.Press.PositionInRoom));

        WithTools([first, second], shown =>
        {
            view = shown;
            view.Choose(first);
            view.Press(2, 2);
            view.Release(2, 2);
            view.Choose(second);
            view.Press(3, 3);
            view.Release(3, 3);

            gate.Set();
            view.WaitForWork();

            CollectionAssert.AreEqual(new[] { "Stamp", "Scatter" }, view.Workspace.Undo.Bridge.History.UndoDescriptions.ToArray());
        });
    }

    [TestMethod]
    [Timeout(Patience)]
    public void WhatAToolWorksOn_IsAllThatItGets()
    {
        List<ToolPoint> points = [];

        LevelTool[] tools = [.. new[] { ToolTargets.Sectors, ToolTargets.Objects, ToolTargets.Sectors | ToolTargets.Objects }.Select(targets => Tool("Tool" + (int)targets, async stroke =>
        {
            await foreach (ToolPoint point in stroke.ReadAllAsync())
                points.Add(point);
        }) with { Targets = targets })];

        WithTools(tools, view =>
        {
            var sink = new SinkInstance { Position = new Vector3(2.4f, 0.25f, 2.4f) * Level.SectorSizeUnit };
            view.Room.AddObject(view.Workspace.Level, sink);

            Assert.AreEqual("2,2 Floor; 3,3 Floor", Draw(tools[0]));
            Assert.AreEqual("sink", Draw(tools[1]));
            Assert.AreEqual("sink; 3,3 Floor", Draw(tools[2]));
            Assert.IsNull(view.Workspace.Selection.Object, "The tool selects nothing by itself.");

            string Draw(LevelTool tool)
            {
                points.Clear();
                view.Choose(tool);
                view.Press(2, 2);
                view.Move(3, 3);
                view.Release(3, 3);
                view.WaitForWork();

                return string.Join("; ", points.Select(point => point.Object is { } id ? id == view.IdOf(sink) ? "sink" : "?" : $"{point.SectorX},{point.SectorZ} {point.Surface}"));
            }
        });
    }

    [TestMethod]
    [Timeout(Patience)]
    public void ATool_IsChosenAndLeftLikeTheOnesOfTheEditor()
    {
        LevelTool tool = Tool("Paint", static _ => Task.CompletedTask);

        WithTools([tool, Tool("Other", static _ => Task.CompletedTask)], view =>
        {
            var palette = new ToolboxView();
            TestPanels.Of(view.Workspace).Attach(palette);

            ToggleButton button = ((Panel)palette.FindName("toolPanel")).Children.OfType<ToggleButton>().SkipLast(1).Last();
            var viewModel = (ToolboxViewModel)palette.DataContext;

            StringAssert.Contains(button.ToolTip?.ToString(), "Paint");

            view.Workspace.Modes.SelectTool(new EditorTool { Tool = EditorToolType.Brush });
            SurfaceRig.Pump();
            Assert.IsFalse(button.IsChecked);

            view.Choose(tool);
            SurfaceRig.Pump();
            Assert.IsTrue(button.IsChecked);
            Assert.IsFalse(viewModel.IsSelectionChecked || viewModel.IsBrushChecked);

            viewModel.SwitchToolCommand.Execute("Selection");
            SurfaceRig.Pump();
            Assert.IsFalse(button.IsChecked);
            Assert.IsTrue(viewModel.IsSelectionChecked);

            view.Choose(tool);
            view.Workspace.Modes.SwitchMode(EditorMode.FaceEdit);
            Assert.IsNull(view.Workspace.Modes.Tool.ExtensionTool);
            view.Choose(tool);
            viewModel.ToggleUVFixerCommand.Execute(null);
            Assert.IsNotNull(view.Workspace.Modes.Tool.ExtensionTool, "The fixer is no tool.");

            view.Workspace.Modes.SwitchMode(EditorMode.Map2D);
            Assert.AreEqual(CommandRunOutcome.Unavailable, view.Rig.Host.RunAsync(new CommandRunRequest("extension.Test.Paint")).GetAwaiter().GetResult().Outcome);
            palette.Cleanup();
        });
    }

    [TestMethod]
    public void AToolThatWorksOnNothing_IsRefused()
    {
        using var rig = new ExtensionHosting.LevelEditRig();
        ILevelTools tools = rig.Services.GetRequiredService<LevelTools>().For("Test");

        Assert.ThrowsException<ArgumentException>(() => tools.CreateCommand(Tool("Paint", static _ => Task.CompletedTask) with { Targets = ToolTargets.None }));
    }

    private static LevelTool Tool(string name, Func<ToolStroke, Task> work)
        => new(name, name, work);

    private static void WithTool(Func<ToolStroke, Task>? work, Action<TestView> test)
    {
        TestView? view = null;
        LevelTool tool = Tool("Paint", stroke => (work ?? view!.Work)(stroke));

        WithTools([tool], shown =>
        {
            view = shown;
            view.Choose(tool);
            test(view);
        });
    }

    private static void WithTools(LevelTool[] tools, Action<TestView> test)
    {
        var user = new ExtensionHosting.LevelEditRig.BusyUser();
        var messages = new Messages();

        ViewportStage.WithView(services => services
            .AddSingleton<IUserActivity>(user)
            .AddSingleton<IExtensionMessages>(messages)
            .AddSingleton(provider => new ExtensionCommands([CreateExtension(provider.GetRequiredService<LevelTools>().For("Test"), tools)])), (rig, panel, _) =>
        {
            rig.Workspace.Document.MarkSaved();
            rig.Workspace.Undo.ClearAll();
            test(new TestView(rig, panel, user, messages.Errors));
        });
    }

    private static RunningExtension CreateExtension(ILevelTools factory, LevelTool[] tools)
        => new(new("Test", "Test", "1.0", "Someone", string.Empty, "Test.dll"), AppContext.BaseDirectory, [.. tools.Select(factory.CreateCommand)], []);

    private sealed class Messages : IExtensionMessages
    {
        public List<string> Errors { get; } = [];

        public void Show(string text, MessageKind kind = MessageKind.Information)
            => Errors.Add(text);
    }

    private sealed class TestView(SurfaceRig rig, LevelPanel panel, ExtensionHosting.LevelEditRig.BusyUser user, List<string> errors)
    {
        private readonly ToolStrokes _strokes = rig.Provider.GetRequiredService<ToolStrokes>();

        public SurfaceRig Rig => rig;

        public Workspace Workspace => rig.Workspace;

        public LevelPanel Panel => panel;

        public Room Room => rig.Workspace.Room;

        public ExtensionHosting.LevelEditRig.BusyUser User => user;

        public List<string> Errors => errors;

        public Func<ToolStroke, Task> Work { get; set; } = static _ => Task.CompletedTask;

        public void Choose(LevelTool tool)
            => Assert.AreEqual(CommandRunOutcome.Completed, rig.Host.RunAsync(new CommandRunRequest("extension.Test." + tool.Name)).GetAwaiter().GetResult().Outcome);

        public void Press(int x, int z)
            => Send(panel, LeftDown, 1, At(panel, Room, x, z));

        public void Move(int x, int z, nint buttons = 1)
            => Send(panel, MouseMove, buttons, At(panel, Room, x, z));

        public void Release(int x, int z)
            => Send(panel, LeftUp, 0, At(panel, Room, x, z));

        public RoomId IdOf(Room room)
            => rig.Provider.GetRequiredService<LevelIds>().GetId(room);

        public ObjectId IdOf(ObjectInstance instance)
            => rig.Provider.GetRequiredService<LevelIds>().GetId(instance);

        public Task<LevelEditOutcome> AddMemoAsync(Vector3 place)
            => rig.Provider.GetRequiredService<ILevelEdits>().ApplyAsync(new LevelEdit("Add", [new AddObject(LevelObjectKind.Memo, IdOf(Room), place + Room.WorldPos)]));

        public string Save()
        {
            using var stream = new MemoryStream();

            Prj2Writer.SaveToPrj2(stream, Workspace.Level);

            return Convert.ToHexString(stream.ToArray());
        }

        public void WaitForWork()
            => WaitUntil(() => !_strokes.IsWorking, "The end of the work.");

        public void WaitUntil(Func<bool> isDone, string what)
        {
            var watch = Stopwatch.StartNew();

            while (!isDone())
            {
                Assert.IsTrue(watch.ElapsedMilliseconds < Patience / 4, what + " " + string.Join(" ", errors));
                SurfaceRig.Pump();
            }
        }
    }
}
