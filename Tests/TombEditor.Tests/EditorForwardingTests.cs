using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.DependencyInjection;
using System.Numerics;
using TombEditor.Composition;
using TombEditor.Selection;
using TombEditor.Sessions;
using TombEditor.Tests.Characterization;
using TombEditor.Tests.Undo;
using TombLib;
using TombLib.LevelData;

namespace TombEditor.Tests;

/// <summary>
/// The sector selection, which the level session holds, as the editor still shows it to its callers: the members of the editor forward to the service of the current session,
/// and the changes reach the subscribers of the legacy events as they did when the editor held the selection itself.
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

    // An editor over the session host and the messenger of a container, as the program makes it, with the background work of the editor turned off.
    private sealed class Rig : IDisposable
    {
        private readonly ServiceProvider _services;
        private readonly Editor? _previousEditor = Editor.Instance;

        public Rig()
        {
            _services = new ServiceCollection().AddTombEditorMessenger().AddLevelSessionServices().BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
            Host = _services.GetRequiredService<ILevelSessionHost>();

            var configuration = new Configuration();

            configuration.Window_Layout.ShowStats = false;
            configuration.Editor_ReloadFilesAutomaticallyWhenChanged = false;
            configuration.AutoSave_Enable = false;

            Editor = new Editor(new ImmediateSynchronizationContext(), configuration, Level.CreateSimpleLevel(), Host, _services.GetRequiredService<IMessenger>());
            Editor.EditorEventRaised += Events.Add;
        }

        public Editor Editor { get; }

        public ILevelSessionHost Host { get; }

        public EditorEventLog Events { get; } = new();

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
