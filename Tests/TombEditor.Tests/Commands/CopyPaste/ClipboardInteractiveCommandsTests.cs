using System.Numerics;
using TombEditor.Commands.CopyPaste;
using TombEditor.Notifications;
using TombEditor.Tests.RoomStructureUndo;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;

namespace TombEditor.Tests.Commands.CopyPaste;

/// <summary>
/// Cut (<see cref="ClipboardInteractiveCommands"/>) deletes nothing that the copy refused, and says why.
/// </summary>
[TestClass]
public sealed class ClipboardInteractiveCommandsTests
{
    [TestMethod]
    public void SectorsThatAreNoRectangle_AreNotCut()
    {
        using var scenario = new RoomStructureScenario();
        SectorRegion region = new SectorRegion(new RectangleInt2(2, 2, 3, 3)).Without(new VectorInt2(3, 3));

        scenario.Room1.Sectors[2, 2].Floor.SetHeight(SectorEdge.XnZn, 512);
        scenario.Workspace.Selection.SelectSectors(new SectorSelection { Region = region });

        AssertNothingIsCut(scenario);
    }

    [TestMethod]
    public void AnImportedGeometryWithoutAModel_IsNotCut()
    {
        using var scenario = new RoomStructureScenario();
        var geometry = new ImportedGeometryInstance();

        scenario.Room1.AddObject(scenario.Level, geometry);
        scenario.Workspace.Selection.SelectObject(geometry);

        AssertNothingIsCut(scenario);
    }

    [TestMethod]
    public void AGroupWithAnImportedGeometryWithoutAModel_IsNotCut()
    {
        using var scenario = new RoomStructureScenario();
        var geometry = new ImportedGeometryInstance { Position = new Vector3(1024.0f) };

        scenario.Room1.AddObject(scenario.Level, geometry);
        scenario.Workspace.Selection.SelectObject(new ObjectGroup([scenario.Light, geometry]));

        AssertNothingIsCut(scenario);
    }

    private static void AssertNothingIsCut(RoomStructureScenario scenario)
    {
        string before = scenario.Fingerprint;
        int messages = 0;

        scenario.Workspace.Hear(raised => messages += raised is NotificationPostedMessage ? 1 : 0);
        scenario.Workspace.Get<ClipboardInteractiveCommands>().Cut();

        Assert.IsTrue(before == scenario.Fingerprint, "The level changed.");
        Assert.AreEqual(1, messages);
        Assert.IsFalse(scenario.Workspace.Undo.UndoPossible);
    }
}
