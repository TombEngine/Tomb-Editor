using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.DependencyInjection;
using System.Numerics;
using TombEditor.Composition;
using TombEditor.Lighting;
using TombEditor.Modes;
using TombEditor.Sessions;
using TombEditor.Settings;
using TombLib.LevelData;
using TombLib.LevelData.AddedFaces;
using TombLib.LevelData.SectorEnums;

namespace TombEditor.Tests.Lighting;

/// <summary>
/// The lighting of the rooms of a level session: a change is lit at once in the lighting mode and marked as outdated in the other modes, a relight lights whatever the mode,
/// a switch to the lighting mode lights what waits for it before the views hear of the switch, a change of the preview quality updates every room, each lit room is announced once and in its order, and a
/// lighting whose session ended does nothing.
/// </summary>
[TestClass]
public sealed class LevelLightingServiceTests
{
    [TestMethod]
    public void OutsideTheLightingMode_AChangeMarksTheRoomsAsOutdated_AndAnnouncesNothing()
    {
        using var rig = new Rig();
        Room room = rig.Level.Rooms[0];
        Room other = rig.AddLitRoom();

        room.RebuildLighting(highQualityLighting: false);
        rig.Lighting.UpdateRoom(room);

        Assert.IsTrue(room.PendingRelight);
        Assert.IsFalse(other.PendingRelight);

        room.RebuildLighting(highQualityLighting: false);
        rig.Lighting.UpdateRooms([room, other]);

        Assert.IsTrue(room.PendingRelight);
        Assert.IsTrue(other.PendingRelight);
        Assert.AreEqual(0, rig.Announced.Count);
    }

    [TestMethod]
    public void InTheLightingMode_AChangeLightsEachRoomOnce_AndAnnouncesTheRoomsInTheirOrder()
    {
        using var rig = new Rig();
        Room room = rig.Level.Rooms[0];
        Room other = rig.AddLitRoom();

        rig.Modes.SwitchMode(EditorMode.Lighting);
        rig.Announced.Clear();
        room.InvalidateLighting();
        other.InvalidateLighting();
        rig.Lighting.UpdateRooms([other, room, other]);

        Assert.IsFalse(room.PendingRelight);
        Assert.IsFalse(other.PendingRelight);
        Assert.AreEqual(1, rig.Announced.Count);
        CollectionAssert.AreEqual(new[] { other, room }, rig.Announced[0].Rooms.ToArray());

        room.InvalidateLighting();
        rig.Lighting.UpdateRoom(room);

        Assert.IsFalse(room.PendingRelight);
        Assert.AreEqual(2, rig.Announced.Count);
        CollectionAssert.AreEqual(new[] { room }, rig.Announced[1].Rooms.ToArray());
    }

    [TestMethod]
    public void ASwitchToTheLightingModeLightsOnlyTheRoomsThatWaitForIt_BeforeTheViewsHearOfTheSwitch()
    {
        using var rig = new Rig();
        Room room = rig.Level.Rooms[0];
        Room pending = rig.AddLitRoom();
        var view = new object();
        var pendingWhenAViewHeardTheSwitch = new List<bool>();

        room.RebuildLighting(highQualityLighting: false);
        pending.InvalidateLighting();
        rig.Messenger.Register<object, ModeChangedMessage>(view, (_, _) => pendingWhenAViewHeardTheSwitch.Add(pending.PendingRelight));
        rig.Modes.SwitchMode(EditorMode.FaceEdit);
        rig.Modes.SwitchMode(EditorMode.Lighting);

        CollectionAssert.AreEqual(new[] { true, false }, pendingWhenAViewHeardTheSwitch, "Another mode lights nothing.");
        Assert.AreEqual(1, rig.Announced.Count);
        CollectionAssert.AreEqual(new[] { pending }, rig.Announced[0].Rooms.ToArray());

        rig.Modes.SwitchMode(EditorMode.Geometry);
        rig.Modes.SwitchMode(EditorMode.Lighting);

        Assert.AreEqual(1, rig.Announced.Count, "Nothing waits any more.");
    }

    [TestMethod]
    public void AChangeOfThePreviewQualityUpdatesEveryRoom_OnlyWhenItDiffersFromTheQualityThatTheRoomsWereLitAt()
    {
        using var rig = new Rig();
        Room room = rig.Level.Rooms[0];
        Room other = rig.AddLitRoom();

        room.RebuildLighting(highQualityLighting: false);
        rig.Lighting.FollowPreviewQuality();

        Assert.IsFalse(room.PendingRelight, "The quality is the one that the session started with.");

        rig.SetHighQualityPreview(true);
        rig.Lighting.FollowPreviewQuality();

        Assert.IsTrue(room.PendingRelight);
        Assert.IsTrue(other.PendingRelight);
        Assert.AreEqual(0, rig.Announced.Count);

        rig.Modes.SwitchMode(EditorMode.Lighting);
        rig.Lighting.FollowPreviewQuality();

        Assert.AreEqual(1, rig.Announced.Count, "The quality was followed already.");

        rig.SetHighQualityPreview(false);
        rig.Lighting.FollowPreviewQuality();

        Assert.IsFalse(room.PendingRelight);
        Assert.AreEqual(2, rig.Announced.Count);
        CollectionAssert.AreEquivalent(new[] { room, other }, rig.Announced[1].Rooms.ToArray());
    }

    // Extensions read a level room by room, and each room needs the light of those beside it.
    [TestMethod]
    public void TheLightOfAWaitingRoomIsCalculatedOnce_UntilTheRoomIsOutdatedAgain()
    {
        using var rig = new Rig();
        Room room = rig.Level.Rooms[0];
        var light = new LightInstance(LightType.Point) { Position = new Vector3(5 * 1024, 1024, 5 * 1024), Quality = LightQuality.High, Intensity = 1, InnerRange = 1, OuterRange = 5 };

        room.Sectors[4, 4].Floor.SetHeight(768);
        room.Rebuild(relight: false);
        AssertIsNew(null);

        Action[] changes =
        [
            () => room.AddObject(rig.Level, light),
            () =>
            {
                light.Color = new Vector3(0.5f, 1, 2);
                rig.Lighting.UpdateRoom(room);
            },
            () =>
            {
                room.Properties.AmbientLight = new Vector3(0.1f, 0.2f, 0.3f);
                rig.Lighting.UpdateRooms([room]);
            },
            () =>
            {
                room.Sectors[6, 6].Floor.SetHeight(512);
                room.Rebuild(relight: false);
            },
            () => rig.SetHighQualityPreview(true),
            () => room.RemoveObject(rig.Level, light)
        ];

        foreach (Action change in changes)
        {
            IReadOnlyList<Vector3> old = rig.Lighting.GetLight(room);

            change();
            AssertIsNew(old);
        }

        rig.Modes.SwitchMode(EditorMode.Lighting);
        Assert.AreSame(room.Drawn.Colors, rig.Lighting.GetLight(room));

        void AssertIsNew(IReadOnlyList<Vector3>? old)
        {
            var expected = new Vector3[room.Drawn.Positions.Count];
            IReadOnlyList<Vector3> read = rig.Lighting.GetLight(room);

            room.RoomLight.CalculateVertexColors(room, rig.IsHighQualityPreview, expected);
            CollectionAssert.AreEqual(expected, read.ToArray());
            Assert.IsFalse(old is not null && old.SequenceEqual(read), "The change is seen.");
            Assert.AreSame(read, rig.Lighting.GetLight(room), "Nothing changed since.");
            Assert.IsTrue(room.PendingRelight);
        }
    }

    [TestMethod]
    public void TheAddedFacesOfAWaitingRoom_HaveTheLightThatItGetsLater()
    {
        using var rig = new Rig();
        Room room = rig.Level.Rooms[0];

        Assert.AreEqual(0, rig.Lighting.GetAddedLight(room).Count);

        room.Sectors[4, 4].Looks.AddFaces(new AddedFaceGroup("test.test", new AddedFaceTarget(SectorFace.Floor), [new(0, 0), new(0, 1024), new(1024, 1024), new(500, 400) { OffsetY = 300 }], [new(0, 1, 3), new(1, 2, 3)]));
        room.Rebuild(relight: false);
        room.AddObject(rig.Level, new LightInstance(LightType.Point) { Position = new Vector3(5 * 1024, 1024, 5 * 1024), Intensity = 1, InnerRange = 1, OuterRange = 5 });

        Vector3[] held = [.. room.Added!.Colors];
        IReadOnlyList<Vector3> read = rig.Lighting.GetAddedLight(room);

        CollectionAssert.AreEqual(held, room.Added.Colors.ToArray(), "The room stays as it is.");
        CollectionAssert.AreNotEqual(held, read.ToArray());
        Assert.AreSame(read, rig.Lighting.GetAddedLight(room), "Nothing changed since.");
        Assert.IsTrue(room.PendingRelight);

        rig.Modes.SwitchMode(EditorMode.Lighting);
        CollectionAssert.AreEqual(room.Added.Colors.ToArray(), read.ToArray());
        Assert.AreSame(room.Added.Colors, rig.Lighting.GetAddedLight(room));
    }

    [TestMethod]
    public void ChosenRooms_AreLitInEveryMode_InTheQualityThatIsAskedFor()
    {
        using var rig = new Rig();
        Room room = rig.Level.Rooms[0];
        Room other = rig.AddLitRoom();

        // A wall throws a shadow, whose edge the best quality smooths.
        room.Sectors[4, 4].Floor.SetHeight(1536);
        room.Sectors[4, 5].Floor.SetHeight(1536);
        room.AddObject(rig.Level, new LightInstance(LightType.Point) { Position = new Vector3(2.3f * 1024, 1100, 3.1f * 1024), Intensity = 1, InnerRange = 1, OuterRange = 9, Quality = LightQuality.High });
        room.Rebuild(relight: false);
        other.InvalidateLighting();

        rig.Lighting.LightRooms([room, room], inBestQuality: false);

        Vector3[] usual = [.. room.Drawn.Colors];

        Assert.AreEqual((false, true), (room.PendingRelight, other.PendingRelight));
        CollectionAssert.AreEqual(new[] { room }, rig.Announced.Single().Rooms.ToArray());

        rig.Lighting.LightRooms([room], inBestQuality: true);

        Vector3[] best = [.. room.Drawn.Colors];

        CollectionAssert.AreNotEqual(usual, best);
        Assert.IsFalse(rig.IsHighQualityPreview);
        room.RebuildLighting(highQualityLighting: true);
        CollectionAssert.AreEqual(room.Drawn.Colors.ToArray(), best);

        rig.Lighting.LightRooms([room], inBestQuality: false);
        CollectionAssert.AreEqual(usual, room.Drawn.Colors.ToArray());

        rig.Announced.Clear();
        rig.Lighting.LightRooms([], inBestQuality: true);
        Assert.AreEqual(0, rig.Announced.Count);
    }

    [TestMethod]
    public void ALightingWhoseSessionEndedChangesNoRoom_AndAnnouncesNothing()
    {
        using var rig = new Rig();
        Room room = rig.Level.Rooms[0];
        ILevelLighting ended = rig.Lighting;

        _ = rig.Host.Open(Level.CreateSimpleLevel());
        rig.Modes.SwitchMode(EditorMode.Lighting);
        room.InvalidateLighting();

        ended.UpdateRoom(room);
        ended.UpdateRooms([room]);
        ended.LightRooms([room], inBestQuality: true);
        rig.Modes.SwitchMode(EditorMode.Geometry);
        rig.Modes.SwitchMode(EditorMode.Lighting);

        Assert.IsTrue(room.PendingRelight);
        Assert.AreEqual(0, rig.Announced.Count);
        Assert.AreNotSame(ended, rig.Lighting);
    }

    // The lighting as the program registers it, over settings in memory and the level session host (scope and build validation on), with a level open.
    private sealed class Rig : IDisposable
    {
        private readonly TombEditorSettingsHost _settingsHost = TombEditorSettingsHost.CreateInMemory();
        private readonly ServiceProvider _services;

        public Rig()
        {
            var services = new ServiceCollection();

            services.AddSingleton(_settingsHost.Settings);
            _services = services.AddTombEditorMessenger().AddTombEditorNotifications().AddLevelSessionServices().AddTombEditorModes().AddTombEditorLighting()
                .BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });
            Host = _services.GetRequiredService<ILevelSessionHost>();
            Modes = _services.GetRequiredService<IModeService>();
            _services.GetRequiredService<IMessenger>().Register<List<RoomsRelitMessage>, RoomsRelitMessage>(Announced, static (log, message) => log.Add(message));
            _ = Host.Open(Level.CreateSimpleLevel());
        }

        public ILevelSessionHost Host { get; }

        public IModeService Modes { get; }

        public IMessenger Messenger
            => _services.GetRequiredService<IMessenger>();

        public List<RoomsRelitMessage> Announced { get; } = [];

        public Level Level
            => Host.Current!.Level;

        public ILevelLighting Lighting
            => Host.Current!.Services.GetRequiredService<ILevelLighting>();

        // Adds a second room to the level, with its lighting up to date.
        public Room AddLitRoom()
        {
            var room = new Room(Level, Room.DefaultRoomDimensions, Room.DefaultRoomDimensions, Vector3.One, "Other");

            Level.Rooms[1] = room;
            room.RebuildLighting(highQualityLighting: false);

            return room;
        }

        public bool IsHighQualityPreview
            => _settingsHost.Settings.Get(ViewportSettings.HighQualityLightPreview);

        public void SetHighQualityPreview(bool value)
            => _ = _settingsHost.Settings.SetAsync(ViewportSettings.HighQualityLightPreview, value).Result;

        public void Dispose()
        {
            _services.Dispose();
            _settingsHost.Dispose();
        }
    }
}
