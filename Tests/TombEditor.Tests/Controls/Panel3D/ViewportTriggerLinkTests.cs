using System.Numerics;
using TombEditor.Documents;
using TombEditor.Objects;
using TombEditor.Tests.Infrastructure;
using TombEditor.Triggers;
using TombLib;
using TombLib.LevelData;
using static TombEditor.Tests.Controls.Panel3D.ViewportStage;
using LevelPanel = TombEditor.Controls.Panel3D.Panel3D;

namespace TombEditor.Tests.Controls.Panel3D;

/// <summary>The lines between the triggers and the objects of the selection, as the 3D view gives them to its renderer.</summary>
[TestClass]
[DoNotParallelize]
public sealed class ViewportTriggerLinkTests
{
    [TestMethod]
    public void TheLinesFollowTheSelectionAndEveryChange() => WithView((workspace, panel, _) =>
    {
        Room room = workspace.Room;
        var door = new MoveableInstance { Position = new Vector3(2560.0f, 0.0f, 2560.0f) };
        var trigger = new TriggerInstance(new RectangleInt2(1, 1, 1, 1)) { Target = door };

        room.AddObject(workspace.Level, door);
        workspace.Document.AnnounceObjectChange(door, ObjectChangeType.Add);
        room.AddObject(workspace.Level, trigger);
        workspace.Document.AnnounceObjectChange(trigger, ObjectChangeType.Add);

        Assert.AreEqual(0, GetLinks(panel).Count, "Nothing is selected.");

        workspace.Selection.SelectSectors(new SectorSelection { Region = trigger.Area });
        Assert.AreEqual(1, GetLinks(panel).Count, "The trigger lies on the selected sector.");
        workspace.Selection.ClearSectors();
        Assert.AreEqual(0, GetLinks(panel).Count);

        workspace.Selection.SelectObject(trigger);
        Assert.AreEqual(1, GetLinks(panel).Count);

        workspace.Selection.SelectObject(door);
        TriggerLink link = GetLinks(panel).Single();
        Assert.AreSame(GetLinks(panel), GetLinks(panel), "Nothing is searched while nothing changes.");

        // The sectors were selected last, then the same object again: the view hears of both, though the sectors and the object are the same as before.
        workspace.Selection.SelectSectors(new SectorSelection { Region = new RectangleInt2(3, 3, 3, 3) });
        Assert.AreEqual(0, GetLinks(panel).Count, "No trigger lies on the sector.");
        workspace.Selection.SelectObject(door);
        Assert.AreEqual(1, GetLinks(panel).Count);
        workspace.Selection.SelectSectors(workspace.Selection.Sectors);
        Assert.AreEqual(0, GetLinks(panel).Count);
        workspace.Selection.ClearSectors();
        Assert.AreEqual(1, GetLinks(panel).Count);

        workspace.Get<ObjectTransforms>().MoveBy(door, new Vector3(1024.0f, 0.0f, 0.0f));
        Assert.AreEqual(link.To + new Vector3(1024.0f, 0.0f, 0.0f), GetLinks(panel).Single().To);

        workspace.Undo.Undo();
        Assert.AreEqual(link, GetLinks(panel).Single());

        workspace.Get<ObjectDeletion>().Delete([trigger]);
        Assert.AreEqual(0, GetLinks(panel).Count, "The trigger is gone.");

        workspace.Undo.Undo();
        Assert.AreEqual(link, GetLinks(panel).Single());

        panel.ShowTriggerLinks = false;
        Assert.IsNull(panel.CreateScene([], null, null).TriggerLinks);

        panel.ShowTriggerLinks = true;
        workspace.Get<ObjectDeletion>().Delete([door]);
        Assert.AreEqual(0, GetLinks(panel).Count, "The object is gone, and nothing is selected.");
    });

    private static IReadOnlyList<TriggerLink> GetLinks(LevelPanel panel)
        => panel.CreateScene([], null, null).TriggerLinks!;
}
