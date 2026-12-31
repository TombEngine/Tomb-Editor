using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.DependencyInjection;
using TombEditor.Documents;
using TombEditor.Modes;
using TombEditor.Selection;
using TombEditor.Sessions;
using TombEditor.Tests.Infrastructure;
using TombEditor.Viewport;
using TombLib.LevelData;

namespace TombEditor.Tests.Documents;

/// <summary>
/// The opener of levels, the one path that replaces the level: the action ends while the old level is open, the new level is announced after the old session ended, then what it
/// brings, part by part; the new level is marked as saved after the announcements whatever their recipients marked, the level that is open already is left as it is, and a level
/// without rooms gets one.
/// </summary>
[TestClass]
public sealed class LevelOpenerTests
{
    [TestMethod]
    public void TheActionEndsWhileTheOldLevelIsOpen_ThenTheNewLevelIsAnnouncedAfterTheOldSessionEnded()
    {
        using var rig = new DocumentsRig();
        LevelSession previous = rig.Host.Current!;
        Room previousRoom = rig.Selection.Room!;
        var place = new EditorActionPlace(false, static (_, _) => new SinkInstance());
        Level? levelWhenActionEnded = null;
        bool? previousEndedWhenAnnounced = null;
        Room? roomWhenAnnounced = null;
        Level level = Level.CreateSimpleLevel();

        rig.Modes.SetAction(place);
        rig.Messenger.Register<DocumentsRig, ActionChangedMessage>(rig, (_, _) => levelWhenActionEnded = rig.Host.Current!.Level);
        rig.Messenger.Register<DocumentsRig, LevelOpenedMessage>(rig, (_, _) =>
        {
            previousEndedWhenAnnounced = previous.IsClosed;
            roomWhenAnnounced = rig.Selection.Room;
        });

        List<object> messages = rig.RecordAll();
        LevelSession session = rig.Opener.Open(level);

        Assert.AreEqual(new ActionChangedMessage(place, null), messages[0]);

        var opened = (LevelOpenedMessage)messages[1];

        Assert.AreSame(previous.Level, opened.PreviousLevel);
        CollectionAssert.AreEqual(new[] { previousRoom }, opened.PreviousRooms.ToArray());
        Assert.AreSame(session, opened.Session);
        Assert.AreSame(session, rig.Host.Current);
        Assert.AreSame(level, session.Level);
        Assert.AreSame(previous.Level, levelWhenActionEnded, "The subscribers of the action still see the old level.");
        Assert.IsTrue(previousEndedWhenAnnounced);
        Assert.AreSame(level.Rooms[0], roomWhenAnnounced, "Who reads the selected room when the level is announced reads the one of the new level.");
        Assert.IsNull(rig.Modes.Action);
    }

    [TestMethod]
    public void AfterTheLevel_TheRoomTheCameraAndTheResourcesAreAnnounced_AndTheLevelEndsSaved()
    {
        using var rig = new DocumentsRig();
        Room previousRoom = rig.Selection.Room!;
        Level level = Level.CreateSimpleLevel();
        List<object> messages = rig.RecordAll();

        _ = rig.Opener.Open(level);

        CollectionAssert.AreEqual(
            new[]
            {
                typeof(LevelOpenedMessage), typeof(RoomSelectionChangedMessage), typeof(UnsavedChangesChangedMessage), typeof(RoomListChangedMessage), typeof(CameraResetMessage),
                typeof(LoadedWadsChangedMessage), typeof(LoadedSoundCatalogsChangedMessage), typeof(LoadedTexturesChangedMessage), typeof(LoadedImportedGeometriesChangedMessage),
                typeof(LevelFileNameChangedMessage), typeof(UnsavedChangesChangedMessage)
            },
            messages.Select(static message => message.GetType()).ToArray());

        RoomSelectionChangedMessage rooms = messages.OfType<RoomSelectionChangedMessage>().Single();

        CollectionAssert.AreEqual(new[] { previousRoom }, rooms.Previous.ToArray());
        CollectionAssert.AreEqual(new[] { level.Rooms[0] }, rooms.Current.ToArray());
        Assert.AreEqual(new CameraResetMessage(NewCamera: true, Room: null), messages.OfType<CameraResetMessage>().Single());
        Assert.AreEqual(new UnsavedChangesChangedMessage(true, false), messages[^1]);
        Assert.IsFalse(
            messages.Any(static message => message is LoadedWadsChangedMessage { WatchFiles: true } or LoadedSoundCatalogsChangedMessage { WatchFiles: true }
                or LoadedTexturesChangedMessage { WatchFiles: true } or LoadedImportedGeometriesChangedMessage { WatchFiles: true }),
            "The watcher of the new level watches its files from the start.");
    }

    [TestMethod]
    public void TheNewLevelIsMarkedAsSavedAfterItIsAnnounced_EvenWhenARecipientReportedAChange()
    {
        using var rig = new DocumentsRig();

        rig.Messenger.Register<DocumentsRig, LevelOpenedMessage>(rig, static (_, message) => message.Session.Services.GetRequiredService<ILevelDocument>().MarkChanged());

        List<UnsavedChangesChangedMessage> changes = rig.Record<UnsavedChangesChangedMessage>();

        _ = rig.Opener.Open(Level.CreateSimpleLevel());

        CollectionAssert.AreEqual(new[] { new UnsavedChangesChangedMessage(false, true), new UnsavedChangesChangedMessage(true, false) }, changes);
        Assert.IsFalse(rig.Document.HasUnsavedChanges);
    }

    [TestMethod]
    public void TheLevelThatIsOpenAlready_IsLeftAsItIs()
    {
        using var rig = new DocumentsRig();
        LevelSession current = rig.Host.Current!;

        rig.Document.MarkChanged();

        List<object> messages = rig.RecordAll();

        Assert.AreSame(current, rig.Opener.Open(current.Level));
        Assert.AreEqual(0, messages.Count);
        Assert.IsTrue(rig.Document.HasUnsavedChanges);
    }

    [TestMethod]
    public void ALevelWithoutRooms_GetsAnEmptyRoom_WhichIsSelected()
    {
        using var rig = new DocumentsRig();
        var level = new Level();

        _ = rig.Opener.Open(level);

        Assert.IsNotNull(level.Rooms[0]);
        Assert.AreEqual(1, level.ExistingRooms.Count);
        Assert.AreSame(level.Rooms[0], rig.Selection.Room);
    }
}
