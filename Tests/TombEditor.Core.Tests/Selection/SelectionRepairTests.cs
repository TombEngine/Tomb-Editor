using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.DependencyInjection;
using System.Numerics;
using TestSupport;
using TombEditor.Composition;
using TombEditor.Documents;
using TombEditor.Picks;
using TombEditor.Selection;
using TombEditor.Sessions;
using TombEditor.Settings;
using TombEditor.Viewport;
using TombLib.LevelData;

namespace TombEditor.Tests.Selection;

/// <summary>
/// The repair of the selection of a level session: rooms that left the level leave the selected rooms, with the camera framing the new selected room when the selected room
/// left, and a removed object leaves the selection and then the bookmark, all before any other recipient hears of the change.
/// </summary>
[TestClass]
public sealed class SelectionRepairTests
{
    [TestMethod]
    public void RoomsThatLeftTheLevelLeaveTheSelection_AndTheCameraFramesTheNewSelectedRoom_BeforeAnyOtherRecipientHearsOfTheChange()
    {
        using var rig = new Rig();
        Room first = rig.Level.Rooms[0];
        Room second = rig.Level.Rooms[1];
        Room third = rig.Level.Rooms[2];
        var sink = new SinkInstance();
        var heard = new List<string>();

        second.AddObject(rig.Level, sink);
        rig.Selection.SelectRooms([second, first, third]);
        rig.Selection.SelectObject(sink);
        rig.Messenger.Register<List<string>, RoomListChangedMessage>(heard, (log, _) =>
            log.Add($"{rig.Selection.Rooms.Count} rooms, object {rig.Selection.Object is not null}, {string.Join(", ", rig.View.Requests)}"));

        rig.Level.Rooms[1] = null;
        rig.Document.Announce(new RoomListChangedMessage());

        CollectionAssert.AreEqual(new[] { first, third }, rig.Selection.Rooms.ToArray());
        Assert.IsNull(rig.Selection.Object);
        CollectionAssert.AreEqual(new[] { "2 rooms, object False, reset True" }, heard);
    }

    [TestMethod]
    public void TheCameraStaysWhenTheSelectedRoomStays_AndWithNoSelectedRoomLeftTheLevelOpensItsStartRoom()
    {
        using var rig = new Rig();
        Room first = rig.Level.Rooms[0];
        Room third = rig.Level.Rooms[2];

        rig.Selection.SelectRooms([first, third]);
        rig.Level.Rooms[2] = null;
        rig.Document.Announce(new RoomListChangedMessage());

        CollectionAssert.AreEqual(new[] { first }, rig.Selection.Rooms.ToArray());

        rig.Selection.SelectRooms([rig.Level.Rooms[1]]);
        rig.Level.Rooms[1] = null;
        rig.Document.Announce(new RoomListChangedMessage());

        Assert.AreSame(first, rig.Selection.Room);
        Assert.AreEqual(0, rig.View.Requests.Count, "Neither a selected room that stays nor the start room moves the camera.");
    }

    [TestMethod]
    public void ARemovedObjectLeavesTheSelectionAndThenTheBookmark_BeforeAnyOtherRecipientHearsOfTheRemoval()
    {
        using var rig = new Rig();
        Room room = rig.Level.Rooms[0];
        var sink = new SinkInstance();
        var heard = new List<string>();

        room.AddObject(rig.Level, sink);
        rig.Selection.SelectObject(sink);
        rig.Picks.SetBookmark(sink);
        rig.Messenger.Register<List<string>, ObjectSelectionChangedMessage>(heard, static (log, _) => log.Add("selection"));
        rig.Messenger.Register<List<string>, BookmarkChangedMessage>(heard, static (log, _) => log.Add("bookmark"));
        rig.Messenger.Register<List<string>, ObjectChangedMessage>(heard, static (log, message) => log.Add(message.ChangeType.ToString()));

        rig.Document.Announce(new ObjectChangedMessage(room, sink, ObjectChangeType.Change));
        room.RemoveObject(rig.Level, sink);
        rig.Document.Announce(new ObjectChangedMessage(room, sink, ObjectChangeType.Remove));

        CollectionAssert.AreEqual(new[] { "Change", "selection", "bookmark", "Remove" }, heard);
        Assert.IsNull(rig.Selection.Object);
        Assert.IsNull(rig.Picks.Bookmark);
    }

    // A level of three rooms, opened through the host, whose repair is started as the editor starts it, with a 3D view attached to the camera requests.
    private sealed class Rig : IDisposable
    {
        private readonly TombEditorSettingsHost _settingsHost = TombEditorSettingsHost.CreateInMemory();
        private readonly ServiceProvider _services;
        private readonly IDisposable _attachment;

        public Rig()
        {
            var services = new ServiceCollection();

            services.AddSingleton(_settingsHost.Settings);
            _services = services.AddTombEditorMessenger().AddTombEditorNotifications().AddLevelSessionServices().AddTombEditorModes().AddTombEditorViewport()
                .AddTombEditorLighting().AddTombEditorDocuments().AddTombEditorSelectionRepair()
                .BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });
            _attachment = _services.GetRequiredService<CameraRequests>().Attach(View);

            Level = Level.CreateSimpleLevel();

            for (int i = 1; i < 3; i++)
                Level.Rooms[i] = new Room(Level, Room.DefaultRoomDimensions, Room.DefaultRoomDimensions, Vector3.One, $"Room {i}");

            Session = _services.GetRequiredService<ILevelSessionHost>().Open(Level);
            _ = Session.Services.GetRequiredService<SelectionRepair>();
        }

        public Level Level { get; }

        public LevelSession Session { get; }

        public RecordingCameraView View { get; } = new();

        public IMessenger Messenger
            => _services.GetRequiredService<IMessenger>();

        public ISelectionService Selection
            => Session.Services.GetRequiredService<ISelectionService>();

        public IPickService Picks
            => Session.Services.GetRequiredService<IPickService>();

        public ILevelDocument Document
            => Session.Services.GetRequiredService<ILevelDocument>();

        public void Dispose()
        {
            _attachment.Dispose();
            _services.Dispose();
            _settingsHost.Dispose();
        }
    }
}
