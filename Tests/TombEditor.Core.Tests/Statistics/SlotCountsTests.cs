using System.Linq;
using TombEditor.Statistics;
using TombLib.LevelData;
using TombLib.Wad;

namespace TombEditor.Tests.Statistics;

/// <summary>The number of the objects that use each slot.</summary>
[TestClass]
public sealed class SlotCountsTests
{
    [TestMethod]
    public void TheObjectsOfEveryRoomCount_InTheOrderOfTheirSlots()
    {
        Level level = Level.CreateSimpleLevel(TRVersion.Game.TR4);
        var other = new Room(level, 5, 5, System.Numerics.Vector3.One);

        level.AssignRoomToFree(other);

        level.Rooms[0].AddObject(level, new MoveableInstance { WadObjectId = new WadMoveableId(9) });
        level.Rooms[0].AddObject(level, new MoveableInstance { WadObjectId = new WadMoveableId(3) });
        level.Rooms[0].AddObject(level, new StaticInstance { WadObjectId = new WadStaticId(4) });
        level.Rooms[0].AddObject(level, new CameraInstance());
        other.AddObject(level, new MoveableInstance { WadObjectId = new WadMoveableId(9) });

        SlotCounts counts = SlotCounts.Of(level);

        Assert.AreEqual("3:1 9:2", string.Join(" ", counts.Moveables.Select(static pair => $"{pair.Key.TypeId}:{pair.Value}")));
        Assert.AreEqual("4:1", string.Join(" ", counts.Statics.Select(static pair => $"{pair.Key.TypeId}:{pair.Value}")));
    }
}
