using CommunityToolkit.Mvvm.Messaging;
using TombEditor.Documents;
using TombEditor.Tests.Infrastructure;
using TombLib.LevelData;

namespace TombEditor.Tests.Documents;

/// <summary>
/// The change notices of a level: which message each one announces, that a group of objects is announced as its members, and that a notice about nothing is refused.
/// </summary>
[TestClass]
public sealed class LevelDocumentNoticesTests
{
    [TestMethod]
    public void AChangeOfAGroupIsAnnouncedForEachOfItsObjects_AlsoWhenAListenerEmptiesTheGroup()
    {
        using var rig = new DocumentsRig();
        Level level = rig.Document.Level;
        Room room = level.Rooms[0];
        LightInstance first = AddLight(level, room);
        LightInstance second = AddLight(level, room);
        var group = new ObjectGroup([first, second]);
        List<ObjectChangedMessage> changes = rig.Record<ObjectChangedMessage>();
        var listener = new object();

        rig.Messenger.Register<object, ObjectChangedMessage>(listener, (_, message) => group.Remove((PositionBasedObjectInstance)message.Object));

        rig.Document.AnnounceObjectChange((ObjectInstance)group, ObjectChangeType.Change, room);

        CollectionAssert.AreEqual(
            new[] { new ObjectChangedMessage(room, first, ObjectChangeType.Change), new ObjectChangedMessage(room, second, ObjectChangeType.Change) },
            changes);
    }

    [TestMethod]
    public void SeveralObjectsAreAnnouncedOneByOne_InTheirRoomsOrInTheOneThatIsGiven()
    {
        using var rig = new DocumentsRig();
        Level level = rig.Document.Level;
        Room room = level.Rooms[0];
        Room left = level.Rooms[1] = new Room(level, 5, 5, level.Settings.DefaultAmbientLight, "Left");
        LightInstance first = AddLight(level, room);
        LightInstance second = AddLight(level, left);
        List<ObjectChangedMessage> changes = rig.Record<ObjectChangedMessage>();

        rig.Document.AnnounceObjectChange([first, second], ObjectChangeType.Add);
        rig.Document.AnnounceObjectChange([first, second], ObjectChangeType.Remove, left);

        CollectionAssert.AreEqual(
            new[]
            {
                new ObjectChangedMessage(room, first, ObjectChangeType.Add),
                new ObjectChangedMessage(left, second, ObjectChangeType.Add),
                new ObjectChangedMessage(left, first, ObjectChangeType.Remove),
                new ObjectChangedMessage(left, second, ObjectChangeType.Remove)
            },
            changes);
    }

    [TestMethod]
    public void ANoticeAboutNoRoomOrNoObjectIsRefused_AndLeavesTheLevelAsItWas()
    {
        using var rig = new DocumentsRig();
        LightInstance outside = new(LightType.Point);

        _ = Assert.ThrowsException<ArgumentNullException>(() => rig.Document.AnnounceObjectChange((ObjectInstance)null!, ObjectChangeType.Add));
        _ = Assert.ThrowsException<ArgumentNullException>(() => rig.Document.AnnounceObjectChange(outside, ObjectChangeType.Add));
        _ = Assert.ThrowsException<ArgumentNullException>(() => rig.Document.AnnounceRoomPropertiesChange(null!));
        _ = Assert.ThrowsException<ArgumentNullException>(() => rig.Document.AnnounceRoomSectorPropertiesChange(null!));

        Assert.IsFalse(rig.Document.HasUnsavedChanges);
    }

    [TestMethod]
    public void EveryChangeOfALevelHasANotice()
    {
        using var rig = new DocumentsRig();
        Room room = rig.Document.Level.Rooms[0];
        var texture = new LevelTexture();
        ILevelDocument document = rig.Document;
        List<object> changes = rig.RecordEveryChange();

        document.AnnounceObjectChange(new LightInstance(LightType.Point), ObjectChangeType.Remove, room);
        document.AnnounceRoomListChange();
        document.AnnounceRoomPropertiesChange(room);
        document.AnnounceRoomSectorPropertiesChange(room);
        document.AnnounceRoomGeometryChange(room);
        document.AnnounceRoomTextureChange(room);
        document.AnnounceRoomPositionChange(room);
        document.AnnounceLoadedWadsChange();
        document.AnnounceLoadedSoundCatalogsChange(watchFiles: false);
        document.AnnounceLoadedTexturesChange(texture);
        document.AnnounceLoadedImportedGeometriesChange();
        document.AnnounceLoadedScriptsChange();
        document.AnnounceAnimatedTexturesChange();
        document.AnnounceTextureSoundsChange();
        document.AnnounceBumpmapsChange();
        document.AnnounceEventSetsChange();
        document.AnnounceMergedStaticsChange();
        document.AnnounceGameVersionChange();

        CollectionAssert.AreEqual(
            new object[]
            {
                changes[0], new RoomListChangedMessage(), new RoomPropertiesChangedMessage(room), new RoomSectorPropertiesChangedMessage(room), new RoomGeometryChangedMessage(room),
                new RoomTextureChangedMessage(room), new RoomPositionChangedMessage(room), new LoadedWadsChangedMessage(true), new LoadedSoundCatalogsChangedMessage(false),
                new LoadedTexturesChangedMessage(texture, true), new LoadedImportedGeometriesChangedMessage(true), new LoadedScriptsChangedMessage(), new AnimatedTexturesChangedMessage(),
                new TextureSoundsChangedMessage(), new BumpmapsChangedMessage(), new EventSetsChangedMessage(), new MergedStaticsChangedMessage(), new GameVersionChangedMessage()
            },
            changes);
        Assert.AreEqual(typeof(ObjectChangedMessage), changes[0].GetType());
        Assert.AreEqual(changes.Count, typeof(ILevelChange).Assembly.GetTypes().Count(static type => type.IsClass && typeof(ILevelChange).IsAssignableFrom(type)));
    }

    private static LightInstance AddLight(Level level, Room room)
    {
        var light = new LightInstance(LightType.Point);

        room.AddObject(level, light);

        return light;
    }
}
