using System.Linq;
using System.Numerics;
using TombEditor.Selection;
using TombEditor.Tests.Infrastructure;
using TombEditor.Triggers;
using TombLib;
using TombLib.LevelData;

namespace TombEditor.Tests.Triggers;

/// <summary>When the links of the selection are found again.</summary>
[TestClass]
public sealed class SelectedTriggerLinksTests
{
    [TestMethod]
    public void TheLinksAreKeptUntilTheLevelOrTheSelectionChanges()
    {
        Level level = Level.CreateSimpleLevel();
        Room room = level.Rooms[0];
        var door = new MoveableInstance { Position = new Vector3(4608.0f, 0.0f, 4608.0f) };
        var trigger = new TriggerInstance(new RectangleInt2(1, 1, 1, 1)) { Target = door };
        room.AddObject(level, door);
        room.AddObject(level, trigger);

        using var rig = new DocumentsRig(level);
        var links = new SelectedTriggerLinks();

        rig.Selection.SelectObject(door);
        IReadOnlyList<TriggerLink> found = links.Get(rig.Document, rig.Selection);

        Assert.AreEqual(1, found.Count);
        Assert.AreSame(found, links.Get(rig.Document, rig.Selection));

        door.Position += new Vector3(1024.0f, 0.0f, 0.0f);
        rig.Document.MarkChanged();
        Assert.AreEqual(door.WorldPosition, links.Get(rig.Document, rig.Selection).Single().To);

        room.RemoveObject(level, trigger);
        rig.Document.MarkChanged();
        Assert.AreEqual(0, links.Get(rig.Document, rig.Selection).Count);

        room.AddObject(level, trigger);
        rig.Document.MarkChanged();
        Assert.AreEqual(1, links.Get(rig.Document, rig.Selection).Count);

        rig.Selection.SelectObject(null);
        links.Forget();
        Assert.AreEqual(0, links.Get(rig.Document, rig.Selection).Count);
    }
}
