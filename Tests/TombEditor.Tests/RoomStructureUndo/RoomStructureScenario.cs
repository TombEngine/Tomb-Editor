using System.IO;
using System.Numerics;
using TombLib;
using TombLib.LevelData;
using TombLib.Wad.Catalog;

namespace TombEditor.Tests.RoomStructureUndo;

/// <summary>
/// A small level for the structure undo tests: three rooms in a row, connected by wall portals. Room 1 holds a camera
/// with script ID 7, a light and a trigger; room 0 holds a trigger that points to the camera; room 2 holds a camera with script ID 9.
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

        Editor.SelectedRooms = [Room1];
    }

    public Editor Editor { get; }

    public Level Level { get; }

    public Room Room0 { get; }

    public Room Room1 { get; }

    public Room Room2 { get; }

    public CameraInstance Camera { get; }

    public CameraInstance FarCamera { get; }

    public LightInstance Light { get; }

    public TriggerInstance TriggerInRoom0 { get; }

    public TriggerInstance TriggerInRoom1 { get; }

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

    public void AssertSlots(Room?[] expected)
    {
        for (int index = 0; index < expected.Length; index++)
            Assert.AreSame(expected[index], Level.Rooms[index], $"Slot {index} holds another room instance.");
    }

    private Room AddRoom(int index, int sectorX)
    {
        var room = new Room(Level, RoomSize, RoomSize, Vector3.Zero, $"Room {index}") { Position = new VectorInt3(sectorX, 0, 0) };
        Level.Rooms[index] = room;
        return room;
    }

    private sealed class ImmediateSynchronizationContext : SynchronizationContext
    {
        public override void Send(SendOrPostCallback callback, object? state)
            => callback(state);
    }
}
