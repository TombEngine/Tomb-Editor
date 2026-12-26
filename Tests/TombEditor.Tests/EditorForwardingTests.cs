using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.DependencyInjection;
using System.IO;
using System.Numerics;
using TestSupport;
using TombEditor.AutoSave;
using TombEditor.Composition;
using TombEditor.Documents;
using TombEditor.Events;
using TombEditor.Lighting;
using TombEditor.Modes;
using TombEditor.Notifications;
using TombEditor.Picks;
using TombEditor.Selection;
using TombEditor.Sessions;
using TombEditor.Settings;
using TombEditor.Shell;
using TombEditor.Statistics;
using TombEditor.Tests.Characterization;
using TombEditor.Tests.Infrastructure;
using TombEditor.Tests.Undo;
using TombEditor.Undo;
using TombEditor.Viewport;
using TombLib;
using TombLib.LevelData;
using TombLib.Utils;
using TombLib.Wad;
using TombLib.Workbench.Settings;

namespace TombEditor.Tests;

/// <summary>
/// The selection, the picks, the statistics, the level document and its change notices and the lighting of the rooms, which the level session holds, and the notifications,
/// the mode and tool, the state of the 3D view and the autosave, which the program holds, as the editor still shows them to its callers: the members of the editor forward to
/// the services, and the changes reach the subscribers of the legacy events as they did when the editor held them itself. The requests to the 3D view and the main window made
/// through the editor reach the attached view or window and the subscribers of their legacy events in
/// the order in which those heard them.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class EditorForwardingTests
{
    private static readonly SectorSelection s_area = new() { Start = new VectorInt2(1, 1), End = new VectorInt2(2, 3) };
    private static readonly SectorSelection s_otherArea = new() { Start = new VectorInt2(3, 3), End = new VectorInt2(3, 4) };

    [TestMethod]
    public void TheEventsOfTheEditorAreTheEventsOfTheHub_InBothDirections()
    {
        using var rig = new Rig();
        var hub = rig.Services.GetRequiredService<IEditorEvents>();
        var heardOnHub = new List<IEditorEvent>();
        var init = new Editor.InitEvent();
        var palette = new Editor.ResetPaletteEvent();

        hub.Raised += heardOnHub.Add;
        rig.Editor.RaiseEvent(init);
        hub.Raise(palette);

        CollectionAssert.AreEqual(new IEditorEvent[] { init, palette }, heardOnHub);
        CollectionAssert.AreEqual(new IEditorEvent[] { init, palette }, rig.Events.ToArray());
    }

    [TestMethod]
    public void TheSelectionSetOnTheEditorIsTheSelectionOfTheSession_AndRaisesTheLegacyEventOnce()
    {
        using var rig = new Rig();

        rig.Editor.SelectedSectors = s_area;
        rig.Editor.SelectedSectors = s_area;

        Editor.SelectedSectorsChangedEvent[] raised = [.. rig.Events.OfType<Editor.SelectedSectorsChangedEvent>()];

        Assert.AreEqual(s_area, rig.Selection.Sectors);
        Assert.AreEqual(1, raised.Length);
        Assert.AreEqual(SectorSelection.None, raised[0].Previous);
        Assert.AreEqual(s_area, raised[0].Current);
        Assert.AreEqual(LastSelectionType.Sector, rig.Editor.LastSelection);
    }

    [TestMethod]
    public void ASelectionMadeOnTheServiceReachesTheEditorAndItsLegacySubscribers()
    {
        using var rig = new Rig();

        rig.Selection.SelectSectors(s_area);

        Assert.AreEqual(s_area, rig.Editor.SelectedSectors);
        Assert.AreEqual(1, rig.Events.OfType<Editor.SelectedSectorsChangedEvent>().Count());
    }

    [TestMethod]
    public void AHighlightRaisesItsOwnLegacyEvent_AndNotTheSelectionEvent()
    {
        using var rig = new Rig();

        rig.Editor.HighlightedSectors = s_area;

        Assert.AreEqual(s_area, rig.Selection.HighlightedSectors);
        Assert.AreEqual(1, rig.Events.OfType<Editor.HighlightedSectorChangedEvent>().Count());
        Assert.AreEqual(0, rig.Events.OfType<Editor.SelectedSectorsChangedEvent>().Count());
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void SwitchingTheModeClearsTheSelection_OnlyWhenTheOptionSaysSo(bool discard)
    {
        using var rig = new Rig();

        _ = rig.Editor.Settings.SetAsync(InterfaceSettings.DiscardSelectionOnModeSwitch, discard).Result;
        rig.Editor.SelectedSectors = s_area;
        rig.Editor.HighlightedSectors = s_area;
        rig.Editor.Mode = EditorMode.FaceEdit;

        Assert.AreEqual(discard ? SectorSelection.None : s_area, rig.Selection.Sectors);
        Assert.AreEqual(SectorSelection.None, rig.Selection.HighlightedSectors, "A change of the mode always ends the highlight.");
    }

    [TestMethod]
    public void SelectingAnotherRoomClearsTheSelection()
    {
        using var rig = new Rig();
        var other = new Room(rig.Editor.Level, Room.DefaultRoomDimensions, Room.DefaultRoomDimensions, Vector3.One, "Other");

        rig.Editor.Level.Rooms[1] = other;
        rig.Editor.SelectedSectors = s_area;
        rig.Editor.SelectRoom(other);

        Assert.AreEqual(SectorSelection.None, rig.Selection.Sectors);
    }

    [TestMethod]
    public void SelectingASpatialObjectMakesItTheLastSelection_AndLeavesTheSectorsSelected()
    {
        using var rig = new Rig();
        var sink = new SinkInstance();

        rig.Editor.SelectedRoom.AddObject(rig.Editor.Level, sink);
        rig.Editor.SelectedSectors = s_area;
        rig.Editor.SelectedObject = sink;

        Assert.AreEqual(LastSelectionType.SpatialObject, rig.Editor.LastSelection);
        Assert.AreEqual(s_area, rig.Editor.SelectedSectors);
    }

    [TestMethod]
    public void ANewLevelHasASessionOfItsOwn_WithNothingSelected_AndTheOldSessionEnds()
    {
        using var rig = new Rig();
        LevelSession previous = rig.Host.Current!;
        ISelectionService previousSelection = rig.Selection;
        Level level = Level.CreateSimpleLevel();

        rig.Editor.SelectedSectors = s_area;
        rig.Events.Clear();
        rig.Editor.Level = level;

        Assert.AreSame(level, rig.Host.Current!.Level);
        Assert.IsTrue(previous.IsClosed);
        Assert.AreEqual(SectorSelection.None, rig.Editor.SelectedSectors);
        Assert.AreEqual(LastSelectionType.None, rig.Editor.LastSelection);
        Assert.AreEqual(1, rig.Events.OfType<Editor.LevelChangedEvent>().Count());

        rig.Events.Clear();
        previousSelection.SelectSectors(s_otherArea);

        Assert.AreEqual(SectorSelection.None, rig.Editor.SelectedSectors, "The selection of the old level changes nothing in the new one.");
        Assert.AreEqual(0, rig.Events.OfType<Editor.SelectedSectorsChangedEvent>().Count());
    }

    [TestMethod]
    public void RoomsSetOnTheEditorAreTheRoomsOfTheSession_AndTheLegacyRoomEventSeesTheSectorsAlreadyCleared()
    {
        using var rig = new Rig();
        Room first = rig.Editor.SelectedRoom;
        Room other = rig.AddRoom();
        var seenDuringRoomEvent = new List<SectorSelection>();

        rig.Editor.SelectedSectors = s_area;
        rig.Events.Clear();
        rig.Editor.EditorEventRaised += change =>
        {
            if (change is Editor.SelectedRoomChangedEvent)
                seenDuringRoomEvent.Add(rig.Editor.SelectedSectors);
        };
        rig.Editor.SelectedRooms = [other, first];
        rig.Editor.SelectedRooms = [other, first];

        CollectionAssert.AreEqual(new[] { other, first }, rig.Selection.Rooms.ToArray());
        CollectionAssert.AreEqual(new[] { typeof(Editor.SelectedRoomChangedEvent), typeof(Editor.SelectedSectorsChangedEvent) }, rig.EventTypes(),
            "The room event comes first, then the one of the cleared sectors, and the same rooms again raise nothing.");
        CollectionAssert.AreEqual(new[] { SectorSelection.None }, seenDuringRoomEvent);
        Assert.AreSame(first, rig.Editor.PreviousRoom);
        Assert.AreEqual(Array.IndexOf(rig.Editor.Level.Rooms, other), rig.Editor.Level.Settings.LastSelectedRoom);
    }

    [TestMethod]
    public void AnotherOrderOfTheSameFirstRoomRaisesTheLegacyRoomsEvent()
    {
        using var rig = new Rig();
        Room first = rig.Editor.SelectedRoom;
        Room other = rig.AddRoom();

        rig.Editor.SelectedRooms = [first, other];

        Assert.AreEqual(typeof(Editor.SelectedRoomsChangedEvent), rig.Events.Single().GetType());
    }

    [TestMethod]
    public void AnObjectSetOnTheEditorIsTheObjectOfTheSession_AndAnObjectOfAnotherLevelIsRefused()
    {
        using var rig = new Rig();
        SinkInstance sink = rig.AddSink();
        var stranger = new SinkInstance();
        Level otherLevel = Level.CreateSimpleLevel();

        otherLevel.Rooms[0].AddObject(otherLevel, stranger);
        rig.Editor.SelectedObject = sink;
        rig.Editor.SelectedObject = sink;

        Assert.AreSame(sink, rig.Selection.Object);
        Assert.AreEqual(1, rig.Events.OfType<Editor.SelectedObjectChangedEvent>().Count());
        Assert.ThrowsException<ArgumentException>(() => rig.Editor.SelectedObject = stranger);
        Assert.AreSame(sink, rig.Editor.SelectedObject);
    }

    [TestMethod]
    public void ARemovedObjectIsDeselectedAndLosesItsBookmark_BeforeTheOtherSubscribersHearOfTheRemoval()
    {
        using var rig = new Rig();
        SinkInstance sink = rig.AddSink();
        Room room = sink.Room;

        rig.Editor.SelectedObject = sink;
        rig.Editor.BookmarkedObject = sink;
        rig.Events.Clear();
        room.RemoveObject(rig.Editor.Level, sink);
        rig.Editor.ObjectChange(sink, ObjectChangeType.Remove, room);

        Assert.IsNull(rig.Selection.Object);
        Assert.IsNull(rig.Picks.Bookmark);
        CollectionAssert.AreEqual(new[] { typeof(Editor.SelectedObjectChangedEvent), typeof(Editor.BookmarkedObjectChanged), typeof(Editor.ObjectChangedEvent) },
            rig.EventTypes().Where(static type => type != typeof(Editor.HasUnsavedChangesChangedEvent)).ToArray());
    }

    [TestMethod]
    public void ARoomThatLeftTheLevelLeavesTheSelection_AndTheSubscribersHearTheNewRoomAndTheCameraBeforeTheRoomList()
    {
        using var rig = new Rig();
        Room first = rig.Editor.SelectedRoom;
        Room other = rig.AddRoom();

        rig.Editor.SelectedRooms = [other, first];
        rig.Events.Clear();
        rig.Editor.Level.Rooms[1] = null;
        rig.Editor.RoomListChange();

        CollectionAssert.AreEqual(new[] { first }, rig.Editor.SelectedRooms.ToArray());
        CollectionAssert.AreEqual(new[] { typeof(Editor.SelectedRoomChangedEvent), typeof(Editor.ResetCameraEvent), typeof(Editor.RoomListChangedEvent) },
            rig.EventTypes().Where(static type => type != typeof(Editor.HasUnsavedChangesChangedEvent)).ToArray());
    }

    [TestMethod]
    public void AChangeOfTheConfigurationSelectsTheToolThatTheSettingsKeep_BeforeTheSubscribersHearOfTheConfiguration()
    {
        using var rig = new Rig();

        _ = rig.Editor.Settings.SetAsync(UiStateSettings.LastGeometryTool, ToolState.From(new EditorTool { Tool = EditorToolType.Smooth })).Result;
        rig.Events.Clear();
        rig.Editor.ConfigurationChange();

        Assert.AreEqual(EditorToolType.Smooth, rig.Editor.Tool.Tool);
        CollectionAssert.AreEqual(new[] { typeof(Editor.ToolChangedEvent), typeof(Editor.ConfigurationChangedEvent) }, rig.EventTypes());
    }

    [TestMethod]
    public void ThePicksSetOnTheEditorAreThePicksOfTheSession_AndRaiseTheirLegacyEventsOnce()
    {
        using var rig = new Rig();
        var texture = new TextureArea { Texture = TextureInvisible.Instance };
        IWadObject[] items = [new WadMoveable(new WadMoveableId(3))];

        rig.Editor.SelectedTexture = texture;
        rig.Editor.SelectedTexture = texture;
        rig.Editor.ChosenItems = items;
        rig.Editor.ChosenItems = [.. items];
        rig.Editor.LastUsedPaletteColorChange(new ColorC(1, 2, 3));

        Assert.AreEqual(texture, rig.Picks.Texture);
        CollectionAssert.AreEqual(items, rig.Picks.ChosenItems.ToArray());
        Assert.AreEqual(new ColorC(1, 2, 3), rig.Editor.LastUsedPaletteColor);
        CollectionAssert.AreEqual(new[] { typeof(Editor.SelectedTexturesChangedEvent), typeof(Editor.ChosenItemsChangedEvent) }, rig.EventTypes());
    }

    [TestMethod]
    public void ABookmarkOnAnObjectThatLeftTheLevelReadsAsNone()
    {
        using var rig = new Rig();
        SinkInstance sink = rig.AddSink();

        rig.Editor.BookmarkedObject = sink;
        sink.Room.RemoveObject(rig.Editor.Level, sink);

        Assert.IsNull(rig.Editor.BookmarkedObject);
        Assert.AreSame(sink, rig.Picks.Bookmark, "The service keeps what was bookmarked; the editor checks it against the level.");
    }

    [TestMethod]
    public void ANewLevelRaisesTheLegacyEventsOfThePicksBeforeTheLevel_AndTheRoomAfterIt_WithTheNewRoomSelectedThroughout()
    {
        using var rig = new Rig();
        SinkInstance sink = rig.AddSink();
        Level level = Level.CreateSimpleLevel();
        var roomsSeen = new List<Room>();

        rig.Editor.SelectedObject = sink;
        rig.Editor.BookmarkedObject = sink;
        rig.Editor.SelectedTexture = new TextureArea { Texture = TextureInvisible.Instance };
        rig.Editor.ChosenItems = [new WadMoveable(new WadMoveableId(3))];
        rig.Events.Clear();
        rig.Editor.EditorEventRaised += change =>
        {
            if (change is Editor.LevelChangedEvent)
                roomsSeen.Add(rig.Editor.SelectedRoom);
        };
        rig.Editor.Level = level;

        Type[] order = [.. rig.EventTypes().Where(static type => type != typeof(Editor.UndoStackChangedEvent)).Take(6)];

        CollectionAssert.AreEqual(
            new[]
            {
                typeof(Editor.SelectedObjectChangedEvent), typeof(Editor.ChosenItemsChangedEvent), typeof(Editor.SelectedTexturesChangedEvent), typeof(Editor.BookmarkedObjectChanged),
                typeof(Editor.LevelChangedEvent), typeof(Editor.SelectedRoomChangedEvent)
            },
            order);
        CollectionAssert.AreEqual(new[] { level.Rooms[0] }, roomsSeen, "Views that read the selected room on the level event read the room of the new level.");
        Assert.IsNull(rig.Editor.SelectedObject);
        Assert.IsNull(rig.Editor.BookmarkedObject);
        Assert.AreEqual(TextureArea.None, rig.Editor.SelectedTexture);
        Assert.AreEqual(0, rig.Editor.ChosenItems.Count);
    }

    [TestMethod]
    public void AMessageSentThroughTheEditorIsPostedOnce_AndRaisesTheLegacyEventOnce()
    {
        using var rig = new Rig();
        List<NotificationPostedMessage> posted = rig.Record<NotificationPostedMessage>();

        rig.Editor.SendMessage("Select a camera first.", PopupType.Warning, force: true);

        Editor.MessageEvent[] raised = [.. rig.Events.OfType<Editor.MessageEvent>()];

        CollectionAssert.AreEqual(new[] { new NotificationPostedMessage("Select a camera first.", PopupType.Warning, true) }, posted);
        Assert.AreEqual(1, raised.Length);
        Assert.AreEqual("Select a camera first.", raised[0].Message);
        Assert.AreEqual(PopupType.Warning, raised[0].Type);
        Assert.IsTrue(raised[0].ForceInMainWindow);
    }

    [TestMethod]
    public void AMessagePostedOnTheServiceReachesTheLegacySubscribers_EveryTime()
    {
        using var rig = new Rig();

        rig.Notifications.Notify("Copied.", PopupType.Info);
        rig.Notifications.Notify("Copied.", PopupType.Info);

        Editor.MessageEvent[] raised = [.. rig.Events.OfType<Editor.MessageEvent>()];

        Assert.AreEqual(2, raised.Length, "The same text again is shown again.");
        Assert.IsTrue(raised.All(static message => message is { Message: "Copied.", Type: PopupType.Info, ForceInMainWindow: false }));
    }

    [TestMethod]
    public void AnEmptyMessageClearsTheOneThatIsShown_AsTheLegacyEventWithNoText()
    {
        using var rig = new Rig();
        List<NotificationsClearedMessage> cleared = rig.Record<NotificationsClearedMessage>();
        List<NotificationPostedMessage> posted = rig.Record<NotificationPostedMessage>();

        rig.Editor.SendMessage();

        Assert.AreEqual(1, cleared.Count);
        Assert.AreEqual(0, posted.Count);
        Assert.AreEqual(string.Empty, rig.Events.OfType<Editor.MessageEvent>().Single().Message);
    }

    [TestMethod]
    [DataRow(EditorMode.Geometry, EditorMode.Map2D, true)]
    [DataRow(EditorMode.Map2D, EditorMode.FaceEdit, true)]
    [DataRow(EditorMode.Geometry, EditorMode.FaceEdit, false)]
    public void SwitchingBetweenTheMapAndThe3DViewClearsTheMessage(EditorMode from, EditorMode to, bool clears)
    {
        using var rig = new Rig();

        rig.Editor.Mode = from;

        List<NotificationsClearedMessage> cleared = rig.Record<NotificationsClearedMessage>();

        rig.Editor.Mode = to;

        Assert.AreEqual(clears ? 1 : 0, cleared.Count);
    }

    [TestMethod]
    public void ASwitchOfTheModeReachesTheViewsAfterItsReactions_InTheOrderInWhichTheEditorRanThem()
    {
        using var rig = new Rig();
        _ = rig.Editor.Settings.SetAsync(InterfaceSettings.DiscardSelectionOnModeSwitch, true).Result;
        _ = rig.Editor.Settings.SetAsync(UiStateSettings.LastTexturingTool, new ToolState(EditorToolType.Fill, true, PaintGridSize.Grid2x2)).Result;
        rig.Editor.SelectedSectors = s_area;
        rig.Editor.HighlightedSectors = s_area;
        rig.Events.Clear();

        (SectorSelection Sectors, SectorSelection Highlight, EditorToolType Tool)? seenByAView = null;

        rig.Editor.EditorEventRaised += change =>
        {
            if (change is Editor.ModeChangedEvent)
                seenByAView = (rig.Editor.SelectedSectors, rig.Editor.HighlightedSectors, rig.Editor.Tool.Tool);
        };
        rig.Editor.Mode = EditorMode.Map2D;

        Assert.AreEqual((SectorSelection.None, SectorSelection.None, EditorToolType.Fill), seenByAView);
        CollectionAssert.AreEqual(
            new[]
            {
                typeof(Editor.MessageEvent), typeof(Editor.SelectedSectorsChangedEvent), typeof(Editor.HighlightedSectorChangedEvent), typeof(Editor.ToolChangedEvent),
                typeof(Editor.ModeChangedEvent)
            },
            rig.EventTypes());
        Assert.AreEqual(EditorMode.Map2D, rig.Modes.Mode);
    }

    [TestMethod]
    public void ASwitchToTheLightingModeRelightsTheRoomsThatWaitForIt_BeforeTheViewsHearTheSwitch()
    {
        using var rig = new Rig();
        Room room = rig.Editor.SelectedRoom;
        bool? pendingWhenAViewHeardTheSwitch = null;

        room.InvalidateLighting();
        rig.Events.Clear();
        rig.Editor.EditorEventRaised += change =>
        {
            if (change is Editor.ModeChangedEvent)
                pendingWhenAViewHeardTheSwitch = room.PendingRelight;
        };
        rig.Editor.Mode = EditorMode.Lighting;

        Assert.IsFalse(pendingWhenAViewHeardTheSwitch);

        Type[] types = rig.EventTypes();

        Assert.IsTrue(Array.IndexOf(types, typeof(Editor.RoomLightingChangedEvent)) < Array.IndexOf(types, typeof(Editor.ModeChangedEvent)));
    }

    [TestMethod]
    public void TheLightingOfTheEditorIsTheOneOfTheSession_AndEachRoomThatItLightsRaisesTheLegacyEventOnce_InItsOrder()
    {
        using var rig = new Rig();
        Room room = rig.Editor.SelectedRoom;
        Room other = rig.AddRoom();
        List<RoomsRelitMessage> announced = rig.Record<RoomsRelitMessage>();

        rig.Editor.Mode = EditorMode.Lighting;
        room.InvalidateLighting();
        other.InvalidateLighting();
        rig.Events.Clear();
        announced.Clear();
        rig.Lighting.UpdateRooms([other, room, other]);

        CollectionAssert.AreEqual(new[] { other, room }, rig.Events.OfType<Editor.RoomLightingChangedEvent>().Select(static change => change.Room).ToArray());

        rig.Events.Clear();
        rig.Editor.UpdateRoomsLighting([room, null, room]);

        Assert.AreEqual(2, announced.Count);
        CollectionAssert.AreEqual(new[] { room }, announced[1].Rooms.ToArray());
        CollectionAssert.AreEqual(new[] { room }, rig.Events.OfType<Editor.RoomLightingChangedEvent>().Select(static change => change.Room).ToArray());
        Assert.IsFalse(rig.Editor.HasUnsavedChanges, "A relight changes no level data.");
    }

    [TestMethod]
    public void ANewLevelHasALightingOfItsOwn_AndTheOldOneLightsNothing()
    {
        using var rig = new Rig();
        Room oldRoom = rig.Editor.SelectedRoom;
        ILevelLighting previous = rig.Lighting;

        rig.Editor.Level = Level.CreateSimpleLevel();
        oldRoom.InvalidateLighting();
        rig.Events.Clear();

        List<RoomsRelitMessage> announced = rig.Record<RoomsRelitMessage>();

        previous.Relight([oldRoom]);

        Assert.AreNotSame(previous, rig.Lighting);
        Assert.IsTrue(oldRoom.PendingRelight);
        Assert.AreEqual(0, announced.Count);
        Assert.AreEqual(0, rig.Events.OfType<Editor.RoomLightingChangedEvent>().Count());
    }

    [TestMethod]
    public void AnUndoLightsTheRoomsThatItRestoredThroughTheLightingOfTheSession()
    {
        using var rig = new Rig();
        Room room = rig.Editor.SelectedRoom;
        List<RoomsRelitMessage> announced = rig.Record<RoomsRelitMessage>();

        rig.Editor.Mode = EditorMode.Lighting;
        rig.Undo.PushRoomPropertiesChanged(room);
        room.Properties.AmbientLight = new Vector3(0.25f, 0.5f, 0.75f);
        room.InvalidateLighting();
        announced.Clear();
        rig.Events.Clear();
        rig.Undo.Undo();

        Assert.IsFalse(room.PendingRelight);
        Assert.AreEqual(1, announced.Count);
        CollectionAssert.AreEqual(new[] { room }, announced[0].Rooms.ToArray());

        Type[] types = rig.EventTypes();

        Assert.IsTrue(Array.IndexOf(types, typeof(Editor.RoomLightingChangedEvent)) < Array.IndexOf(types, typeof(Editor.RoomPropertiesChangedEvent)), "The room is lit before the views hear of its properties.");
    }

    [TestMethod]
    public void TheToolActionAndSplitSetOnTheEditorAreTheOnesOfTheService_AndEachRaisesItsLegacyEventOnce()
    {
        using var rig = new Rig();
        var place = new EditorActionPlace(false, static (_, _) => new SinkInstance());

        rig.Editor.Tool = new EditorTool { Tool = EditorToolType.Shovel };
        rig.Editor.Tool = new EditorTool { Tool = EditorToolType.Shovel };
        rig.Editor.Action = place;
        rig.Editor.Action = place;
        rig.Editor.HighlightedSplit = 2;
        rig.Editor.HighlightedSplit = 2;

        Assert.AreEqual(EditorToolType.Shovel, rig.Modes.Tool.Tool);
        Assert.AreSame(place, rig.Modes.Action);
        Assert.AreEqual(2, rig.Modes.HighlightedSplit);
        Assert.AreEqual(1, rig.Events.OfType<Editor.ToolChangedEvent>().Count());
        Assert.AreSame(place, rig.Events.OfType<Editor.ActionChangedEvent>().Single().Current);
        Assert.AreEqual(2, rig.Events.OfType<Editor.HighlightedSplitChangedEvent>().Single().Current);
    }

    [TestMethod]
    public void ANewLevelEndsTheActionFirst_WhileItsSubscribersStillSeeTheOldLevel_AndKeepsTheModeAndTheTool()
    {
        using var rig = new Rig();
        Level previous = rig.Editor.Level;
        Level? levelSeenByTheAction = null;

        rig.Editor.Mode = EditorMode.ObjectPlacement;
        rig.Editor.Tool = new EditorTool { Tool = EditorToolType.Pencil };
        rig.Editor.Action = new EditorActionPlace(true, static (_, _) => new SinkInstance());
        rig.Events.Clear();
        rig.Editor.EditorEventRaised += change =>
        {
            if (change is Editor.ActionChangedEvent)
                levelSeenByTheAction = rig.Editor.Level;
        };
        rig.Editor.Level = Level.CreateSimpleLevel();

        Type[] types = rig.EventTypes();

        Assert.IsNull(rig.Editor.Action);
        Assert.AreSame(previous, levelSeenByTheAction);
        Assert.IsTrue(Array.IndexOf(types, typeof(Editor.ActionChangedEvent)) < Array.IndexOf(types, typeof(Editor.LevelChangedEvent)));
        Assert.AreEqual(EditorMode.ObjectPlacement, rig.Editor.Mode);
        Assert.AreEqual(EditorToolType.Pencil, rig.Editor.Tool.Tool);
        Assert.AreEqual(0, rig.Events.OfType<Editor.ModeChangedEvent>().Count() + rig.Events.OfType<Editor.ToolChangedEvent>().Count());
    }

    [TestMethod]
    public void TheStateOfThe3DViewIsTheOneOfTheService_AndAHiddenSelectionRaisesItsLegacyEventOncePerChange()
    {
        using var rig = new Rig();

        rig.Viewport.SetFlyMode(true);
        rig.Viewport.SetCameraPreview(CameraPreviewType.Static);
        rig.Editor.ToggleHiddenSelection(true);
        rig.Editor.ToggleHiddenSelection(true);
        rig.Viewport.HideSelection(false);

        Editor.HideSelectionEvent[] raised = [.. rig.Events.OfType<Editor.HideSelectionEvent>()];

        Assert.IsTrue(rig.Editor.FlyMode);
        Assert.AreEqual(CameraPreviewType.Static, rig.Editor.CameraPreviewMode);
        Assert.IsFalse(rig.Editor.HiddenSelection);
        CollectionAssert.AreEqual(new[] { true, false }, raised.Select(static change => change.HideSelection).ToArray());
    }

    [TestMethod]
    public void TheFlybySequenceSetOnTheEditorIsTheOneOfTheSession_AndANewLevelStartsWithNone()
    {
        using var rig = new Rig();

        rig.Editor.SelectedFlybySequence = 4;

        Assert.AreEqual((ushort)4, rig.Picks.FlybySequence);

        rig.Editor.Level = Level.CreateSimpleLevel();

        Assert.IsNull(rig.Editor.SelectedFlybySequence);
    }

    [TestMethod]
    public void ACameraRequestThroughTheEditorReachesTheViewFirst_AndThenTheSubscribersOfItsLegacyEvent()
    {
        using var rig = new Rig();
        var view = new RecordingCameraView();
        using IDisposable attachment = rig.Services.GetRequiredService<CameraRequests>().Attach(view);
        var heardAfter = new List<string>();

        rig.Editor.EditorEventRaised += change =>
        {
            if (change is Editor.ToggleCameraPreviewEvent or Editor.ResetCameraEvent or Editor.ToggleFlyModeEvent)
                heardAfter.Add(change.GetType().Name + " after " + string.Join(", ", view.Requests));
        };

        rig.Editor.ToggleCameraPreview(true);
        rig.Editor.ResetCamera(true);
        rig.Editor.ToggleFlyMode(true);
        rig.Editor.MoveCameraToSector(new VectorInt2(1, 2));

        CollectionAssert.AreEqual(new[] { "preview True", "reset True", "fly True", "sector 1 2" }, view.Requests);
        CollectionAssert.AreEqual(
            new[]
            {
                "ToggleCameraPreviewEvent after preview True",
                "ResetCameraEvent after preview True, reset True",
                "ToggleFlyModeEvent after preview True, reset True, fly True"
            },
            heardAfter);
        Assert.AreSame(view.ViewCamera, rig.Editor.ViewportCamera);
    }

    [TestMethod]
    public void AShellRequestThroughTheEditorRaisesItsLegacyEventFirst_AndThenReachesTheWindow()
    {
        using var rig = new Rig();
        var window = new RecordingShellWindow();
        using IDisposable attachment = rig.Services.GetRequiredService<ShellCommands>().Attach(window);
        var heardBefore = new List<string>();

        rig.Editor.EditorEventRaised += change => heardBefore.Add(change.GetType().Name + " before " + window.Requests.Count);

        rig.Editor.SuspendRendering();
        rig.Editor.ToggleToolWindow("Palette");
        rig.Editor.SwitchLayout(2);
        rig.Editor.ActivateDefaultControl("ItemBrowser");
        rig.Editor.RequestCommandPalette();
        rig.Editor.ResumeRendering();
        rig.Editor.Quit();
        rig.Editor.SelectTextureAndCenterView(TextureArea.None);

        CollectionAssert.AreEqual(
            new[] { "suspend", "tool window Palette", "layout 2", "default control ItemBrowser", "palette", "resume", "quit", "texture" },
            window.Requests);
        CollectionAssert.AreEqual(
            new[]
            {
                "SuspendRenderingEvent before 0", "ToolWindowToggleEvent before 1", "SwitchLayoutEvent before 2", "DefaultControlActivationEvent before 3",
                "CommandPaletteRequestedEvent before 4", "ResumeRenderingEvent before 5", "EditorQuitEvent before 6"
            },
            heardBefore);
    }

    [TestMethod]
    public void TheActivationOfTheMainWindowReachesTheLegacySubscribers()
    {
        using var rig = new Rig();

        rig.Services.GetRequiredService<IMessenger>().Send(new ShellActivatedMessage());

        Assert.AreEqual(1, rig.Events.OfType<Editor.EditorFocusedEvent>().Count());
    }

    [TestMethod]
    public void TheSectorColoringIsTheOneOfTheProgram_AndEachStepOfItsAnimationReachesTheLegacySubscribers()
    {
        using var rig = new Rig();
        var coloring = rig.Services.GetRequiredService<ISectorColoring>();

        rig.Services.GetRequiredService<IMessenger>().Send(new SectorColoringChangedMessage());

        Assert.AreSame(coloring.Info, rig.Editor.SectorColoringInfo);
        Assert.AreEqual(1, rig.Events.OfType<SectorColoringManager.ChangeSectorColoringInfoEvent>().Count());
    }

    [TestMethod]
    public void RequestsThroughTheEditorWithNoViewOrWindowAttached_StillRaiseTheirLegacyEvents()
    {
        using var rig = new Rig();

        rig.Editor.ResetCamera();
        rig.Editor.ToggleToolWindow("Palette");

        Assert.AreEqual(1, rig.Events.OfType<Editor.ResetCameraEvent>().Count());
        Assert.AreEqual(1, rig.Events.OfType<Editor.ToolWindowToggleEvent>().Count());
        Assert.IsNull(rig.Editor.ViewportCamera);
    }

    [TestMethod]
    public void TheUndoHistoryOfTheEditorIsTheOneOfTheSession_AndEachChangeIsAnnouncedOnceAndRaisesTheLegacyEventOnce()
    {
        using var rig = new Rig();
        List<UndoStackChangedMessage> announced = rig.Record<UndoStackChangedMessage>();

        rig.Events.Clear();
        rig.Editor.UndoManager.PushRoomNameChanged(rig.Editor.SelectedRoom);

        Editor.UndoStackChangedEvent[] raised = [.. rig.Events.OfType<Editor.UndoStackChangedEvent>()];

        Assert.AreSame(rig.Undo, rig.Editor.UndoManager);
        CollectionAssert.AreEqual(new[] { new UndoStackChangedMessage(true, false, true, false) }, announced);
        Assert.AreEqual(1, raised.Length);
        Assert.IsTrue(raised[0].UndoPossible);
        Assert.IsTrue(raised[0].UndoReversible);
        Assert.IsFalse(raised[0].RedoPossible);
    }

    [TestMethod]
    public void ABlockOfUndoIsAnnounced_AndItsEndAsWell()
    {
        using var rig = new Rig();
        List<UndoStackChangedMessage> announced = rig.Record<UndoStackChangedMessage>();

        rig.Editor.UndoManager.PushRoomNameChanged(rig.Editor.SelectedRoom);
        announced.Clear();
        rig.Events.Clear();

        using (rig.Editor.UndoManager.BlockUndo("The event set editor is open."))
            Assert.IsFalse(rig.Editor.UndoManager.UndoPossible);

        CollectionAssert.AreEqual(new[] { false, true }, announced.Select(static message => message.UndoPossible).ToArray());
        CollectionAssert.AreEqual(new[] { false, true }, rig.Events.OfType<Editor.UndoStackChangedEvent>().Select(static change => change.UndoPossible).ToArray());
    }

    [TestMethod]
    public void ANewLevelHasAnUndoHistoryOfItsOwn_TheOldOneEndsAndSendsNothing_AndTheLegacyEventFollowsTheOnesOfThePicks()
    {
        using var rig = new Rig();
        EditorUndoManager previous = rig.Undo;

        previous.PushRoomNameChanged(rig.Editor.SelectedRoom);
        rig.Editor.SelectedTexture = new TextureArea { Texture = TextureInvisible.Instance };
        rig.Events.Clear();
        rig.Editor.Level = Level.CreateSimpleLevel();

        Type[] types = rig.EventTypes();
        List<UndoStackChangedMessage> announced = rig.Record<UndoStackChangedMessage>();

        previous.PushRoomNameChanged(rig.Editor.SelectedRoom);
        previous.Undo();

        Assert.AreNotSame(previous, rig.Editor.UndoManager);
        Assert.AreSame(rig.Undo, rig.Editor.UndoManager);
        Assert.IsFalse(rig.Editor.UndoManager.UndoPossible);
        Assert.IsFalse(previous.UndoPossible, "The history of the old level ended with its session.");
        Assert.AreEqual(0, announced.Count, "A history whose session ended announces nothing.");
        Assert.AreEqual(1, types.Count(static type => type == typeof(Editor.UndoStackChangedEvent)));
        Assert.IsTrue(Array.IndexOf(types, typeof(Editor.SelectedTexturesChangedEvent)) < Array.IndexOf(types, typeof(Editor.UndoStackChangedEvent)));
        Assert.IsTrue(Array.IndexOf(types, typeof(Editor.UndoStackChangedEvent)) < Array.IndexOf(types, typeof(Editor.LevelChangedEvent)));
    }

    [TestMethod]
    public void AnUndoRestoresTheSelectionThroughTheSession_SoTheSelectionIsAnnounced()
    {
        using var rig = new Rig();
        SinkInstance sink = rig.AddSink();
        ObjectsDeletionUndoInstance? deletion = ObjectsDeletionUndoInstance.Capture(rig.Undo, [sink]);

        Assert.IsNotNull(deletion);

        deletion.Delete();
        rig.Undo.Push(deletion);

        List<ObjectSelectionChangedMessage> selected = rig.Record<ObjectSelectionChangedMessage>();

        rig.Events.Clear();
        rig.Undo.Undo();

        Assert.IsNotNull(sink.Room);
        Assert.AreSame(sink, rig.Selection.Object);
        CollectionAssert.AreEqual(new[] { new ObjectSelectionChangedMessage(null, sink) }, selected);
        Assert.AreSame(sink, rig.Events.OfType<Editor.SelectedObjectChangedEvent>().Single().Current);
    }

    [TestMethod]
    public void ANewLevelSetOnTheEditorIsOpenedThroughTheOpener_AndRaisesTheLegacyEventsOfANewLevelInTheirOrder_EndingSaved()
    {
        using var rig = new Rig();
        LevelSession previous = rig.Host.Current!;
        ILevelDocument previousDocument = rig.Document;
        Level level = Level.CreateSimpleLevel();

        // A texture is selected, as in the fixture of the NewLevel golden, so the new level resets it.
        rig.Editor.SelectedTexture = new TextureArea { Texture = TextureInvisible.Instance };
        rig.Events.Clear();
        rig.Editor.Level = level;

        bool[] unsaved = [.. rig.Events.OfType<Editor.HasUnsavedChangesChangedEvent>().Select(static change => change.Current)];

        // Every event, the one of the undo history too: the picks of the old level are reset first, then the empty history of the new level is announced, then the level.
        CollectionAssert.AreEqual(
            new[]
            {
                typeof(Editor.SelectedTexturesChangedEvent), typeof(Editor.UndoStackChangedEvent), typeof(Editor.LevelChangedEvent), typeof(Editor.SelectedRoomChangedEvent),
                typeof(Editor.HasUnsavedChangesChangedEvent), typeof(Editor.RoomListChangedEvent), typeof(Editor.ResetCameraEvent), typeof(Editor.LoadedWadsChangedEvent),
                typeof(Editor.LoadedSoundsCatalogsChangedEvent), typeof(Editor.LoadedTexturesChangedEvent), typeof(Editor.LoadedImportedGeometriesChangedEvent),
                typeof(Editor.LevelFileNameChangedEvent), typeof(Editor.HasUnsavedChangesChangedEvent)
            },
            rig.EventTypes(),
            "The order of the NewLevel golden.");
        CollectionAssert.AreEqual(new[] { true, false }, unsaved);
        Assert.AreSame(previous.Level, rig.Events.OfType<Editor.LevelChangedEvent>().Single().Previous);
        Assert.AreSame(level, rig.Document.Level);
        Assert.AreNotSame(previousDocument, rig.Document);
        Assert.IsFalse(rig.Editor.HasUnsavedChanges);

        rig.Events.Clear();
        previousDocument.MarkChanged();

        Assert.AreEqual(0, rig.Events.Count(), "The document of the old level announces nothing.");
    }

    [TestMethod]
    public void AChangeNoticeMarksTheDocumentOfTheSessionOnce_AndTheEditorMarksItSavedThroughTheDocument_EachRaisingTheLegacyEventOnce()
    {
        using var rig = new Rig();
        List<UnsavedChangesChangedMessage> announced = rig.Record<UnsavedChangesChangedMessage>();

        rig.Events.Clear();
        rig.Editor.RoomPropertiesChange(rig.Editor.SelectedRoom);
        rig.Editor.RoomGeometryChange(rig.Editor.SelectedRoom);

        Assert.IsTrue(rig.Document.HasUnsavedChanges);
        Assert.IsTrue(rig.Editor.HasUnsavedChanges);

        rig.Editor.HasUnsavedChanges = false;

        CollectionAssert.AreEqual(new[] { new UnsavedChangesChangedMessage(false, true), new UnsavedChangesChangedMessage(true, false) }, announced);
        CollectionAssert.AreEqual(new[] { true, false }, rig.Events.OfType<Editor.HasUnsavedChangesChangedEvent>().Select(static change => change.Current).ToArray());
        Assert.IsTrue(
            Array.IndexOf(rig.EventTypes(), typeof(Editor.HasUnsavedChangesChangedEvent)) < Array.IndexOf(rig.EventTypes(), typeof(Editor.RoomPropertiesChangedEvent)),
            "The document marks the level before the views hear the change.");
        Assert.IsFalse(rig.Document.HasUnsavedChanges);
    }

    [TestMethod]
    public void AChangeNoticeThroughTheEditorReachesTheServicesOfTheSessionBeforeTheLegacySubscribers_AndRaisesItsLegacyEventOnce()
    {
        using var rig = new Rig();
        var messenger = rig.Services.GetRequiredService<IMessenger>();
        var service = new object();
        Room room = rig.Editor.SelectedRoom;
        var heard = new List<string>();

        messenger.RegisterInSession<object, RoomSectorPropertiesChangedMessage>(service, rig.Host.Current!, (_, message) => heard.Add("session " + (message.Room == room)));
        rig.Editor.EditorEventRaised += change =>
        {
            if (change is Editor.RoomSectorPropertiesChangedEvent sectors)
                heard.Add("legacy " + (sectors.Room == room));
        };
        rig.Events.Clear();
        rig.Editor.RoomSectorPropertiesChange(room);

        CollectionAssert.AreEqual(new[] { "session True", "legacy True" }, heard);
        CollectionAssert.AreEqual(new[] { typeof(Editor.HasUnsavedChangesChangedEvent), typeof(Editor.RoomSectorPropertiesChangedEvent) }, rig.EventTypes());
    }

    [TestMethod]
    public void AChangeAnnouncedOnTheDocumentReachesTheLegacySubscribers_WithWhatItCarries()
    {
        using var rig = new Rig();
        SinkInstance sink = rig.AddSink();
        var texture = new LevelTexture();

        rig.Events.Clear();
        rig.Document.Announce(new ObjectChangedMessage(sink.Room, sink, ObjectChangeType.Change));
        rig.Document.Announce(new LoadedTexturesChangedMessage(texture, WatchFiles: false));
        rig.Document.Announce(new RoomListChangedMessage());

        Editor.ObjectChangedEvent changed = rig.Events.OfType<Editor.ObjectChangedEvent>().Single();

        CollectionAssert.AreEqual(
            new[] { typeof(Editor.HasUnsavedChangesChangedEvent), typeof(Editor.ObjectChangedEvent), typeof(Editor.LoadedTexturesChangedEvent), typeof(Editor.RoomListChangedEvent) },
            rig.EventTypes());
        Assert.AreSame(sink, changed.Object);
        Assert.AreSame(sink.Room, changed.Room);
        Assert.AreEqual(ObjectChangeType.Change, changed.ChangeType);
        Assert.AreSame(texture, rig.Events.OfType<Editor.LoadedTexturesChangedEvent>().Single().NewToSelect);
    }

    [TestMethod]
    public void AChangeOfAGroupThroughTheEditorAnnouncesEachOfItsObjects()
    {
        using var rig = new Rig();
        SinkInstance first = rig.AddSink();
        SinkInstance second = rig.AddSink();
        ObjectInstance group = new ObjectGroup([first, second]);
        List<ObjectChangedMessage> announced = rig.Record<ObjectChangedMessage>();

        rig.Editor.ObjectChange(group, ObjectChangeType.Change);

        CollectionAssert.AreEquivalent(new ObjectInstance[] { first, second }, announced.Select(static change => change.Object).ToArray());
        Assert.AreEqual(2, rig.Events.OfType<Editor.ObjectChangedEvent>().Count());
    }

    [TestMethod]
    public void LevelSettingsAppliedThroughTheEditor_RaiseTheLegacyEventsOfWhatChanged_ThenTheReplacedSettingsLast()
    {
        using var rig = new Rig();
        Level level = rig.Editor.Level;
        var geometry = new ImportedGeometry();
        var instance = new ImportedGeometryInstance { Model = geometry };

        level.Settings.ImportedGeometries.Add(geometry);
        rig.Editor.SelectedRoom.AddObject(level, instance);

        LevelSettings previous = level.Settings;
        LevelSettings next = previous.Clone();
        List<LoadedImportedGeometriesChangedMessage> geometries = rig.Record<LoadedImportedGeometriesChangedMessage>();

        next.ImportedGeometries.Clear();
        next.GameVersion = TRVersion.Game.TombEngine;
        rig.Events.Clear();
        rig.Editor.UpdateLevelSettings(next);

        CollectionAssert.AreEqual(
            new[]
            {
                typeof(Editor.HasUnsavedChangesChangedEvent), typeof(Editor.ObjectChangedEvent), typeof(Editor.LoadedImportedGeometriesChangedEvent),
                typeof(Editor.GameVersionChangedEvent), typeof(Editor.LevelSettingsReplacedEvent)
            },
            rig.EventTypes());
        Assert.AreSame(instance, rig.Events.OfType<Editor.ObjectChangedEvent>().Single().Object);
        Assert.IsFalse(geometries.Single().WatchFiles, "The watcher follows the applied settings by itself.");
        Assert.AreSame(previous, rig.Events.OfType<Editor.LevelSettingsReplacedEvent>().Single().Previous);
        Assert.AreSame(next, level.Settings);
        Assert.IsTrue(rig.Editor.HasUnsavedChanges);
    }

    [TestMethod]
    public void AReloadedFileOfTheLevelRaisesTheLegacyEventOfItsList_AndAReloadOfImportedGeometryAsksTheWatcherToFollowTheFilesAgain()
    {
        using var rig = new Rig();
        var messenger = rig.Services.GetRequiredService<IMessenger>();
        var watchFiles = new List<bool>();

        messenger.Register<List<bool>, LoadedTexturesChangedMessage>(watchFiles, static (log, change) => log.Add(change.WatchFiles));
        messenger.Register<List<bool>, LoadedWadsChangedMessage>(watchFiles, static (log, change) => log.Add(change.WatchFiles));
        messenger.Register<List<bool>, LoadedSoundCatalogsChangedMessage>(watchFiles, static (log, change) => log.Add(change.WatchFiles));
        messenger.Register<List<bool>, LoadedImportedGeometriesChangedMessage>(watchFiles, static (log, change) => log.Add(change.WatchFiles));
        rig.Events.Clear();
        messenger.Send(new LevelFileReloadedMessage(LevelFileKind.Texture));
        messenger.Send(new LevelFileReloadedMessage(LevelFileKind.Wad));
        messenger.Send(new LevelFileReloadedMessage(LevelFileKind.SoundCatalog));
        messenger.Send(new LevelFileReloadedMessage(LevelFileKind.ImportedGeometry));

        CollectionAssert.AreEqual(
            new[]
            {
                typeof(Editor.HasUnsavedChangesChangedEvent), typeof(Editor.LoadedTexturesChangedEvent), typeof(Editor.LoadedWadsChangedEvent),
                typeof(Editor.LoadedSoundsCatalogsChangedEvent), typeof(Editor.LoadedImportedGeometriesChangedEvent)
            },
            rig.EventTypes());
        CollectionAssert.AreEqual(new[] { false, false, false, true }, watchFiles);
        Assert.IsTrue(rig.Editor.HasUnsavedChanges, "A reloaded file is a change of the level.");
    }

    [TestMethod]
    public void AnUndoPausesThe3DViewThroughTheShell_AfterTheLegacyEvent()
    {
        using var rig = new Rig();
        var window = new RecordingShellWindow();
        using IDisposable attachment = rig.Services.GetRequiredService<ShellCommands>().Attach(window);
        var heardBefore = new List<string>();

        rig.Undo.PushGeometryChanged(rig.Editor.SelectedRoom);
        rig.Editor.EditorEventRaised += change =>
        {
            if (change is Editor.SuspendRenderingEvent or Editor.ResumeRenderingEvent)
                heardBefore.Add(change.GetType().Name + " before " + window.Requests.Count);
        };
        rig.Undo.Undo();

        CollectionAssert.AreEqual(new[] { "suspend", "resume" }, window.Requests);
        CollectionAssert.AreEqual(new[] { "SuspendRenderingEvent before 0", "ResumeRenderingEvent before 1" }, heardBefore);
    }

    [TestMethod]
    public void ShowingTheStatisticsBarCountsTheLevel_AndTheCountReachesTheEditorAndItsLegacySubscribersOnce()
    {
        using var rig = new Rig();
        using var ui = new QueuedUiThread();

        rig.Editor.SelectedRoom.AddObject(rig.Editor.Level, new CameraInstance { Position = new Vector3(1536.0f, 0.0f, 1536.0f) });
        rig.Events.Clear();
        rig.ShowStatistics();
        ui.PumpUntil(() => rig.Events.OfType<Editor.StatisticsChangedEvent>().Any());
        ui.PumpIdle();

        Assert.AreEqual(1, rig.Events.OfType<Editor.StatisticsChangedEvent>().Count());
        Assert.AreEqual(rig.Statistics.Current, rig.Editor.Stats);
        Assert.AreEqual(1, rig.Editor.Stats.LevelObjects.Cameras);
        Assert.AreEqual(1, rig.Editor.Stats.RoomObjects.Cameras);
    }

    [TestMethod]
    public void AChangeOfAnObjectThroughTheEditorCountsTheLevelAgain_AndAChangeOfARoomThatIsNotSelectedDoesNot()
    {
        using var rig = new Rig();
        using var ui = new QueuedUiThread();
        Room other = rig.AddRoom();

        rig.ShowStatistics();
        ui.PumpIdle();
        rig.Events.Clear();

        var mesh = new StaticInstance { Position = new Vector3(1536.0f, 0.0f, 1536.0f) };

        rig.Editor.SelectedRoom.AddObject(rig.Editor.Level, mesh);
        rig.Editor.ObjectChange(mesh, ObjectChangeType.Add);
        rig.Editor.RoomGeometryChange(other);
        ui.PumpIdle();

        Assert.AreEqual(1, rig.Events.OfType<Editor.StatisticsChangedEvent>().Count());
        Assert.AreEqual(1, rig.Editor.Stats.LevelObjects.Statics);
        Assert.AreEqual(2, rig.Editor.Stats.RoomCount);
    }

    [TestMethod]
    public void ACompileIsKeptWithTheStatistics_AndANewLevelHasStatisticsOfItsOwn()
    {
        using var rig = new Rig();
        using var ui = new QueuedUiThread();

        rig.ShowStatistics();
        ui.PumpIdle();
        rig.Editor.RaiseEvent(new Editor.LevelCompilationCompletedEvent { BoxCount = 10, OverlapCount = 20, TextureCount = 30 });
        ui.PumpUntil(() => rig.Editor.Stats.Compiled is not null);

        Assert.AreEqual(new CompiledLevelCounts(10, 20, 30), rig.Editor.Stats.Compiled);

        rig.Editor.Level = Level.CreateSimpleLevel();
        ui.PumpIdle();

        Assert.IsNull(rig.Editor.Stats.Compiled, "What a compile made belongs to the level that was compiled.");
        Assert.AreEqual(rig.Statistics.Current, rig.Editor.Stats);
        Assert.AreEqual(1, rig.Editor.Stats.RoomCount);
    }

    [TestMethod]
    public void AnAutosaveReachesTheLegacySubscribers()
    {
        using var rig = new Rig();
        var time = new DateTime(2026, 12, 21, 10, 15, 30);
        var failure = new IOException("The disk is full.");

        rig.Events.Clear();
        rig.Services.GetRequiredService<IMessenger>().Send(new AutoSaveCompletedMessage("C:/Levels/MyLevel_20261221.backup.prj2", time, null));
        rig.Services.GetRequiredService<IMessenger>().Send(new AutoSaveCompletedMessage(string.Empty, time, failure));

        Editor.AutosaveEvent[] raised = [.. rig.Events.OfType<Editor.AutosaveEvent>()];

        Assert.AreEqual(2, raised.Length);
        Assert.AreEqual("C:/Levels/MyLevel_20261221.backup.prj2", raised[0].FileName);
        Assert.AreEqual(time, raised[0].Time);
        Assert.IsNull(raised[0].Exception);
        Assert.AreSame(failure, raised[1].Exception);
    }

    // The test thread as the UI thread of the editor: the callbacks that a count posts back to it run when the test pumps them.
    private sealed class QueuedUiThread : IDisposable
    {
        private readonly QueuedSynchronizationContext _context = new();
        private readonly SynchronizationContext? _previous = SynchronizationContext.Current;

        public QueuedUiThread()
            => SynchronizationContext.SetSynchronizationContext(_context);

        public void PumpUntil(Func<bool> done)
        {
            DateTime end = DateTime.UtcNow.AddSeconds(10);

            while (!done() && DateTime.UtcNow < end)
                _ = _context.RunPending(TimeSpan.FromMilliseconds(50));

            Assert.IsTrue(done(), "The count did not end in time.");
        }

        public void PumpIdle()
        {
            while (_context.RunPending(TimeSpan.FromMilliseconds(500)))
            { }
        }

        public void Dispose()
            => SynchronizationContext.SetSynchronizationContext(_previous);
    }

    // An editor over the session host, the messenger, the notifications, the mode service, the state of the 3D view, the requests and the undo history of a container, as the
    // program makes it, with the background work of the editor turned off.
    private sealed class Rig : IDisposable
    {
        private readonly ServiceProvider _services;
        private readonly Editor? _previousEditor = Editor.Instance;

        public Rig()
        {
            ISettings settings = TestSettings.Quiet();
            var services = new ServiceCollection();

            services.AddSingleton(settings);
            _services = services.AddTombEditorState().BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
            Host = _services.GetRequiredService<ILevelSessionHost>();
            Notifications = _services.GetRequiredService<INotificationService>();
            Modes = _services.GetRequiredService<IModeService>();
            Viewport = _services.GetRequiredService<IViewportService>();

            Editor = new Editor(new ImmediateSynchronizationContext(), settings, Level.CreateSimpleLevel(), EditorServices.From(_services));
            Editor.EditorEventRaised += Events.Add;
        }

        public Editor Editor { get; }

        public ILevelSessionHost Host { get; }

        public INotificationService Notifications { get; }

        public IModeService Modes { get; }

        public IViewportService Viewport { get; }

        public IServiceProvider Services
            => _services;

        public EditorEventLog Events { get; } = new();

        public List<TMessage> Record<TMessage>() where TMessage : class
        {
            var messages = new List<TMessage>();

            _services.GetRequiredService<IMessenger>().Register<List<TMessage>, TMessage>(messages, static (log, message) => log.Add(message));

            return messages;
        }

        public ILevelDocument Document
            => Host.Current!.Services.GetRequiredService<ILevelDocument>();

        public ISelectionService Selection
            => Host.Current!.Services.GetRequiredService<ISelectionService>();

        public IPickService Picks
            => Host.Current!.Services.GetRequiredService<IPickService>();

        public EditorUndoManager Undo
            => Host.Current!.Services.GetRequiredService<EditorUndoManager>();

        public ILevelStatistics Statistics
            => Host.Current!.Services.GetRequiredService<ILevelStatistics>();

        public ILevelLighting Lighting
            => Host.Current!.Services.GetRequiredService<ILevelLighting>();

        // Shows the statistics bar, as its toggle does: the layout changes, then the configuration.
        public void ShowStatistics()
        {
            _ = Editor.Settings.SetAsync(UiStateSettings.CurrentLayout, Editor.Settings.Get(UiStateSettings.CurrentLayout) with { ShowStats = true }).Result;
            Editor.ConfigurationChange();
        }

        public Type[] EventTypes()
            => [.. Events.Select(static change => change.GetType())];

        public Room AddRoom()
        {
            Level level = Editor.Level;
            var room = new Room(level, Room.DefaultRoomDimensions, Room.DefaultRoomDimensions, Vector3.One, "Other");

            level.Rooms[1] = room;

            return room;
        }

        public SinkInstance AddSink()
        {
            var sink = new SinkInstance();

            Editor.SelectedRoom.AddObject(Editor.Level, sink);

            return sink;
        }

        public void Dispose()
        {
            Editor.Dispose();
            _services.Dispose();
            Editor.Instance = _previousEditor;
        }
    }
}
