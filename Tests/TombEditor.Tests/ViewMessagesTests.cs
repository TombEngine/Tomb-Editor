using CommunityToolkit.Mvvm.Messaging;
using TombEditor.Documents;
using TombEditor.Events;
using TombEditor.Modes;
using TombEditor.Picks;
using TombEditor.Selection;
using TombEditor.Tests.Infrastructure;
using TombEditor.Undo;
using TombEditor.Viewport;
using TombLib;
using TombLib.LevelData;
using TombLib.Utils;
using TombLib.Wad;

namespace TombEditor.Tests;

/// <summary>How the messages of the services reach the views (<see cref="ViewMessages"/>): on which thread, in which order, and what the views hear when another level is opened.</summary>
[TestClass]
public sealed class ViewMessagesTests
{
    [TestMethod]
    public void AMessageOfAnotherThread_ReachesTheViewThroughTheUiThread_BeforeItsSenderGoesOn_ButTheLevelComesInTheCallOfItsSender()
    {
        var thread = new RecordingThread();
        using var workspace = new Workspace(TestSettings.Quiet(), Level.CreateSimpleLevel(), thread);
        var view = new List<string>();

        workspace.Get<ViewMessages>().For(view)
            .On<ToolWindowNotice>((heard, _) => heard.Add("notice, handed over " + thread.IsRunning))
            .On<LevelOpenedMessage>((heard, _) => heard.Add("level, handed over " + thread.IsRunning));

        Task.Run(() => workspace.Get<IMessenger>().Send(new ToolWindowNotice())).Wait();
        workspace.Open(Level.CreateSimpleLevel());

        CollectionAssert.AreEqual(new[] { "notice, handed over True", "level, handed over False" }, view);
    }

    [TestMethod]
    public void AViewHearsInThePlaceOfItsRegistration_AndNothingMoreAfterItsEnd()
    {
        var messenger = new WeakReferenceMessenger();
        var messages = new ViewMessages(messenger);
        var heard = new List<string>();
        object first = new();
        object second = new();

        messages.RunOn(new ImmediateSynchronizationContext());
        messages.For(first).On<ToolWindowNotice>((_, _) => heard.Add("first"));
        messenger.Register<List<string>, ToolWindowNotice>(heard, static (log, _) => log.Add("service"));
        messages.For(second).On<ToolWindowNotice>((_, _) => heard.Add("second"));

        messenger.Send(new ToolWindowNotice());
        messages.Stop(first);
        messenger.Send(new ToolWindowNotice());

        CollectionAssert.AreEqual(new[] { "first", "service", "second", "service", "second" }, heard);
    }

    [TestMethod]
    public void WithoutTheUiThread_NoViewCanRegister()
        => Assert.ThrowsException<InvalidOperationException>(() => new ViewMessages(new WeakReferenceMessenger()).For(new object()).On<ToolWindowNotice>(static (_, _) => { }));

    [TestMethod]
    public void AnotherLevel_ReachesTheViewsInOneOrder_AfterTheEndOfTheActionAndOfThePicks_AndEndsSaved()
    {
        using var workspace = CreateWorkspace();
        Level previous = workspace.Level;
        Level level = Level.CreateSimpleLevel();
        var sink = new SinkInstance();
        var levelsSeenByTheAction = new List<Level>();
        var roomsSeenAtTheLevel = new List<Room?>();

        workspace.Room.AddObject(previous, sink);
        workspace.Selection.SelectObject(sink);
        workspace.Picks.SetBookmark(sink);
        workspace.Picks.SelectTexture(new TextureArea { Texture = TextureInvisible.Instance });
        workspace.Picks.ChooseItems([new WadMoveable(new WadMoveableId(3))]);
        workspace.Modes.SetAction(new EditorActionPlace(true, static (_, _) => new SinkInstance()));

        var log = new MessageLog(workspace);

        workspace.Hear(message =>
        {
            if (message is ActionChangedMessage)
                levelsSeenByTheAction.Add(workspace.Level);
            else if (message is LevelOpenedMessage)
                roomsSeenAtTheLevel.Add(workspace.Selection.Room);
        });

        workspace.Open(level);

        CollectionAssert.AreEqual(
            new[]
            {
                typeof(ActionChangedMessage), typeof(ObjectSelectionChangedMessage), typeof(ChosenItemsChangedMessage), typeof(SelectedTextureChangedMessage), typeof(BookmarkChangedMessage),
                typeof(UndoStackChangedMessage), typeof(LevelOpenedMessage), typeof(RoomSelectionChangedMessage), typeof(UnsavedChangesChangedMessage), typeof(RoomListChangedMessage),
                typeof(CameraResetMessage), typeof(LoadedWadsChangedMessage), typeof(LoadedSoundCatalogsChangedMessage), typeof(LoadedTexturesChangedMessage),
                typeof(LoadedImportedGeometriesChangedMessage), typeof(LevelFileNameChangedMessage), typeof(UnsavedChangesChangedMessage)
            },
            log.Select(static message => message.GetType()).ToArray());
        CollectionAssert.AreEqual(new[] { previous }, levelsSeenByTheAction, "The action ends in the level that it was started in.");
        CollectionAssert.AreEqual(new[] { level.Rooms[0] }, roomsSeenAtTheLevel, "A view that reads the selected room when it hears of the level reads the room of the new level.");
        Assert.AreSame(previous, log.OfType<LevelOpenedMessage>().Single().PreviousLevel);
        CollectionAssert.AreEqual(new[] { true, false }, log.OfType<UnsavedChangesChangedMessage>().Select(static message => message.Current).ToArray());
        Assert.IsFalse(workspace.Document.HasUnsavedChanges);
    }

    [TestMethod]
    public void WhatStillHoldsAClosedLevel_TellsTheViewsNothing()
    {
        using var workspace = CreateWorkspace();
        Room room = workspace.Room;
        ILevelDocument document = workspace.Document;
        ISelectionService selection = workspace.Selection;
        EditorUndoManager undo = workspace.Undo;

        workspace.Open(Level.CreateSimpleLevel());

        var log = new MessageLog(workspace);

        document.MarkChanged();
        document.AnnounceRoomListChange();
        selection.SelectSectors(new SectorSelection { Start = new VectorInt2(1, 1), End = new VectorInt2(2, 3) });
        undo.PushRoomNameChanged(room);
        undo.Undo();

        Assert.AreEqual(0, log.Count());

        workspace.Document.MarkChanged();

        Assert.IsInstanceOfType(log.Single(), typeof(UnsavedChangesChangedMessage));
    }

    private static Workspace CreateWorkspace()
        => new(TestSettings.Quiet(), Level.CreateSimpleLevel());

    // A message that only this test knows.
    private sealed record ToolWindowNotice;

    // The UI thread, which knows whether a callback runs that was handed to it.
    private sealed class RecordingThread : SynchronizationContext
    {
        public bool IsRunning { get; private set; }

        public override void Send(SendOrPostCallback callback, object? state)
        {
            IsRunning = true;
            callback(state);
            IsRunning = false;
        }
    }
}
