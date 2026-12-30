using Microsoft.Extensions.DependencyInjection;
using System.Numerics;
using TombEditor.ExtensionHosting;
using TombEditor.Extensions;
using TombLib;
using TombLib.LevelData;
using static TombEditor.Tests.Controls.Panel3D.ExtensionToolStage;
using static TombEditor.Tests.Controls.Panel3D.ViewportStage;

namespace TombEditor.Tests.Controls.Panel3D;

/// <summary>
/// The shapes of the tools of extensions: the patches of sectors and the brushes on the floor, what the view shows of them, and what the tool gets.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class ViewportToolShapeTests
{
    [TestMethod]
    [Timeout(Patience)]
    public void APatch_IsShownUnderTheMouse_AndTheToolGetsEachOneThatItReaches()
    {
        List<SectorArea?> areas = [];

        WithTools([Tool("Stamp", stroke => ReadAsync(stroke, point => areas.Add(point.Area))) with { Shape = new SectorPatch(2, 3) }], view =>
        {
            view.Choose("Stamp");
            view.Move(1, 1, buttons: 0);
            Assert.AreEqual(Block(1, 1, 2, 3), view.Highlight);
            view.Move(2, 1, buttons: 0);
            Assert.AreEqual(Block(2, 1, 3, 3), view.Highlight, "Before the press a patch begins at every sector.");

            view.Press(2, 1);
            view.Move(3, 3);
            Assert.AreEqual(Block(2, 1, 3, 3), view.Highlight, "The mouse is still over the pressed patch.");
            view.Move(4, 3);
            Assert.AreEqual(Block(4, 1, 5, 3), view.Highlight);
            view.Move(1, 1);
            Assert.AreEqual(Block(0, 1, 1, 3), view.Highlight);
            view.Release(1, 1);
            Assert.AreEqual(SectorSelection.None, view.Highlight);
            view.WaitForWork();

            CollectionAssert.AreEqual(new SectorArea?[] { new(2, 1, 2, 3), new(4, 1, 2, 3), new(0, 1, 2, 3) }, areas);
            Assert.IsNull(view.Overlay);
        });
    }

    [TestMethod]
    [Timeout(Patience)]
    public void WhatReachesOutOfTheRoom_IsNoPartOfAPatch()
    {
        List<SectorArea?> areas = [];

        WithTools([Tool("Stamp", stroke => ReadAsync(stroke, point => areas.Add(point.Area))) with { Shape = new SectorPatch(4, 4) }], view =>
        {
            int last = view.Room.NumXSectors - 2;

            view.Choose("Stamp");
            view.Press(last, 2);
            view.Move(1, 1);
            view.Release(1, 1);
            view.WaitForWork();

            Assert.AreEqual(new SectorArea(last, 2, 2, 4), areas[0]);
            Assert.IsTrue(areas[1] is { X: 0 or 1, Z: 0, Length: 2 }, areas[1]?.ToString());
        });
    }

    [TestMethod]
    [Timeout(Patience)]
    [DataRow(false)]
    [DataRow(true)]
    public void ABrush_LiesFreelyOnTheFloor(bool isSquare)
    {
        List<Vector3> places = [];
        LevelTool tool = Tool("Scatter", stroke => ReadAsync(stroke, point => places.Add(point.Position))) with { Shape = new FloorBrush(700.0f) { IsSquare = isSquare } };

        WithTools([tool], view =>
        {
            view.Choose("Scatter");

            foreach (EditorMode mode in new[] { EditorMode.Geometry, EditorMode.FaceEdit, EditorMode.ObjectPlacement })
            {
                places.Clear();
                view.Workspace.Modes.SwitchMode(mode);
                view.Choose("Scatter");
                view.Move(2, 2, buttons: 0);
                AssertBrushAt(2, 2);
                view.Press(2, 2);
                view.Move(3, 2);
                AssertBrushAt(3, 2);
                view.Release(3, 2);
                view.WaitForWork();

                Assert.AreEqual(2, places.Count, mode.ToString());
                Assert.IsTrue(Math.Abs(places[1].X - places[0].X - Level.SectorSizeUnit) < 200.0f && places[1].X % Level.SectorSizeUnit > 50.0f, "It snaps to nothing.");
                Assert.AreEqual(places[1], new Vector3(view.Overlay!.Value.Center.X, places[1].Y, view.Overlay.Value.Center.Z));
            }

            view.Workspace.Modes.SelectTool(new EditorTool { Tool = EditorToolType.Selection });
            Assert.IsNull(view.Overlay, "It goes with the tool.");

            void AssertBrushAt(int x, int z)
            {
                var (shape, center, _, rotation) = view.Overlay!.Value;

                Assert.AreEqual((isSquare ? 2 : 1, 700.0f, -1.0f), (shape, center.W, rotation));
                Assert.AreEqual((x, z), ((int)((center.X - view.Room.WorldPos.X) / Level.SectorSizeUnit), (int)((center.Z - view.Room.WorldPos.Z) / Level.SectorSizeUnit)));
                Assert.AreEqual(SectorSelection.None, view.Highlight);
            }
        });
    }

    [TestMethod]
    [Timeout(Patience)]
    public void AnotherShape_IsForTheNextStroke()
    {
        List<ToolShape?> shapes = [];
        using var gate = new ManualResetEventSlim();

        LevelTool tool = Tool("Stamp", stroke =>
        {
            gate.Wait();
            shapes.Add(stroke.Shape);

            return Task.CompletedTask;
        }) with { Shape = new SectorPatch(2, 2) };

        WithTools([tool], view =>
        {
            view.Choose("Stamp");
            view.Press(1, 1);
            view.Tools.SetShape("Stamp", new SectorPatch(3, 3));
            view.Move(3, 3);
            Assert.AreEqual(Block(3, 3, 4, 4), view.Highlight);
            view.Release(3, 3);
            view.Move(2, 2, buttons: 0);
            Assert.AreEqual(Block(2, 2, 4, 4), view.Highlight);

            view.Tools.SetShape("Stamp", new FloorBrush(300.0f));
            view.Move(3, 2, buttons: 0);
            Assert.AreEqual(SectorSelection.None, view.Highlight);
            Assert.AreEqual(300.0f, view.Overlay!.Value.Center.W);
            view.Press(3, 2);
            view.Tools.SetShape("Stamp", new FloorBrush(600.0f));
            Assert.AreEqual(300.0f, view.Overlay!.Value.Center.W);
            view.Release(3, 2);
            Assert.AreEqual(600.0f, view.Overlay!.Value.Center.W);
            gate.Set();
            view.WaitForWork();

            CollectionAssert.AreEqual(new ToolShape[] { new SectorPatch(2, 2), new FloorBrush(300.0f) }, shapes);
        });
    }

    [TestMethod]
    [Timeout(Patience)]
    public void AToolThatLosesItsShape_WorksAtOnePlaceAgain()
    {
        List<ToolPoint> points = [];

        WithTools([Tool("Stamp", stroke => ReadAsync(stroke, points.Add)) with { Shape = new FloorBrush(300.0f) }], view =>
        {
            view.Choose("Stamp");
            view.Move(2, 2, buttons: 0);
            Assert.IsNotNull(view.Overlay);
            view.Tools.SetShape("Stamp", null);
            view.Move(3, 2, buttons: 0);
            Assert.IsNull(view.Overlay);

            // The highlight is the one of the stroke, which keeps its shape.
            view.Tools.SetShape("Stamp", new SectorPatch(2, 2));
            view.Press(1, 1);
            view.Tools.SetShape("Stamp", null);
            Assert.AreEqual(Block(1, 1, 2, 2), view.Highlight);
            view.Release(1, 1);
            view.Move(2, 1, buttons: 0);
            Assert.AreEqual(SectorSelection.None, view.Highlight);

            // A press without a move before it.
            view.Tools.SetShape("Stamp", new SectorPatch(2, 2));
            view.Move(4, 4, buttons: 0);
            Assert.AreEqual(Block(4, 4, 5, 5), view.Highlight);
            view.Tools.SetShape("Stamp", null);
            view.Press(4, 4);
            Assert.AreEqual(SectorSelection.None, view.Highlight);
            view.Release(4, 4);
            view.WaitForWork();
            CollectionAssert.AreEqual(new SectorArea?[] { new SectorArea(1, 1, 2, 2), null }, points.Select(static point => point.Area).ToArray());
        });
    }

    [TestMethod]
    [Timeout(Patience)]
    public void ACancelledStroke_TakesItsHighlightAway()
    {
        WithTools([Tool("Stamp", static stroke => Task.Delay(Timeout.Infinite, stroke.CancellationToken)) with { Shape = new SectorPatch(2, 2) }], view =>
        {
            view.Choose("Stamp");
            view.Press(1, 1);
            Assert.AreEqual(Block(1, 1, 2, 2), view.Highlight);
            Send(view.Panel, KillFocus, 0, 0);
            Assert.AreEqual(SectorSelection.None, view.Highlight);
            view.WaitForWork();
        });
    }

    [TestMethod]
    public void AShapeThatATool_CannotHave_IsRefused()
    {
        using var rig = new ExtensionHosting.LevelEditRig();
        ILevelTools tools = rig.Services.GetRequiredService<LevelTools>().For("Test", "Test");
        LevelTool tool = Tool("Stamp", static _ => Task.CompletedTask);

        foreach (ToolShape shape in new ToolShape[] { new SectorPatch(0, 1), new SectorPatch(1, 1000), new FloorBrush(0.0f), new FloorBrush(float.NaN), new FloorBrush(float.PositiveInfinity) })
            Assert.ThrowsException<ArgumentException>(() => tools.CreateCommand(tool with { Shape = shape }), shape.ToString());

        Assert.ThrowsException<ArgumentException>(() => tools.CreateCommand(tool with { Shape = new SectorPatch(2, 2), AllRooms = true }));
        Assert.ThrowsException<ArgumentException>(() => tools.CreateCommand(tool with { Shape = new FloorBrush(100.0f), Targets = ToolTargets.Objects }));
        Assert.ThrowsException<ArgumentException>(() => tools.SetShape("Stamp", new SectorPatch(2, 2)), "There is no tool yet.");

        tools.CreateCommand(tool);
        tools.SetShape("Stamp", new SectorPatch(2, 2));
        Assert.ThrowsException<ArgumentException>(() => tools.SetShape("Stamp", new SectorPatch(0, 2)));
    }

    private static async Task ReadAsync(ToolStroke stroke, Action<ToolPoint> add)
    {
        await foreach (ToolPoint point in stroke.ReadAllAsync())
            add(point);
    }

    private static SectorSelection Block(int x0, int z0, int x1, int z1)
        => new() { Start = new VectorInt2(x0, z0), End = new VectorInt2(x1, z1) };
}
