using TombEditor.Tests.RoomStructureUndo;
using TombLib.LevelData;

namespace TombEditor.Tests;

/// <summary>
/// The commands that still live in <see cref="EditorActions"/> and that no other test class covers.
/// </summary>
[TestClass]
public sealed class EditorActionsTests
{
    [TestMethod]
    public void FindingAnImportedGeometry_PassesTheInstancesWithoutAModel()
    {
        using var scenario = new RoomStructureScenario();
        var geometry = new ImportedGeometry();
        var instance = new ImportedGeometryInstance { Model = geometry };

        scenario.Room0.AddObject(scenario.Level, new ImportedGeometryInstance());
        scenario.Room1.AddObject(scenario.Level, instance);

        EditorActions.FindImportedGeometry(geometry);

        Assert.AreSame(instance, scenario.Editor.SelectedObject);
    }
}
