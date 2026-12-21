using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.DependencyInjection;
using System.Numerics;
using TombEditor.Composition;
using TombEditor.Notifications;
using TombEditor.Selection;
using TombEditor.Sessions;
using TombEditor.Tests.Characterization;
using TombEditor.Tests.Undo;
using TombLib;
using TombLib.LevelData;
using TombLib.Utils;

namespace TombEditor.Tests;

/// <summary>
/// The sector selection, which the level session holds, and the notifications, which the program holds, as the editor still shows them to its callers: the members of the editor
/// forward to the services, and the changes reach the subscribers of the legacy events as they did when the editor held them itself.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class EditorForwardingTests
{
    private static readonly SectorSelection s_area = new() { Start = new VectorInt2(1, 1), End = new VectorInt2(2, 3) };
    private static readonly SectorSelection s_otherArea = new() { Start = new VectorInt2(3, 3), End = new VectorInt2(3, 4) };

    [TestMethod]
    public void TheSelectionSetOnTheEditorIsTheSelectionOfTheSession_AndRaisesTheLegacyEventOnce()
    {
        using var rig = new Rig();

        rig.Editor.SelectedSectors = s_area;
        rig.Editor.SelectedSectors = s_area;

        Editor.SelectedSectorsChangedEvent[] raised = [.. rig.Events.OfType<Editor.SelectedSectorsChangedEvent>()];

        Assert.AreEqual(s_area, rig.Selection.Selected);
        Assert.AreEqual(1, raised.Length);
        Assert.AreEqual(SectorSelection.None, raised[0].Previous);
        Assert.AreEqual(s_area, raised[0].Current);
        Assert.AreEqual(LastSelectionType.Sector, rig.Editor.LastSelection);
    }

    [TestMethod]
    public void ASelectionMadeOnTheServiceReachesTheEditorAndItsLegacySubscribers()
    {
        using var rig = new Rig();

        rig.Selection.Select(s_area);

        Assert.AreEqual(s_area, rig.Editor.SelectedSectors);
        Assert.AreEqual(1, rig.Events.OfType<Editor.SelectedSectorsChangedEvent>().Count());
    }

    [TestMethod]
    public void AHighlightRaisesItsOwnLegacyEvent_AndNotTheSelectionEvent()
    {
        using var rig = new Rig();

        rig.Editor.HighlightedSectors = s_area;

        Assert.AreEqual(s_area, rig.Selection.Highlighted);
        Assert.AreEqual(1, rig.Events.OfType<Editor.HighlightedSectorChangedEvent>().Count());
        Assert.AreEqual(0, rig.Events.OfType<Editor.SelectedSectorsChangedEvent>().Count());
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void SwitchingTheModeClearsTheSelection_OnlyWhenTheOptionSaysSo(bool discard)
    {
        using var rig = new Rig();

        rig.Editor.Configuration.UI_DiscardSelectionOnModeSwitch = discard;
        rig.Editor.SelectedSectors = s_area;
        rig.Editor.HighlightedSectors = s_area;
        rig.Editor.Mode = EditorMode.FaceEdit;

        Assert.AreEqual(discard ? SectorSelection.None : s_area, rig.Selection.Selected);
        Assert.AreEqual(SectorSelection.None, rig.Selection.Highlighted, "A change of the mode always ends the highlight.");
    }

    [TestMethod]
    public void SelectingAnotherRoomClearsTheSelection()
    {
        using var rig = new Rig();
        var other = new Room(rig.Editor.Level, Room.DefaultRoomDimensions, Room.DefaultRoomDimensions, Vector3.One, "Other");

        rig.Editor.Level.Rooms[1] = other;
        rig.Editor.SelectedSectors = s_area;
        rig.Editor.SelectRoom(other);

        Assert.AreEqual(SectorSelection.None, rig.Selection.Selected);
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
        ISectorSelectionService previousSelection = rig.Selection;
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
        previousSelection.Select(s_otherArea);

        Assert.AreEqual(SectorSelection.None, rig.Editor.SelectedSectors, "The selection of the old level changes nothing in the new one.");
        Assert.AreEqual(0, rig.Events.OfType<Editor.SelectedSectorsChangedEvent>().Count());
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

    // An editor over the session host, the messenger and the notifications of a container, as the program makes it, with the background work of the editor turned off.
    private sealed class Rig : IDisposable
    {
        private readonly ServiceProvider _services;
        private readonly Editor? _previousEditor = Editor.Instance;

        public Rig()
        {
            _services = new ServiceCollection().AddTombEditorMessenger().AddTombEditorNotifications().AddLevelSessionServices()
                .BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
            Host = _services.GetRequiredService<ILevelSessionHost>();
            Notifications = _services.GetRequiredService<INotificationService>();

            var configuration = new Configuration();

            configuration.Window_Layout.ShowStats = false;
            configuration.Editor_ReloadFilesAutomaticallyWhenChanged = false;
            configuration.AutoSave_Enable = false;

            Editor = new Editor(new ImmediateSynchronizationContext(), configuration, Level.CreateSimpleLevel(), Host, _services.GetRequiredService<IMessenger>(), Notifications);
            Editor.EditorEventRaised += Events.Add;
        }

        public Editor Editor { get; }

        public ILevelSessionHost Host { get; }

        public INotificationService Notifications { get; }

        public EditorEventLog Events { get; } = new();

        public List<TMessage> Record<TMessage>() where TMessage : class
        {
            var messages = new List<TMessage>();

            _services.GetRequiredService<IMessenger>().Register<List<TMessage>, TMessage>(messages, static (log, message) => log.Add(message));

            return messages;
        }

        public ISectorSelectionService Selection
            => Host.Current!.Services.GetRequiredService<ISectorSelectionService>();

        public void Dispose()
        {
            Editor.Dispose();
            _services.Dispose();
            Editor.Instance = _previousEditor;
        }
    }
}
