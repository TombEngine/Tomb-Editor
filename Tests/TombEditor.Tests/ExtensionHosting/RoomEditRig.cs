using System.IO;
using System.Numerics;
using TestSupport;
using TombEditor.ExtensionHosting;
using TombEditor.Extensions;
using TombEditor.Rooms;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.IO;
using TombLib.Wad;

namespace TombEditor.Tests.ExtensionHosting;

/// <summary>
/// The open level of <see cref="SectorEditRig"/> with a loft on the attic, a flip room of the attic, a cellar that touches the floor of the hall without a portal, and triggers in the attic and the loft that point at other rooms.
/// </summary>
internal sealed class RoomEditRig : IDisposable
{
    public const int SectorSize = 1024;

    public RoomEditRig(TRVersion.Game version = TRVersion.Game.TombEngine)
    {
        CatalogSetup.EnsureLoaded();
        Sectors = new SectorEditRig(version);
        Loft = Level.Rooms[3] = new Room(Level, 8, 10, Vector3.One, "Loft") { Position = Attic.Position + new VectorInt3(0, Room.DefaultHeight, 0) };
        Cellar = Level.Rooms[4] = new Room(Level, 8, 8, Vector3.One, "Cellar") { Position = Hall.Position + new VectorInt3(7, -Room.DefaultHeight, 7) };

        Ladder = new PortalInstance(new RectangleInt2(2, 2, 4, 4), PortalDirection.Ceiling, Loft);
        Attic.AddObject(Level, Ladder);
        Door = Hall.Portals.Single();

        ToWolf = Point(Attic, new TriggerInstance(new RectangleInt2(1, 6, 3, 7)) { TargetType = TriggerTargetType.Object, Target = Base.Wolf });
        ToBear = Point(Loft, new TriggerInstance(new RectangleInt2(5, 5, 6, 6)) { TargetType = TriggerTargetType.Object, Target = Bear });
        Bear.Position = new Vector3(1536, 0, 1536);
        Attic.AddObject(Level, Bear);
        Attic.AddObject(Level, new StaticInstance { WadObjectId = Base.Tree.WadObjectId, Position = new Vector3(2560, 0, 6656) });
        Attic.AddObject(Level, new GhostBlockInstance { SectorPosition = new VectorInt2(5, 7) });

        Base.Workspace.Get<FlipRooms>().Make(Attic, 3);
        Sectors.Rebuild();
        Base.Workspace.Undo.ClearAll();
        Base.Workspace.Document.MarkSaved();
    }

    public SectorEditRig Sectors { get; }

    public LevelEditRig Base => Sectors.Base;

    public Level Level => Base.Level;

    public Room Hall => Base.Hall;

    public Room Attic => Base.Attic;

    public Room Flipped => Attic.AlternateRoom;

    public Room Next => Sectors.Next;

    public Room Loft { get; }

    public Room Cellar { get; }

    /// <summary>Gets the portal of the hall to the next room.</summary>
    public PortalInstance Door { get; }

    /// <summary>Gets the portal of the attic to the loft.</summary>
    public PortalInstance Ladder { get; }

    public TriggerInstance ToWolf { get; }

    public TriggerInstance ToBear { get; }

    public MoveableInstance Bear { get; } = new() { WadObjectId = new WadMoveableId(LevelEditRig.BearSlot) };

    public EditorUndoManager Undo => Base.Workspace.Undo;

    public LevelEditOutcome Apply(params LevelChange[] changes)
        => Base.Apply(changes);

    public RoomId IdOf(Room room)
        => Base.IdOf(room);

    public ObjectId IdOf(ObjectInstance instance)
        => Base.IdOf(instance);

    public string Save()
        => Base.Save();

    /// <summary>Gets everything that a save would write and that the rooms draw, but for the order of the textures of a sector.</summary>
    public string Show()
        => string.Join(Environment.NewLine, Level.ExistingRooms.Select(static room => $"{room.Position} {room.AlternateGroup} {room.Properties.Locked} {RoomSettingValues.Read(room.Properties, room.Level.Settings.Engine.Rooms)} {string.Join(' ', room.AnyObjects.Select(static instance => instance.ToString() + (instance as PositionBasedObjectInstance)?.WorldPosition))}")
            .Append(Sectors.Show()));

    /// <summary>Saves the level and loads it again.</summary>
    /// <returns>The rooms and the objects of the loaded level, as <see cref="Describe"/> tells them.</returns>
    public string SaveAndLoad()
    {
        using var stream = new MemoryStream(Convert.FromHexString(Save()));

        return Describe(Prj2Loader.LoadFromPrj2(string.Empty, stream, null, CancellationToken.None, new Prj2Loader.Settings()));
    }

    /// <summary>Gets the rooms of a level with their places, sizes, flip rooms and objects.</summary>
    public static string Describe(Level level)
        => string.Join(Environment.NewLine, level.ExistingRooms.Select(static room =>
            $"{room} {room.Position} {room.SectorSize} {room.AlternateGroup} {room.AlternateOpposite} {string.Join(' ', room.AnyObjects.Select(static instance => $"{instance} {(instance as PositionBasedObjectInstance)?.WorldPosition}").Order(StringComparer.Ordinal))}"));

    /// <summary>Gets a place in the level that is some sectors and units away from the one of a room.</summary>
    public static Vector3 From(Room room, int x, int y, int z)
        => room.WorldPos + new Vector3(x * SectorSize, y, z * SectorSize);

    public void Dispose()
        => Sectors.Dispose();

    private TriggerInstance Point(Room room, TriggerInstance trigger)
    {
        room.AddObject(Level, trigger);
        return trigger;
    }
}
