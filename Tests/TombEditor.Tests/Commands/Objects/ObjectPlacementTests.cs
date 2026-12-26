using System.Numerics;
using TombEditor.Commands.Objects;
using TombEditor.Tests.Infrastructure;
using TombEditor.Tests.RoomStructureUndo;
using TombLib;
using TombLib.LevelData;

namespace TombEditor.Tests.Commands.Objects;

/// <summary>What the creation of an object changes in the level belongs to the undo step of its placement.</summary>
[TestClass]
[DoNotParallelize]
public sealed class ObjectPlacementTests
{
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void AFlybyCameraBetweenOthers_GivesTheirNumbersBack(bool fromMenu)
    {
        using var scenario = new RoomStructureScenario();
        Workspace workspace = scenario.Workspace;
        FlybyCameraInstance[] cameras = [.. Enumerable.Range(0, 3).Select(number => new FlybyCameraInstance { Sequence = 1, Number = (ushort)number, Position = new Vector3(2048.0f + (number * 1024.0f), 0.0f, 2048.0f) })];

        foreach (FlybyCameraInstance camera in cameras)
            _ = scenario.Room1.AddObject(scenario.Level, camera);

        workspace.Selection.SelectObject(cameras[0]);

        scenario.AssertRoundTrip(() =>
        {
            if (fromMenu)
            {
                workspace.Get<ObjectPlacement>().AddFlybyCamera(scenario.Room1, new VectorInt2(4, 4));
            }
            else
            {
                workspace.Get<ObjectClickPlacement>().BeginPlacement(AddableObjectKind.FlybyCamera);
                workspace.Get<ObjectPlacement>().Place(workspace.StartedAction<IEditorActionPlace>(), scenario.Room1, new VectorInt2(4, 4));
            }

            CollectionAssert.AreEqual(new[] { 0, 2, 3 }, cameras.Select(static camera => (int)camera.Number).ToArray());
            Assert.AreEqual(1, workspace.Selected<FlybyCameraInstance>().Number);
        });
    }

    [TestMethod]
    public void AFlybyCameraAfterNothing_IsOneStep()
    {
        using var scenario = new RoomStructureScenario();

        scenario.Workspace.Selection.SelectObject(null);
        scenario.AssertRoundTrip(() => scenario.Workspace.Get<ObjectPlacement>().AddFlybyCamera(scenario.Room1, new VectorInt2(4, 4)));
    }
}
