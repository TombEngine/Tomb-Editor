using TombEditor.Modes;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.Utils;

namespace TombEditor.Tests.RoomStructureUndo;

[TestClass]
[DoNotParallelize]
public class RoomStructureMemoryTests
{
    // A hub delete: the room has two portal neighbors and a trigger holder, and every sector carries four face textures.
    [TestMethod]
    public void HubRoomSnapshotStaysSmall()
    {
        using var scenario = new RoomStructureScenario();

        foreach (var room in scenario.Level.ExistingRooms)
        {
            foreach (var sector in room.Sectors)
            {
                foreach (var face in new[] { SectorFace.Wall_PositiveZ_QA, SectorFace.Wall_NegativeZ_QA, SectorFace.Floor, SectorFace.Ceiling })
                    sector.SetFaceTexture(face, TextureArea.Invisible);
            }
        }

        // Warm the static field layout cache, so that its one-time cost is not part of the measurement. Relighting is off
        // (the editor is not in lighting mode), so no relight work runs while the memory is measured.
        Assert.IsFalse(scenario.Workspace.Modes.ShouldRelight());
        GC.KeepAlive(RoomStructureSnapshot.Capture(scenario.Level, [scenario.Room1]));

        GC.Collect();
        var before = GC.GetTotalMemory(true);
        var snapshot = RoomStructureSnapshot.Capture(scenario.Level, [scenario.Room1]);
        GC.Collect();
        var after = GC.GetTotalMemory(true);
        GC.KeepAlive(snapshot);

        Assert.AreEqual(4, snapshot.Rooms.Count);
        Assert.AreEqual(1, snapshot.PrimaryRooms.Count);

        var bytes = after - before;

        // The room is recorded in full (about 1.3 KB per sector with four face textures). The neighbors and the trigger holder
        // are recorded lightly. Recording all four rooms in full took about 1.6 MB for three rooms of this level.
        Assert.IsTrue(bytes < 1_000_000, $"The snapshot retains {bytes} bytes.");
    }
}
