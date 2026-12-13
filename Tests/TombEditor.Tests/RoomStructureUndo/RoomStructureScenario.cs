using System.IO;
using System.Numerics;
using System.Reflection;
using TombLib;
using TombLib.LevelData;
using TombLib.Utils;
using TombLib.Wad.Catalog;

namespace TombEditor.Tests.RoomStructureUndo;

/// <summary>
/// A small level for the structure undo tests: three rooms in a row, connected by wall portals, and a fourth room
/// without portals. Room 1 holds a camera with script ID 7, a light and a trigger; room 0 and room 3 hold a trigger that
/// points to the camera (room 3 is reachable only through that trigger); room 2 holds a camera with script ID 9.
/// </summary>
internal sealed class RoomStructureScenario : IDisposable
{
    private const short RoomSize = Room.DefaultRoomDimensions;

    private static bool s_catalogsLoaded;

    public RoomStructureScenario(TRVersion.Game game = TRVersion.Game.TRNG)
    {
        // The merge operation asks the engine catalog for the maximum room size and shows a dialog if it is unknown.
        if (!s_catalogsLoaded)
        {
            TrCatalog.LoadCatalog(Path.Combine(AppContext.BaseDirectory, "Catalogs", "Engines"));
            s_catalogsLoaded = true;
        }

        var level = Level.CreateSimpleLevel(game);
        Level = level;
        Editor = new Editor(new ImmediateSynchronizationContext(), new Configuration(), level);

        Room0 = level.Rooms[0];
        Room1 = AddRoom(1, RoomSize - 2);
        Room2 = AddRoom(2, 2 * (RoomSize - 2));
        Room3 = AddRoom(3, 0, 40);

        Room0.AddObject(level, new PortalInstance(new RectangleInt2(RoomSize - 1, 1, RoomSize - 1, RoomSize - 2), PortalDirection.WallPositiveX, Room1));
        Room1.AddObject(level, new PortalInstance(new RectangleInt2(RoomSize - 1, 1, RoomSize - 1, RoomSize - 2), PortalDirection.WallPositiveX, Room2));

        Camera = new CameraInstance { Position = new Vector3(3072.0f, 0.0f, 3072.0f) };
        Room1.AddObject(level, Camera);
        Camera.ScriptId = 7;

        Light = new LightInstance(LightType.Point) { Position = new Vector3(5120.0f, 512.0f, 5120.0f) };
        Room1.AddObject(level, Light);

        FarCamera = new CameraInstance { Position = new Vector3(2048.0f, 0.0f, 2048.0f) };
        Room2.AddObject(level, FarCamera);
        FarCamera.ScriptId = 9;

        TriggerInRoom0 = new TriggerInstance(new RectangleInt2(5, 5, 5, 5)) { TargetType = TriggerTargetType.Camera, Target = Camera };
        Room0.AddObject(level, TriggerInRoom0);

        TriggerInRoom1 = new TriggerInstance(new RectangleInt2(8, 8, 11, 10)) { TargetType = TriggerTargetType.Camera, Target = Camera };
        Room1.AddObject(level, TriggerInRoom1);

        TriggerInRoom3 = new TriggerInstance(new RectangleInt2(3, 3, 3, 3)) { TargetType = TriggerTargetType.Camera, Target = Camera };
        Room3.AddObject(level, TriggerInRoom3);

        Editor.SelectedRooms = [Room1];
    }

    public Editor Editor { get; }

    public Level Level { get; }

    public Room Room0 { get; }

    public Room Room1 { get; }

    public Room Room2 { get; }

    public Room Room3 { get; }

    public CameraInstance Camera { get; }

    public CameraInstance FarCamera { get; }

    public LightInstance Light { get; }

    public TriggerInstance TriggerInRoom0 { get; }

    public TriggerInstance TriggerInRoom1 { get; }

    public TriggerInstance TriggerInRoom3 { get; }

    public string Fingerprint => LevelFingerprint.Of(Level);

    public void Dispose() => Editor.Dispose();

    /// <summary>
    /// Runs the operation, then checks undo, redo and undo again: the fingerprints match before and after, the
    /// room slots hold the same room instances as before, and the operation pushed exactly one undo entry.
    /// </summary>
    public void AssertRoundTrip(Action operation)
    {
        var before = Fingerprint;
        var slotsBefore = (Room?[])Level.Rooms.Clone();

        operation();

        var after = Fingerprint;
        Assert.AreNotEqual(before, after, "The operation did not change the level.");
        Assert.IsTrue(Editor.UndoManager.UndoPossible, "The operation pushed no undo entry.");

        for (int round = 0; round < 2; round++)
        {
            Editor.UndoManager.Undo();
            Assert.AreEqual(before, Fingerprint, $"Undo (round {round + 1}) did not restore the level.");
            AssertSlots(slotsBefore);
            Assert.IsFalse(Editor.UndoManager.UndoPossible, "The operation pushed more than one undo entry.");
            Assert.IsTrue(Editor.UndoManager.RedoPossible);

            Editor.UndoManager.Redo();
            Assert.AreEqual(after, Fingerprint, $"Redo (round {round + 1}) did not repeat the operation.");
        }
    }

    /// <summary>
    /// Gives the room a flip room that holds no triggers, so that the flip room is reachable only through its portals.
    /// The undo stack is empty afterwards.
    /// </summary>
    public Room AddFlipRoomWithoutTriggers(Room room, short group = 1)
    {
        EditorActions.AlternateRoomEnable(room, group);

        var flip = room.AlternateRoom ?? throw new InvalidOperationException("The flip room was not created.");

        foreach (var trigger in flip.Triggers.ToList())
            flip.RemoveObjectAndSingularPortalAndKeepAlive(Level, trigger);

        Editor.UndoManager.ClearAll();
        return flip;
    }

    /// <summary>
    /// Adds an object-less room without portals in a free slot and returns it. It stands for a room that arrives through a
    /// step with no undo of its own, such as a paste.
    /// </summary>
    public Room AddForeignRoom(int slot, string name = "Pasted")
    {
        var room = new Room(Level, 5, 5, Vector3.Zero, name) { Position = new VectorInt3(100, 0, 100) };
        Level.Rooms[slot] = room;
        return room;
    }

    /// <summary>
    /// The structure undo instance on top of the undo stack. The stack has no public peek, so this reads its private fields.
    /// </summary>
    public RoomStructureUndoInstance PeekUndoInstance()
    {
        var flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var stack = typeof(UndoManager).GetField("_undoStack", flags)?.GetValue(Editor.UndoManager)
            ?? throw new InvalidOperationException("The undo stack field was not found.");
        var items = (List<UndoRedoInstance>[]?)stack.GetType().GetField("items", flags)?.GetValue(stack)
            ?? throw new InvalidOperationException("The undo stack items were not found.");
        var top = (int?)stack.GetType().GetField("top", flags)?.GetValue(stack)
            ?? throw new InvalidOperationException("The undo stack top was not found.");

        return items[top].OfType<RoomStructureUndoInstance>().Single();
    }

    public void AssertSlots(Room?[] expected)
    {
        for (int index = 0; index < expected.Length; index++)
            Assert.AreSame(expected[index], Level.Rooms[index], $"Slot {index} holds another room instance.");
    }

    private Room AddRoom(int index, int sectorX, int sectorZ = 0)
    {
        var room = new Room(Level, RoomSize, RoomSize, Vector3.Zero, $"Room {index}") { Position = new VectorInt3(sectorX, 0, sectorZ) };
        Level.Rooms[index] = room;
        return room;
    }

    private sealed class ImmediateSynchronizationContext : SynchronizationContext
    {
        public override void Send(SendOrPostCallback callback, object? state)
            => callback(state);
    }
}
