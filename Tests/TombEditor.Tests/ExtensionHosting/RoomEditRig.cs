using System.IO;
using System.Numerics;
using TestSupport;
using TombEditor.ExtensionHosting;
using TombEditor.Extensions;
using TombEditor.Rooms;
using TombLib;
using TombLib.Extensions;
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
        NgCatalogLoader.EnsureLoaded();
        Sectors = new SectorEditRig(version);
        Loft = Level.Rooms[3] = new Room(Level, 8, 10, Vector3.One, "Loft") { Position = Attic.Position + new VectorInt3(0, Room.DefaultHeight, 0) };
        Cellar = Level.Rooms[4] = new Room(Level, 8, 8, Vector3.One, "Cellar") { Position = Hall.Position + new VectorInt3(7, -Room.DefaultHeight, 7) };

        Ladder = new PortalInstance(new RectangleInt2(2, 2, 4, 4), PortalDirection.Ceiling, Loft);
        Attic.AddObject(Level, Ladder);
        Door = Hall.Portals.Single();

        ToWolf = Point(Attic, new TriggerInstance(new RectangleInt2(1, 6, 3, 7)) { TargetType = TriggerTargetType.Object, Target = Base.Wolf, Timer = new TriggerParameterUshort(0) });
        ToBear = Point(Loft, new TriggerInstance(new RectangleInt2(5, 5, 6, 6)) { TargetType = TriggerTargetType.Object, Target = Bear, Timer = new TriggerParameterUshort(0) });
        Level.Settings.VolumeEventSets.AddRange([new VolumeEventSet { Name = "Fire" }, new VolumeEventSet { Name = "Smoke" }]);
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
        => string.Join(Environment.NewLine, Level.ExistingRooms.Select(static room => $"{room.Position} {room.AlternateGroup} {room.Properties.Locked} {RoomSettingValues.Read(room.Properties, room.Level.Settings.Engine.Rooms)} {string.Join(' ', room.AnyObjects.Select(static instance => $"{(instance is TriggerInstance ? null : instance)}{Tell(instance)}"))} {TellOrder(room)}")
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
            $"{room} {room.Position} {room.SectorSize} {room.AlternateGroup} {room.AlternateOpposite} {string.Join(' ', room.AnyObjects.Select(static instance => $"{(instance is TriggerInstance ? null : instance)} {Tell(instance)}").Order(StringComparer.Ordinal))}"));

    /// <summary>Gets a place in the level that is some sectors and units away from the one of a room.</summary>
    public static Vector3 From(Room room, int x, int y, int z)
        => room.WorldPos + new Vector3(x * SectorSize, y, z * SectorSize);

    /// <summary>Makes the same work by an edit and by hand and compares the levels, also after an undo and a redo.</summary>
    /// <param name="name">The name of the work.</param>
    /// <param name="version">The engine of the levels.</param>
    /// <param name="edit">Makes the changes of the edit.</param>
    /// <param name="byHand">Does the work by hand.</param>
    /// <returns>What is not as it should be.</returns>
    public static IEnumerable<string> CompareWithWorkByHand(string name, TRVersion.Game version, Func<RoomEditRig, LevelChange[]> edit, Action<RoomEditRig> byHand)
    {
        using var edited = new RoomEditRig(version);
        using var worked = new RoomEditRig(version);

        Assert.AreEqual(edited.Save(), worked.Save(), "The levels start the same.");

        string before = edited.Show();
        LevelEditOutcome outcome = edited.Apply(edit(edited));
        string saved = edited.Save();
        string after = edited.Show();

        byHand(worked);

        string savedByHand = worked.Save();

        edited.Undo.Undo();

        string undone = edited.Show();
        bool isWhole = !edited.Undo.UndoPossible;

        edited.Undo.Redo();

        string redone = edited.Show();

        (string What, bool IsRight)[] results =
        [
            ($"applied: {outcome.Kind} {outcome.Reason}", outcome.Kind == OutcomeKind.Done),
            ("changed", before != after),
            ("as by hand", savedByHand == saved),
            ("drawn as by hand", worked.Show() == after),
            ("undone", before == undone),
            ("one step", isWhole),
            ("done again", after == redone),
            ("loaded again", edited.SaveAndLoad() == Describe(edited.Level))
        ];

        return results.Where(static result => !result.IsRight).Select(result => $"{name}: not {result.What}").ToList();
    }

    public void Dispose()
        => Sectors.Dispose();

    private static string? Tell(ObjectInstance instance) => instance switch
    {
        PositionBasedObjectInstance placed => placed.WorldPosition.ToString(),
        TriggerInstance trigger => $"{trigger.Area} {trigger.TriggerType} {trigger.TargetType} {Tell(trigger.Target)} {Tell(trigger.Timer)} {Tell(trigger.Extra)} {Tell(trigger.Plugin)} {trigger.CodeBits} {trigger.OneShot}",
        _ => null
    };

    // The names of numbers are not in the level.
    private static string? Tell(ITriggerParameter? parameter)
        => parameter is TriggerParameterUshort number ? number.Key.ToString() : parameter?.ToString();

    private static string TellOrder(Room room)
        => string.Join(' ', room.Sectors.Cast<Sector>().Index().Where(static sector => sector.Item.Triggers.Count > 1).Select(static sector => $"{sector.Index}: {string.Join('+', sector.Item.Triggers.Select(Tell))}"));

    private TriggerInstance Point(Room room, TriggerInstance trigger)
    {
        room.AddObject(Level, trigger);
        return trigger;
    }
}
