using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.Commands;
using System.Diagnostics;
using System.IO;
using System.Numerics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using TestSupport;
using TombEditor.Documents;
using TombEditor.ExtensionHosting;
using TombEditor.Extensions;
using TombEditor.Modes;
using TombEditor.Navigation;
using TombEditor.Objects;
using TombEditor.Rendering;
using TombEditor.Rooms;
using TombEditor.Settings;
using TombEditor.Tests.Infrastructure;
using TombEditor.Tests.Surfaces;
using TombEditor.Viewport;
using TombLib;
using TombLib.Extensions;
using TombLib.Extensions.Hosting;
using TombLib.LevelData;
using TombLib.LevelData.IO;
using TombLib.Rendering;
using TombLib.Utils;
using TombLib.Workbench.Settings;
using TombLib.WPF;
using TombLib.WPF.Services;
using TombLib.WPF.Services.Abstract;
using LevelPanel = TombEditor.Controls.Panel3D.Panel3D;

namespace TombEditor.Tests.ExtensionHosting;

/// <summary>
/// The extension for the links of triggers, started from its folder beside the program as the program does it.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class TriggerLinksExtensionTests
{
    private const string Id = "TombEditor.TriggerLinks";
    private const string DrawCommand = "extension.tombeditor.triggerlinks.draw";

    [TestMethod]
    public void ItIsThere_AndOffUntilTheUserTurnsItOn() => Run([], static rig =>
    {
        var extensions = rig.Rig.Provider.GetRequiredService<ExtensionHost>();
        FoundExtension found = extensions.Found.Single(static extension => extension.Manifest?.Id == Id);

        Assert.IsTrue(found.IsSupplied);
        Assert.IsNull(found.Problem);
        Assert.IsFalse(extensions.IsTurnedOn(found));
        Assert.AreEqual(0, extensions.Running.Count);

        rig.Rig.Workspace.Selection.SelectObject(rig.Door);
        rig.WaitForMoment();
        Assert.IsNull(rig.Lines, "Nothing is drawn.");
    });

    [TestMethod]
    public void TheLinksFollowTheUser() => Run([Id], static rig =>
    {
        Workspace workspace = rig.Rig.Workspace;
        string before = rig.Save();

        Assert.IsNull(rig.Lines, "Nothing is selected.");
        workspace.Selection.SelectObject(rig.Door);
        rig.WaitForLinks(1);

        MarkLine link = rig.Links.Single();
        Assert.AreEqual((rig.Trigger, rig.Door), (link.FromObject, link.ToObject));
        Assert.IsTrue(link.Style!.HasArrow);
        Assert.AreEqual(ColorScheme.Default.ColorTrigger with { W = 1.0f }, link.Color);
        Assert.AreEqual(4, rig.Lines!.Values.Single().Length - 1, "The border of the sector of the trigger.");
        Assert.AreEqual(rig.Door.WorldPosition, GetEnd(link));

        // The line goes along at once, and nothing of the level is read for that.
        workspace.Get<ObjectTransforms>().MoveBy(rig.Door, new Vector3(1024.0f, 0.0f, 0.0f));
        Assert.AreEqual(rig.Door.WorldPosition, GetEnd(rig.Links.Single()));
        workspace.Undo.Undo();
        Assert.AreEqual(rig.Door.WorldPosition, GetEnd(rig.Links.Single()));
        workspace.Undo.Redo();
        workspace.Undo.Undo();
        rig.WaitForMoment();
        rig.WaitForLinks(1);

        workspace.Get<ObjectDeletion>().Delete([rig.Trigger]);
        Assert.AreEqual(0, rig.DrawnLinks, "Not a moment longer than its trigger.");
        rig.WaitForLinks(0);
        Assert.IsNull(rig.Lines, "The border is gone too.");
        workspace.Undo.Undo();
        rig.WaitForLinks(1);
        workspace.Undo.Redo();
        rig.WaitForLinks(0);
        workspace.Undo.Undo();
        rig.WaitForLinks(1);

        workspace.Modes.SwitchMode(EditorMode.FaceEdit);
        rig.WaitForLinks(0);
        workspace.Modes.SwitchMode(EditorMode.Geometry);
        rig.WaitForLinks(1);

        workspace.Get<ObjectDeletion>().Delete([rig.Door]);
        rig.WaitForLinks(0);
        workspace.Undo.Undo();
        workspace.Selection.SelectSectors(new SectorSelection { Region = rig.Trigger.Area });
        rig.WaitForLinks(1);

        Assert.AreEqual(before, rig.Save(), "The level is as it was.");
        Assert.AreEqual(0, rig.Errors.Count, string.Join(' ', rig.Errors));
    });

    [TestMethod]
    public void TheCommandInTheMenuTurnsThemOff_AndTheProgramKeepsThat() => Run([Id], static rig =>
    {
        Workspace workspace = rig.Rig.Workspace;
        MenuItem menu = rig.Rig.Window.extensionsMenu;
        MenuItem entry = menu.Items.Cast<MenuItem>().Single();

        Assert.AreEqual("Draw trigger links", entry.Header);
        AssertChecked(true);
        workspace.Selection.SelectObject(rig.Door);
        rig.WaitForLinks(1);

        rig.RunCommand();
        rig.WaitForLinks(0);
        AssertChecked(false);
        Assert.IsNull(rig.Lines);
        workspace.Selection.SelectObject(rig.Trigger);
        rig.WaitForMoment();
        Assert.IsNull(rig.Lines);
        Assert.IsTrue(workspace.Settings.Get(ExtensionSettings.Options).Keys.Any(static key => key.EndsWith("/draw", StringComparison.Ordinal)));

        rig.RunCommand();
        rig.WaitForLinks(1);
        AssertChecked(true);

        void AssertChecked(bool expected)
        {
            menu.RaiseEvent(new RoutedEventArgs(MenuItem.SubmenuOpenedEvent, menu));
            Assert.AreEqual(expected, entry.IsChecked);
        }
    });

    [TestMethod]
    public void AnotherLevel_AndTheLinesOfAnotherExtension() => Run([Id], static rig =>
    {
        Workspace workspace = rig.Rig.Workspace;
        ILevelMarks other = rig.Rig.Provider.GetRequiredService<LevelMarks>().CreateMarks();
        RoomId room = rig.Rig.Provider.GetRequiredService<LevelIds>().GetId(workspace.Room);

        other.ShowLines([new LevelLine(room, Vector3.Zero, Vector3.One)]);
        workspace.Selection.SelectObject(rig.Door);
        rig.WaitForLinks(1);
        Assert.AreEqual(6, rig.Lines!.Values.Sum(static lines => lines.Length));

        workspace.Selection.SelectObject(null);
        rig.WaitForLinks(0);
        Assert.AreEqual(1, rig.Lines!.Values.Sum(static lines => lines.Length), "Each extension has its own.");

        // The level is still read when the next one opens.
        workspace.Selection.SelectObject(rig.Door);
        Level next = Level.CreateSimpleLevel(TRVersion.Game.TombEngine);
        (MoveableInstance door, TriggerInstance trigger) = AddDoor(next);
        workspace.Get<ILevelOpener>().Open(next);
        rig.WaitForMoment();
        Assert.AreEqual(0, rig.DrawnLinks);

        workspace.Selection.SelectObject(door);
        rig.WaitForLinks(1);
        Assert.AreSame(trigger, rig.Links.Single().FromObject);
        Assert.AreEqual(0, rig.Errors.Count, string.Join(' ', rig.Errors));
    });

    [TestMethod]
    public void ARoomThatIsTurnedOrDeleted() => Run([Id], static rig =>
    {
        Workspace workspace = rig.Rig.Workspace;
        Room room = workspace.Level.Rooms[^1] = new Room(workspace.Level, 6, 10, Vector3.One, "Far") { Position = new VectorInt3(40, 0, 40) };
        var trigger = new TriggerInstance(new RectangleInt2(1, 1, 2, 5)) { Target = rig.Door };

        room.AddObject(workspace.Level, trigger);
        workspace.Get<RoomNavigation>().SelectRoom(rig.Door.Room);
        workspace.Document.Announce(new RoomListChangedMessage());
        workspace.Selection.SelectObject(rig.Door);
        rig.WaitForLinks(2);
        Assert.AreEqual(1 + 1 + 4 + 4, rig.Lines!.Values.Single().Length);

        workspace.Get<RoomTransforms>().Transform([room], new RectTransformation { QuadrantRotation = 1 }, static _ => true);
        workspace.Selection.SelectObject(rig.Door);
        rig.WaitForMoment();
        rig.WaitForLinks(2);
        Assert.AreEqual(1 + 1 + 4 + 4, rig.Lines!.Values.Single().Length);
        Room turned = rig.Links.Single(line => line.FromObject != rig.Trigger).FromObject!.Room;
        Assert.AreEqual((10, 6), (turned.NumXSectors, turned.NumZSectors));

        workspace.Get<RoomDeletion>().Delete([turned]);
        rig.WaitForLinks(1);
        rig.WaitForMoment();
        Assert.AreEqual(1 + 4, rig.Lines!.Values.Single().Length);
        Assert.AreEqual(0, rig.Errors.Count, string.Join(' ', rig.Errors));
    });

    [TestMethod]
    [DataRow(3, false, DisplayName = "A room that gets smaller")]
    [DataRow(-3, true, DisplayName = "A room that gets larger")]
    public void TheBorderOfATrigger_FollowsACrop(int start, bool isOnNewSector) => Run([Id], rig =>
    {
        Workspace workspace = rig.Rig.Workspace;
        Room room = rig.Door.Room;

        foreach (int x in Enumerable.Range(1, room.NumXSectors - 2))
        {
            foreach (int z in Enumerable.Range(1, room.NumZSectors - 2))
                room.Sectors[x, z].Floor.SetHeight(x * 256);
        }

        room.BuildGeometry();
        workspace.Get<ObjectDeletion>().Delete([rig.Trigger]);
        AddTrigger(6);
        workspace.Selection.SelectObject(rig.Door);
        rig.WaitForLinks(1);
        string before = Show();
        int width = room.NumXSectors;

        workspace.Get<RoomCropping>().Crop(room, new RectangleInt2(start, 0, room.NumXSectors - 1, room.NumZSectors - 1), true);

        if (isOnNewSector)
        {
            foreach (TriggerInstance old in room.Triggers.ToArray())
                workspace.Get<ObjectDeletion>().Delete([old]);

            AddTrigger(room.NumXSectors - 2);
        }

        AssertShown("after the crop");

        while (workspace.Undo.UndoPossible && room.NumXSectors != width)
            workspace.Undo.Undo();

        workspace.Selection.SelectObject(rig.Door);
        AssertShown("after the undo");
        Assert.AreEqual(before, Show());
        Assert.AreEqual(0, rig.Errors.Count, string.Join(' ', rig.Errors));

        void AddTrigger(int x)
        {
            var trigger = new TriggerInstance(new RectangleInt2(x, 6, x, 6)) { Target = rig.Door };

            room.AddObject(workspace.Level, trigger);
            workspace.Document.AnnounceObjectChange(trigger, ObjectChangeType.Add);
        }

        // Turned off and on again, the extension reads the whole level anew.
        void AssertShown(string message)
        {
            rig.WaitForMoment();
            rig.WaitForLinks(1);
            string shown = Show();

            rig.RunCommand();
            rig.WaitForLinks(0);
            rig.RunCommand();
            rig.WaitForLinks(1);
            Assert.AreEqual(Show(), shown, message);
            Assert.AreEqual(1 + 4, rig.Lines!.Values.Single().Length);
        }

        string Show()
            => string.Join(' ', rig.Lines!.Values.Single().Where(static line => line.FromObject is null).Select(static line => $"{line.From}-{line.To}"));
    });

    [TestMethod]
    public void WhileTheUserPicksAColor_NothingCoversTheObject() => Run([Id], static rig =>
    {
        Workspace workspace = rig.Rig.Workspace;
        var viewport = rig.Rig.Provider.GetRequiredService<IViewportService>();

        workspace.Settings.SetAsync(ExtensionSettings.Options, new Dictionary<string, string> { [Id + "/allModes"] = "True" }).GetAwaiter().GetResult();
        workspace.Modes.SwitchMode(EditorMode.Lighting);
        workspace.Selection.SelectObject(rig.Door);
        rig.WaitForLinks(1);
        Assert.IsTrue(IsDrawn());

        viewport.HideSelection(true);
        Assert.IsFalse(IsDrawn());
        viewport.HideSelection(false);
        Assert.IsTrue(IsDrawn());

        // The selection is hidden only in the lighting mode.
        viewport.HideSelection(true);
        workspace.Modes.SwitchMode(EditorMode.Geometry);
        rig.WaitForLinks(1);
        Assert.IsTrue(IsDrawn());

        bool IsDrawn()
            => rig.Scene.Shows(rig.Links.Single());
    });

    private static Vector3 GetEnd(MarkLine line)
        => line.TryGetEnds(line.FromObject!.Room, out _, out Vector3 to) ? to : throw new AssertFailedException("The line has no end.");

    private static (MoveableInstance Door, TriggerInstance Trigger) AddDoor(Level level)
    {
        Room room = level.ExistingRooms.First();
        var door = new MoveableInstance { Position = new Vector3(2560.0f, 0.0f, 2560.0f) };
        var trigger = new TriggerInstance(new RectangleInt2(1, 1, 1, 1)) { Target = door };

        room.AddObject(level, door);
        room.AddObject(level, trigger);

        return (door, trigger);
    }

    private static void Run(string[] turnedOn, Action<Stage> test) => StaUiThread.Run(() =>
    {
        SynchronizationContext? outer = SynchronizationContext.Current;
        var messages = new Messages();
        string folder = Path.Combine(Path.GetTempPath(), "te-links-" + Guid.NewGuid().ToString("N"));

        SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());

        try
        {
            using var rig = SurfaceRig.Create(configure: AddServices, start: Start);

            foreach (TriggerInstance trigger in rig.Workspace.Level.ExistingRooms.SelectMany(static room => room.Triggers).ToArray())
                trigger.Room.RemoveObject(rig.Workspace.Level, trigger);

            (MoveableInstance door, TriggerInstance ofDoor) = AddDoor(rig.Workspace.Level);

            rig.Workspace.Get<RoomNavigation>().SelectRoom(door.Room);
            rig.Workspace.Modes.SwitchMode(EditorMode.Geometry);
            rig.Workspace.Selection.SelectSectors(SectorSelection.None);
            rig.Workspace.Selection.SelectObject(null);
            rig.Provider.GetRequiredService<ExtensionProgram>().AnnounceReady();
            SurfaceRig.Pump();
            test(new Stage(rig, door, ofDoor, messages.All));
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(outer);
        }

        void AddServices(IServiceCollection services)
            => services.AddTransient<ILocalizationService>(static _ => new LocalizationService(AppLocalization.CreateEnglish()))
                .AddSingleton<IExtensionMessages>(messages)
                .AddSingleton(new ExtensionEnvironment(SuiteUserData.TombEditor, "Tomb Editor", folder, Path.Combine(folder, "Data"), static () => "en")
                {
                    ProgramLibrary = typeof(IOpenLevel).Assembly,
                    SuppliedFolder = SuiteUserData.SuppliedExtensionsFolder
                });

        void Start(IServiceProvider provider)
        {
            var extensions = provider.GetRequiredService<ExtensionHost>();

            _ = provider.GetRequiredService<ISettings>().SetAsync(ExtensionSettings.TurnedOn, turnedOn).Result;
            extensions.Find();
            extensions.StartAsync().GetAwaiter().GetResult();
            Assert.AreEqual(turnedOn.Length, extensions.Running.Count, extensions.Failures.FirstOrDefault()?.Reason);
        }
    });

    private sealed class Messages : IExtensionMessages
    {
        public List<string> All { get; } = [];

        public void Show(string text, MessageKind kind = MessageKind.Information)
            => All.Add(text);
    }

    /// <summary>The editor with the extension, a trigger and its object.</summary>
    private sealed record Stage(SurfaceRig Rig, MoveableInstance Door, TriggerInstance Trigger, List<string> Errors)
    {
        /// <summary>Gets what the 3D view would draw now.</summary>
        public RenderScene Scene => ((LevelPanel)Rig.Window.panel3DHost.Child).CreateScene([], null, null);

        /// <summary>Gets the lines of the scene.</summary>
        public IReadOnlyDictionary<Room, MarkLine[]>? Lines => Scene.MarkLines;

        /// <summary>Gets the lines between objects.</summary>
        public IEnumerable<MarkLine> Links => Lines?.Values.SelectMany(static lines => lines).Where(static line => line.FromObject is not null) ?? [];

        /// <summary>Gets the number of the lines between objects that are both in the level.</summary>
        public int DrawnLinks => Lines?.Sum(static room => room.Value.Count(line => line.FromObject is not null && line.TryGetEnds(room.Key, out _, out _))) ?? 0;

        public void RunCommand()
            => Assert.AreEqual(CommandRunOutcome.Completed, Rig.Host.RunAsync(new CommandRunRequest(DrawCommand)).GetAwaiter().GetResult().Outcome);

        public void WaitForLinks(int count)
        {
            var watch = Stopwatch.StartNew();

            while (DrawnLinks != count || Links.Count() != count)
            {
                Assert.IsTrue(watch.Elapsed < TimeSpan.FromSeconds(15), $"{DrawnLinks} of {Links.Count()} instead of {count}. " + string.Join(' ', Errors));
                SurfaceRig.Pump();
            }
        }

        /// <summary>Waits longer than the extension does before it reads what has changed.</summary>
        public void WaitForMoment()
        {
            var watch = Stopwatch.StartNew();

            while (watch.Elapsed < TimeSpan.FromMilliseconds(600))
                SurfaceRig.Pump();
        }

        public string Save()
        {
            using var stream = new MemoryStream();

            Prj2Writer.SaveToPrj2(stream, Rig.Workspace.Level);

            return Convert.ToHexString(stream.ToArray());
        }
    }
}
