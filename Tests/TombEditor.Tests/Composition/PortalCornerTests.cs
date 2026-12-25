using Nickelony.Toolkit.Commands;
using System.Numerics;
using System.Text;
using System.Text.Json;
using TestSupport;
using TombEditor.Commands;
using TombEditor.Tests.Characterization;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;

namespace TombEditor.Tests.Composition;

/// <summary>
/// Long random runs of the commands that shape rooms, with wall portals between the rooms: after every command each corner of the ground stands where the commands so far put it, seen in the
/// world and not in one room, and every portal leads to a room of the level. A corner that a portal, a neighbor room, an undo or a change of the size of a room lifts or lowers on the side ends
/// the run with the list of commands.
/// </summary>
[TestClass]
[DoNotParallelize]
public class PortalCornerTests
{
    private const int Click = Level.FullClickHeight;

    private static readonly JsonSerializerOptions s_json = new(JsonSerializerDefaults.Web);

    // Enough for every command to meet every kind of neighbor; the fixed seeds make a failure repeatable.
    private const int Seeds = 60;

    [TestMethod]
    public void ARaiseThroughAPortalNamesTheOtherRoomThatItChanged()
    {
        StaWorker.Run(
            "A smooth raise beside a portal",
            static () =>
            {
                using var guard = new WindowCreationGuard();
                (Editor editor, FixtureHandles _) = FixtureEditor.Create(FixtureKind.TombEngine);
                using GroupHostRig rig = GroupHostRig.Create(editor);
                Level level = editor.Level;
                (int slot, Room room) = AddRoom(60);
                int last = room.NumXSectors - 2;
                (int otherSlot, Room other) = AddRoom(60 + last);

                room.AddObject(level, new PortalInstance(new RectangleInt2(last + 1, 1, last + 1, room.NumZSectors - 2), PortalDirection.WallPositiveX, other));

                Assert.AreEqual(otherSlot, OtherRoomOf(last));
                Assert.AreEqual(4 * Click, other.Sectors[1, 2].Floor.XnZp, "The corner that touches the raised sector moved with it.");
                Assert.IsNull(OtherRoomOf(1), "A raise away from the portal changes one room.");

                return true;

                (int Slot, Room Room) AddRoom(int x)
                {
                    int free = Array.FindIndex(level.Rooms, static other => other is null);

                    level.Rooms[free] = new Room(level, 6, 6, Vector3.One, $"Room {free}") { Position = new VectorInt3(x, 0, 60) };

                    return (free, level.Rooms[free]);
                }

                int? OtherRoomOf(int x)
                {
                    string json = JsonSerializer.Serialize(new { room = slot, area = new { x0 = x, z0 = 2, x1 = x, z1 = 2 }, amount = 4 * Click, smooth = true }, s_json);
                    CommandRunResult result = rig.Host.CreateRunner().RunAsync(GroupHostRig.CreateRequest(SectorCommandIds.Raise, json)).GetAwaiter().GetResult();

                    Assert.AreEqual(CommandRunOutcome.Completed, result.Outcome, result.Message);

                    return result.Value is { } answer && answer.TryGetProperty("otherRooms", out JsonElement rooms) ? rooms.EnumerateArray().Single().GetInt32() : null;
                }
            });
    }

    [TestMethod]
    public void NoCommandMovesACornerOfTheGroundThatItWasNotAskedToMove()
    {
        var failures = new StringBuilder();

        for (int seed = 0; seed < Seeds; seed++)
        {
            if (Run(seed, 40) is { } failure)
                failures.AppendLine(failure);
        }

        Assert.AreEqual(string.Empty, failures.ToString());
    }

    private static string? Run(int seed, int steps)
    {
        return StaWorker.Run(
            "A run of commands",
            () =>
            {
                using var guard = new WindowCreationGuard();
                (Editor editor, FixtureHandles _) = FixtureEditor.Create(FixtureKind.TombEngine);

                try
                {
                    using var rig = GroupHostRig.Create(editor);

                    return new PortalCornerWalk(editor, rig, new Random(seed)).Run(steps) is { } failure ? $"Seed {seed}: {failure}" : null;
                }
                finally
                {
                    editor.Dispose();
                }
            });
    }
}
