using TombEditor.Commands;
using TombEditor.Documents;
using TombEditor.Tests.Infrastructure;
using TombEditor.Tests.RoomStructureUndo;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.Rendering;

namespace TombEditor.Tests.Undo;

/// <summary>A command of the sectors that changes nothing leaves no undo step, keeps the steps to redo, marks nothing and announces nothing; one that changes them holds the rooms that it changed.</summary>
[TestClass]
[DoNotParallelize]
public sealed class SectorEditUndoTests
{
    private static readonly RectangleInt2 s_area = new(3, 3, 5, 5);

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
        Workspace workspace = scenario.Workspace;
        var services = workspace.Get<SectorServices>();

        // A step that can be redone, on a flat room.
        workspace.Undo.PushGeometryChanged(scenario.Room0);
        scenario.Room0.Sectors[8, 8].Floor.SetHeight(SectorEdge.XnZn, 512);
        workspace.Undo.Undo();
        Assert.IsTrue(workspace.Undo.RedoPossible);

        string before = scenario.Fingerprint;
        var events = new List<string>();

        workspace.Document.MarkSaved();
        workspace.Hear(raised => events.Add(raised.GetType().Name));

        switch (edit)
        {
            case "realign": services.Realign(scenario.Room0, s_area, SectorLayer.Floor, Level.FullClickHeight); break;
            case "quads": services.ConvertToQuads(scenario.Room0, s_area, SectorLayer.Floor, Level.FullClickHeight); break;
            case "smooth": services.Smooth(scenario.Room0, s_area, SectorLayer.Floor, Level.FullClickHeight); break;
            case "average": services.Average(scenario.Room0, s_area, SectorLayer.Floor, Level.FullClickHeight); break;
            case "flatten": services.Flatten(scenario.Room0, s_area, SectorLayer.Floor); break;
            case "kind": services.SetKind(scenario.Room0, s_area, SectorKind.Floor); break;
            default: services.Raise(scenario.Room0, s_area, 0, SectorVerticalPart.QA, false, false, ArrowType.EntireFace); break;
        }

        Assert.AreEqual(before, scenario.Fingerprint);
        Assert.IsFalse(workspace.Undo.UndoPossible);
        Assert.IsTrue(workspace.Undo.RedoPossible);
        Assert.IsFalse(workspace.Document.HasUnsavedChanges);
        CollectionAssert.DoesNotContain(events, nameof(RoomGeometryChangedMessage));
    }

    [TestMethod]
    public void AStepHoldsOnlyTheRoomsThatChanged()
    {
        using var scenario = new RoomStructureScenario();
        EditorUndoManager undo = scenario.Workspace.Undo;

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
        EditorUndoManager undo = scenario.Workspace.Undo;

        Assert.ThrowsException<InvalidOperationException>(() => undo.RecordGeometry([scenario.Room1], () =>
        {
            scenario.Room1.Sectors[4, 4].Floor.SetHeight(SectorEdge.XnZn, 512);
            throw new InvalidOperationException();
        }));

        undo.Undo();

        Assert.AreEqual(0, scenario.Room1.Sectors[4, 4].Floor.XnZn);
    }
}
