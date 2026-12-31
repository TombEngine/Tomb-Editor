using Moq;
using System.Numerics;
using TombEditor.Commands.Objects;
using TombEditor.Features.Dialogs.Search;
using TombEditor.Lights;
using TombEditor.Tests.Infrastructure;
using TombEditor.Tests.RoomStructureUndo;

namespace TombEditor.Tests.Undo;

/// <summary>The commands that delete many objects at once, and the delete of the search window, are one undo step.</summary>
[TestClass]
[DoNotParallelize]
public sealed class DeleteAllUndoTests
{
    [TestMethod]
    public void TheObjectsOfARoom_ComeBackWithTheTriggersThatPointedAtThem()
    {
        using var scenario = new RoomStructureScenario();

        scenario.AssertRoundTrip(() => scenario.Workspace.Get<ObjectDeletionCommands>().DeleteInOneStep([.. scenario.Room1.Objects]));
    }

    [TestMethod]
    public void TheTriggersOfARoom_ComeBack()
    {
        using var scenario = new RoomStructureScenario();

        scenario.AssertRoundTrip(() => scenario.Workspace.Get<ObjectDeletionCommands>().DeleteInOneStep(scenario.Room1.Triggers));
    }

    [TestMethod]
    public void NothingToDelete_IsNoStep()
    {
        using var scenario = new RoomStructureScenario();

        scenario.Workspace.Get<ObjectDeletionCommands>().DeleteInOneStep([]);

        Assert.IsFalse(scenario.Workspace.Undo.UndoPossible);
    }

    [TestMethod]
    public void TheDeleteOfTheSearchWindow_BringsObjectsAndRoomsBackInOneStep()
    {
        using var services = new DialogServiceScope();
        using var scenario = new RoomStructureScenario();

        Mock.Get(services.Messages).SetReturnsDefault(true);

        using var viewModel = scenario.Workspace.MakeTool<SearchWindowViewModel>();

        viewModel.SelectedRows = [.. viewModel.Rows.Where(row => row.Target == (object)scenario.Room2 || row.Target == (object)scenario.Light || row.Target == (object)scenario.TriggerInRoom3)];

        Assert.AreEqual(3, viewModel.SelectedRows.Count);
        scenario.AssertRoundTrip(() => viewModel.DeleteSelectedCommand.Execute(null));
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void TheColorOfALight_IsAStepOnlyWhenOneIsPicked(bool isPicked)
    {
        using var scenario = new RoomStructureScenario();
        var color = new Vector3(0.5f, 0.0f, 0.0f);
        using var services = new DialogServiceScope { TriedColor = color, PickedColor = isPicked ? color : null };
        Vector3 before = scenario.Light.Color;

        scenario.Workspace.Selection.SelectObject(scenario.Light);

        scenario.Workspace.Get<LightEdits>().PickColor(scenario.Light);

        Assert.AreEqual(isPicked ? color * 2.0f : before, scenario.Light.Color);
        Assert.AreEqual(isPicked, scenario.Workspace.Undo.UndoPossible);

        if (!isPicked)
            return;

        scenario.Workspace.Undo.Undo();

        Assert.AreEqual(before, scenario.Light.Color);
        Assert.IsFalse(scenario.Workspace.Undo.UndoPossible);
    }
}
