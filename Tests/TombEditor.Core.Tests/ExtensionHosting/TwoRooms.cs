using TestSupport;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;

namespace TombEditor.Tests.ExtensionHosting;

/// <summary>Two rooms with a doorway between them, and Lara in the western one.</summary>
internal sealed class TwoRooms(LevelBuilder builder, RoomBuilder west, RoomBuilder east)
{
    public LevelBuilder Builder => builder;

    public Level Level => builder.Level;

    public RoomBuilder West => west;

    public RoomBuilder East => east;

    public static TwoRooms Create(TRVersion.Game game = TRVersion.Game.TombEngine)
    {
        var builder = new LevelBuilder(game);
        RoomBuilder west = builder.AddRoom("West", 8, 5);
        RoomBuilder east = builder.AddRoom("East", 8, 5, new VectorInt3(6, 0, 0));
        west.Portal(new RectangleInt2(7, 2, 7, 2), PortalDirection.WallPositiveX, east.Room);
        var level = new TwoRooms(builder, west, east);
        level.Add("LARA", west, 2, 2);
        builder.Build();

        return level;
    }

    public static TriggerInstance AddTrigger(RoomBuilder room, int x, int z, TriggerType type, TriggerTargetType targetType, ITriggerParameter target)
        => room.Add(new TriggerInstance(new RectangleInt2(x, z, x, z)) { TriggerType = type, TargetType = targetType, Target = target, Timer = new TriggerParameterUshort(0), CodeBits = 0x1F });

    public MoveableInstance AddDoor()
        => Add("DOOR_TYPE1", west, 6, 2, 270.0f);

    public MoveableInstance Add(string name, RoomBuilder room, int x, int z, float rotation = 0.0f, bool isInWads = true)
        => PlayableLevel.Place(room, name, x, z, rotation, isInWads);

    // The key trigger names the hole, and a trigger on the same sector the door.
    public MoveableInstance AddKeyHole(MoveableInstance door, string name, int x, int z)
    {
        MoveableInstance hole = Add(name, west, x, z);
        AddTrigger(west, x, z, TriggerType.Key, TriggerTargetType.Object, hole);
        AddTrigger(west, x, z, TriggerType.Trigger, TriggerTargetType.Object, door);

        return hole;
    }
}
