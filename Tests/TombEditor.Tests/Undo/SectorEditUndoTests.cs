using TombEditor.Commands;
using TombEditor.Tests.RoomStructureUndo;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorStructs;
using TombLib.Rendering;
using TombLib.Utils;

namespace TombEditor.Tests.Undo;

/// <summary>A command of the sectors that changes nothing leaves no undo step, keeps the steps to redo, marks nothing and announces nothing; one that changes them holds the rooms that it changed.</summary>
[TestClass]
[DoNotParallelize]
public sealed class SectorEditUndoTests
{
    private static readonly SectorRect s_area = new(3, 3, 5, 5);

    [TestMethod]
    [DataRow("realign")]
    [DataRow("quads")]
    [DataRow("smooth")]
    [DataRow("average")]
    [DataRow("flatten")]
    [DataRow("kind")]
    [DataRow("raise")]
    public void AnEditThatChangesNothing_IsNoStep(string edit)
    {
        using var scenario = new RoomStructureScenario();
        Editor editor = scenario.Editor;
        var services = editor.Service<UserSectorServices>();
        const int Hall = 0;

        // A step that can be redone, on a flat room.
        editor.UndoManager.PushGeometryChanged(scenario.Room0);
        scenario.Room0.Sectors[8, 8].Floor.SetHeight(SectorEdge.XnZn, 512);
        editor.UndoManager.Undo();
        Assert.IsTrue(editor.UndoManager.RedoPossible);

        string before = scenario.Fingerprint;
        var events = new List<string>();

        editor.HasUnsavedChanges = false;
        editor.EditorEventRaised += raised => events.Add(raised.GetType().Name);

        switch (edit)
        {
            case "realign": _ = services.Realign(new SurfaceStepArguments(Hall, s_area, SectorLayer.Floor)); break;
            case "quads": _ = services.ConvertToQuads(new SurfaceStepArguments(Hall, s_area, SectorLayer.Floor)); break;
            case "smooth": _ = services.Smooth(new SurfaceStepArguments(Hall, s_area, SectorLayer.Floor)); break;
            case "average": _ = services.Average(new SurfaceStepArguments(Hall, s_area, SectorLayer.Floor)); break;
            case "flatten": _ = services.Flatten(new FlattenArguments(Hall, SectorLayer.Floor, s_area)); break;
            case "kind": _ = services.SetKind(new SetSectorKindArguments(Hall, s_area, SectorKind.Floor)); break;
            default: services.EditGeometry(scenario.Room0, new SectorRegion(new RectangleInt2(3, 3, 5, 5)), ArrowType.EntireFace, SectorVerticalPart.QA, 0, false); break;
        }

        Assert.AreEqual(before, scenario.Fingerprint);
        Assert.IsFalse(editor.UndoManager.UndoPossible);
        Assert.IsTrue(editor.UndoManager.RedoPossible);
        Assert.IsFalse(editor.HasUnsavedChanges);
        CollectionAssert.DoesNotContain(events, nameof(Editor.RoomGeometryChangedEvent));
    }

    [TestMethod]
    public void AStepHoldsOnlyTheRoomsThatChanged()
    {
        using var scenario = new RoomStructureScenario();
        EditorUndoManager undo = scenario.Editor.UndoManager;

        CollectionAssert.AreEqual(new[] { scenario.Room1 }, undo.RecordGeometry([scenario.Room0, scenario.Room1, scenario.Room2], () => scenario.Room1.Sectors[4, 4].Floor.SetHeight(SectorEdge.XnZn, 512)).ToArray());
        Assert.AreSame(scenario.Room1, undo.Bridge.NewestUndoStep!.Cast<EditorUndoRedoInstance>().Single().Room);

        undo.Undo();

        Assert.AreEqual(0, scenario.Room1.Sectors[4, 4].Floor.XnZn);
        Assert.IsFalse(undo.UndoPossible);
    }

    [TestMethod]
    public void WhatAnEditChangedBeforeItFailed_IsAStep()
    {
        using var scenario = new RoomStructureScenario();
        EditorUndoManager undo = scenario.Editor.UndoManager;

        Assert.ThrowsException<InvalidOperationException>(() => undo.RecordGeometry([scenario.Room1], () =>
        {
            scenario.Room1.Sectors[4, 4].Floor.SetHeight(SectorEdge.XnZn, 512);
            throw new InvalidOperationException();
        }));

        undo.Undo();

        Assert.AreEqual(0, scenario.Room1.Sectors[4, 4].Floor.XnZn);
    }
}
