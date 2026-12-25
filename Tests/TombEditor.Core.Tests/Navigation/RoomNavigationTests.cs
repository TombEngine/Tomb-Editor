using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.DependencyInjection;
using System.Numerics;
using TestSupport;
using TombEditor.Composition;
using TombEditor.Navigation;
using TombEditor.Selection;
using TombEditor.Sessions;
using TombEditor.Settings;
using TombEditor.Viewport;
using TombLib;
using TombLib.LevelData;

namespace TombEditor.Tests.Navigation;

/// <summary>
/// The way to rooms and objects of a level: what is selected and in which order it is announced, and when the camera of the 3D view frames the room.
/// </summary>
[TestClass]
public sealed class RoomNavigationTests
{
    private static readonly SectorSelection s_area = new() { Start = new VectorInt2(1, 1), End = new VectorInt2(3, 2) };

    [TestMethod]
    public void ARoomIsSelectedWithoutSectors_WhichAreClearedFirst_AndFramedWhenTheSettingsSaySo()
    {
        using var rig = new Rig();
        var heard = new List<string>();
        var view = new object();

        rig.Messenger.Register<object, SectorSelectionChangedMessage>(view, (_, _) => heard.Add("sectors"));
        rig.Messenger.Register<object, RoomSelectionChangedMessage>(view, (_, _) => heard.Add("rooms " + rig.View.Requests.Count));
        rig.FrameRooms(false);
        rig.Selection.SelectSectors(s_area);
        heard.Clear();

        rig.Navigation.SelectRoom(rig.Rooms[1]);

        CollectionAssert.AreEqual(new[] { "sectors", "rooms 0" }, heard);
        CollectionAssert.AreEqual(new[] { rig.Rooms[1] }, rig.Selection.Rooms.ToArray());
        Assert.AreEqual(SectorSelection.None, rig.Selection.Sectors);
        Assert.AreEqual(0, rig.View.Requests.Count);

        rig.FrameRooms(true);
        rig.Navigation.SelectRoom(rig.Rooms[2]);

        Assert.AreEqual(1, rig.View.Requests.Count);
    }

    [TestMethod]
    public void TheRoomThatIsSelectedFirstAlready_KeepsTheOtherRoomsAndTheSectors()
    {
        using var rig = new Rig();

        rig.FrameRooms(true);
        rig.Selection.SelectRooms([rig.Rooms[1], rig.Rooms[2]]);
        rig.Selection.SelectSectors(s_area);

        rig.Navigation.SelectRoom(rig.Rooms[1]);

        CollectionAssert.AreEqual(new[] { rig.Rooms[1], rig.Rooms[2] }, rig.Selection.Rooms.ToArray());
        Assert.AreEqual(s_area, rig.Selection.Sectors);
        Assert.AreEqual(0, rig.View.Requests.Count);
    }

    [TestMethod]
    public void SeveralRoomsAreSelectedInTheirOrder_OrWithTheFirstRoomKeptFirst_AndNoRoomsKeepTheSelection()
    {
        using var rig = new Rig();

        rig.FrameRooms(true);
        rig.Navigation.SelectRooms([rig.Rooms[2], rig.Rooms[1]]);

        CollectionAssert.AreEqual(new[] { rig.Rooms[2], rig.Rooms[1] }, rig.Selection.Rooms.ToArray());

        rig.Navigation.SelectRooms(rig.Rooms, keepRoomFirst: true);

        CollectionAssert.AreEqual(new[] { rig.Rooms[2], rig.Rooms[0], rig.Rooms[1] }, rig.Selection.Rooms.ToArray());

        rig.Navigation.SelectRooms([]);

        Assert.AreEqual(3, rig.Selection.Rooms.Count);
        Assert.AreEqual(0, rig.View.Requests.Count, "The camera stays where it is.");
    }

    [TestMethod]
    public void RoomsAreFramedOnlyWhenAnotherRoomComesFirst_WhateverTheSettingsSay()
    {
        using var rig = new Rig();

        rig.FrameRooms(false);
        rig.Navigation.SelectRoomsAndResetCamera([rig.Rooms[0], rig.Rooms[1]]);

        Assert.AreEqual(0, rig.View.Requests.Count);

        rig.Navigation.SelectRoomsAndResetCamera([rig.Rooms[1], rig.Rooms[0]]);

        Assert.AreEqual(1, rig.View.Requests.Count);
        Assert.AreSame(rig.Rooms[1], rig.Selection.Room);
    }

    [TestMethod]
    public void AnObjectIsSelectedInItsRoom_AndTheRoomsStayWhenItsRoomIsOneOfThem()
    {
        using var rig = new Rig();
        var sink = new SinkInstance();

        rig.Rooms[1].AddObject(rig.Level, sink);
        rig.Navigation.ShowObject(sink);

        Assert.AreSame(rig.Rooms[1], rig.Selection.Room);
        Assert.AreSame(sink, rig.Selection.Object);

        rig.Selection.SelectRooms([rig.Rooms[0], rig.Rooms[1]]);
        rig.Selection.SelectObject(null);
        rig.Navigation.ShowObject(sink);

        CollectionAssert.AreEqual(new[] { rig.Rooms[0], rig.Rooms[1] }, rig.Selection.Rooms.ToArray());
        Assert.AreSame(sink, rig.Selection.Object);
    }

    // A level of three rooms in a session of the registrations of the editor, with a 3D view attached to the camera requests.
    private sealed class Rig : IDisposable
    {
        private readonly TombEditorSettingsHost _settingsHost = TombEditorSettingsHost.CreateInMemory();
        private readonly ServiceProvider _services;
        private readonly LevelSession _session;

        public Rig()
        {
            var services = new ServiceCollection();

            services.AddSingleton(_settingsHost.Settings);
            _services = services.AddTombEditorMessenger().AddTombEditorNotifications().AddLevelSessionServices().AddTombEditorModes().AddTombEditorViewport().AddTombEditorRoomNavigation()
                .BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });
            _ = _services.GetRequiredService<CameraRequests>().Attach(View);

            for (int i = 1; i < 3; i++)
                Level.Rooms[i] = new Room(Level, Room.DefaultRoomDimensions, Room.DefaultRoomDimensions, Vector3.One, $"Room {i}");

            _session = _services.GetRequiredService<ILevelSessionHost>().Open(Level);
        }

        public Level Level { get; } = Level.CreateSimpleLevel();

        public Room[] Rooms => [.. Level.ExistingRooms];

        public RecordingCameraView View { get; } = new();

        public IMessenger Messenger => _services.GetRequiredService<IMessenger>();

        public ISelectionService Selection => _session.Services.GetRequiredService<ISelectionService>();

        public RoomNavigation Navigation => _session.Services.GetRequiredService<RoomNavigation>();

        public void FrameRooms(bool frame)
            => _ = _settingsHost.Settings.SetAsync(ViewportSettings.ResetCameraOnRoomSwitch, frame).Result;

        public void Dispose()
        {
            _services.Dispose();
            _settingsHost.Dispose();
        }
    }
}
