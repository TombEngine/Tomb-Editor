using TombEditor.ExtensionHosting;
using TombEditor.Extensions;
using TombEditor.Undo;
using TombLib.LevelData;

namespace TombEditor.Tests.ExtensionHosting;

/// <summary>
/// The notes of what happened to a level.
/// </summary>
[TestClass]
public sealed class LevelHistoryLogTests
{
    [TestMethod]
    public void TheNotesKeepTheOrderAndTheTime_AndOnlyTheNewestThousand()
    {
        var log = new LevelHistoryLog(new LevelIds());
        DateTimeOffset before = DateTimeOffset.Now;

        for (int i = 0; i <= 1000; i++)
            log.Add(LevelHistoryKind.Changed, "Step " + i);

        IReadOnlyList<LevelHistoryEntry> entries = log.GetEntries();

        Assert.AreEqual((1000, "Step 1", "Step 1000"), (entries.Count, entries[0].Title, entries[^1].Title));
        Assert.AreEqual(1, log.LostEntryCount);
        Assert.IsTrue(entries[0].Time >= before && entries[^1].Time >= entries[0].Time);
    }

    [TestMethod]
    public void AChangeThatGoesOn_HasEachRoomOnce_WithItsNewestName()
    {
        var level = Level.CreateSimpleLevel(TRVersion.Game.TR4);
        Room hall = level.Rooms[0];
        var yard = new Room(level, 5, 5, level.Settings.DefaultAmbientLight, "Yard");
        var ids = new LevelIds();
        var log = new LevelHistoryLog(ids);

        hall.Name = "Hall";
        log.Add(LevelHistoryKind.Changed, "Build", [hall, hall]);
        Assert.AreEqual(new LevelHistoryRoom(ids.GetId(hall), "Hall"), log.GetEntries().Single().Rooms.Single());

        hall.Name = "Big hall";
        log.AddRooms([yard, hall]);
        CollectionAssert.AreEqual(new[] { "Big hall", "Yard" }, log.GetEntries().Single().Rooms.Select(static room => room.Name).ToArray());
        Assert.AreEqual(0, log.LostEntryCount);
    }
}
