using System.IO;
using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.IO;
using TombLib.Wad;

namespace TombLib.Data.Tests.LevelData.IO;

/// <summary>
/// A copied trigger that points at something that the level does not have any more: it comes back without that one link and keeps the others.
/// </summary>
[TestClass]
public class Prj2PastedObjectsTests
{
    [TestMethod]
    public void ATriggerComesBackWithoutTheObjectThatIsGone_AndKeepsTheOneThatIsThere()
    {
        Level level = CreateLevel(out RoomBuilder hall, out _);
        MoveableInstance gone = hall.Add(new MoveableInstance { WadObjectId = new WadMoveableId(1) });
        MoveableInstance kept = hall.Add(new MoveableInstance { WadObjectId = new WadMoveableId(2) });
        TriggerInstance trigger = hall.Add(new TriggerInstance(new RectangleInt2(1, 1, 1, 1)) { TargetType = TriggerTargetType.Object, Target = gone, Timer = kept });

        TriggerInstance pasted = CopyAndPaste(level, trigger, () => _ = hall.Room.RemoveObject(level, gone));

        Assert.AreEqual(TriggerTargetType.Object, pasted.TargetType);
        Assert.IsNull(pasted.Target);
        Assert.AreSame(kept, pasted.Timer);
    }

    [TestMethod]
    public void ATriggerComesBackWithoutTheRoomThatIsGone_AndKeepsTheOneThatIsThere()
    {
        Level level = CreateLevel(out RoomBuilder hall, out RoomBuilder gone);
        TriggerInstance trigger = hall.Add(new TriggerInstance(new RectangleInt2(1, 1, 1, 1)) { Target = gone.Room, Timer = hall.Room });

        TriggerInstance pasted = CopyAndPaste(level, trigger, () => level.Rooms[1] = null);

        Assert.IsNull(pasted.Target);
        Assert.AreSame(hall.Room, pasted.Timer);
    }

    private static Level CreateLevel(out RoomBuilder hall, out RoomBuilder other)
    {
        var builder = new LevelBuilder(TRVersion.Game.TR4);

        hall = builder.AddRoom("Hall", 6, 6, slot: 0);
        other = builder.AddRoom("Other", 6, 6, new VectorInt3(10, 0, 0), slot: 1);

        return builder.Build();
    }

    // The steps of copy and paste of the editor, with a change of the level between them.
    private static TriggerInstance CopyAndPaste(Level level, TriggerInstance trigger, Action change)
    {
        using var stream = new MemoryStream();

        Prj2Writer.SaveToPrj2OnlyObjects(stream, level, [trigger]);
        change();
        stream.Position = 0;

        Prj2Loader.LoadedObjects loaded = Prj2Loader.LoadFromPrj2OnlyObjects("level.prj2", level, stream, new Prj2Loader.Settings { IgnoreTextures = true, IgnoreWads = true });

        return (TriggerInstance)loaded.Objects.Single();
    }
}
