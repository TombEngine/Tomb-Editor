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

    [TestMethod]
    public void ObjectsOfARoomWhoseHashCodesAgreeInTheLowBitsAllComeBack()
    {
        Level level = CreateLevel(out RoomBuilder hall, out _);
        (MoveableInstance first, MoveableInstance second) = CreateObjectsWithEqualLowHashBits();

        hall.Add(first);
        hall.Add(second);

        IReadOnlyList<ObjectInstance> pasted = CopyAndPaste(level, [first, second], static () => { });

        CollectionAssert.AreEqual(new[] { first.WadObjectId, second.WadObjectId }, pasted.Cast<MoveableInstance>().Select(static moveable => moveable.WadObjectId).ToArray());
    }

    [TestMethod]
    public void ATriggerKeepsItsObject_WhenAnotherOneOfTheRoomHasTheSameLowHashBits()
    {
        Level level = CreateLevel(out RoomBuilder hall, out _);
        (MoveableInstance first, MoveableInstance second) = CreateObjectsWithEqualLowHashBits();

        hall.Add(first);
        hall.Add(second);

        TriggerInstance trigger = hall.Add(new TriggerInstance(new RectangleInt2(1, 1, 1, 1)) { TargetType = TriggerTargetType.Object, Target = second, Timer = first });
        TriggerInstance pasted = CopyAndPaste(level, trigger, static () => { });

        Assert.AreSame(second, pasted.Target);
        Assert.AreSame(first, pasted.Timer);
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
        => (TriggerInstance)CopyAndPaste(level, [trigger], change).Single();

    private static IReadOnlyList<ObjectInstance> CopyAndPaste(Level level, IReadOnlyList<ObjectInstance> objects, Action change)
    {
        using var stream = new MemoryStream();

        Prj2Writer.SaveToPrj2OnlyObjects(stream, level, objects);
        change();
        stream.Position = 0;

        Prj2Loader.LoadedObjects loaded = Prj2Loader.LoadFromPrj2OnlyObjects("level.prj2", level, stream, new Prj2Loader.Settings { IgnoreTextures = true, IgnoreWads = true });

        return loaded.Objects;
    }

    // The runtime picks the hash codes, so objects are made until two of them agree in the 22 bits that a copy stores; that takes some thousands.
    private static (MoveableInstance First, MoveableInstance Second) CreateObjectsWithEqualLowHashBits()
    {
        var made = new Dictionary<int, MoveableInstance>();

        for (uint id = 0; ; ++id)
        {
            var moveable = new MoveableInstance { WadObjectId = new WadMoveableId(id) };

            if (!made.TryAdd(moveable.GetHashCode() & 0x3FFFFF, moveable))
                return (made[moveable.GetHashCode() & 0x3FFFFF], moveable);
        }
    }
}
