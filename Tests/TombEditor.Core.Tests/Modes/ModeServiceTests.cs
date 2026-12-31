using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.DependencyInjection;
using TombEditor.Composition;
using TombEditor.ExtensionHosting;
using TombEditor.Extensions;
using TombEditor.Modes;
using TombEditor.Notifications;
using TombEditor.Selection;
using TombEditor.Sessions;
using TombEditor.Settings;
using TombLib;
using TombLib.LevelData;
using TombLib.Workbench.Settings;

namespace TombEditor.Tests.Modes;

/// <summary>
/// The mode, the tool, the action and the highlighted split of the program: one message per change and none for an equal value, the tool that each mode used last, the reactions
/// of a switch of the mode that run before it is announced, and one service for every level.
/// </summary>
[TestClass]
public sealed class ModeServiceTests
{
    private static readonly SectorSelection s_area = new() { Start = new VectorInt2(1, 1), End = new VectorInt2(2, 3) };

    [TestMethod]
    public void EveryChangeIsAnnouncedOnce_AndAnEqualValueSendsNothing()
    {
        using var rig = new Rig();
        List<object> messages = rig.RecordAll();
        var shovel = new EditorTool { Tool = EditorToolType.Shovel };
        var place = new EditorActionPlace(false, static (_, _) => new SinkInstance());

        rig.Modes.SelectTool(shovel);
        rig.Modes.SelectTool(new EditorTool { Tool = EditorToolType.Shovel });
        rig.Modes.SetAction(place);
        rig.Modes.SetAction(place);
        rig.Modes.HighlightSplit(3);
        rig.Modes.HighlightSplit(3);
        rig.Modes.SwitchMode(EditorMode.Geometry);

        CollectionAssert.AreEqual(
            new object[]
            {
                new ToolChangedMessage(rig.InitialTool, shovel),
                new ActionChangedMessage(null, place),
                new HighlightedSplitChangedMessage(0, 3)
            },
            messages);
        Assert.AreSame(shovel, rig.Modes.Tool);
        Assert.AreSame(place, rig.Modes.Action);
        Assert.AreEqual(3, rig.Modes.HighlightedSplit);
    }

    [TestMethod]
    public void AToolThatDiffersOnlyInItsGridSize_IsAnotherTool()
    {
        using var rig = new Rig();
        List<ToolChangedMessage> changes = rig.Record<ToolChangedMessage>();

        rig.Modes.SelectTool(new EditorTool { Tool = EditorToolType.GridPaint, GridSize = PaintGridSize.Grid2x2 });
        rig.Modes.SelectTool(new EditorTool { Tool = EditorToolType.GridPaint, GridSize = PaintGridSize.Grid4x4 });

        Assert.AreEqual(2, changes.Count);
        Assert.AreEqual(PaintGridSize.Grid4x4, rig.Modes.Tool.GridSize);
    }

    [TestMethod]
    public void EachModeGetsBackTheToolThatItUsedLast_AlsoInANewRun()
    {
        using var rig = new Rig();

        rig.Modes.SelectTool(new EditorTool { Tool = EditorToolType.Shovel });
        rig.Modes.SwitchMode(EditorMode.ObjectPlacement);
        rig.Modes.SelectTool(new EditorTool { Tool = EditorToolType.Pencil });
        rig.Modes.SwitchMode(EditorMode.Geometry);

        Assert.AreEqual(EditorToolType.Shovel, rig.Modes.Tool.Tool);

        rig.Modes.SwitchMode(EditorMode.ObjectPlacement);

        Assert.AreEqual(EditorToolType.Pencil, rig.Modes.Tool.Tool);

        var nextRun = new ModeService(new StrongReferenceMessenger(), rig.Settings, new NotificationService(new StrongReferenceMessenger()), rig.Host);

        Assert.AreEqual(EditorMode.Geometry, nextRun.Mode);
        Assert.AreEqual(EditorToolType.Shovel, nextRun.Tool.Tool, "A new run starts in the geometry mode with the tool that it used last.");
    }

    [TestMethod]
    public void AppliedSettingsSelectTheToolThatTheyKeep_TheOneOfTheTexturingModesInEveryModeButTheGeometryMode()
    {
        using var rig = new Rig();
        List<ToolChangedMessage> changes = rig.Record<ToolChangedMessage>();

        rig.Modes.SwitchMode(EditorMode.ObjectPlacement);
        _ = rig.Settings.SetAsync(UiStateSettings.LastTexturingTool, ToolState.From(new EditorTool { Tool = EditorToolType.Fill })).Result;
        _ = rig.Settings.SetAsync(UiStateSettings.LastGeometryTool, ToolState.From(new EditorTool { Tool = EditorToolType.Smooth })).Result;
        changes.Clear();
        rig.Messenger.Send(new SettingsAppliedMessage(UpdateKeyboardShortcuts: false, UpdateLayout: false, UpdateToolbarLayout: false));

        Assert.AreEqual(EditorToolType.Fill, rig.Modes.Tool.Tool);
        Assert.AreEqual(1, changes.Count);

        rig.Modes.SwitchMode(EditorMode.Geometry);
        _ = rig.Settings.SetAsync(UiStateSettings.LastGeometryTool, ToolState.From(new EditorTool { Tool = EditorToolType.Flatten })).Result;
        rig.Messenger.Send(new SettingsAppliedMessage(UpdateKeyboardShortcuts: false, UpdateLayout: false, UpdateToolbarLayout: false));

        Assert.AreEqual(EditorToolType.Flatten, rig.Modes.Tool.Tool);
    }

    [TestMethod]
    public void ASwitchBetweenTheMapAndThe3DView_DiscardsTheSectorsWhenTheSettingsSay_TakesTheToolOfTheMode_AndEndsTheHighlight_BeforeItIsAnnounced()
    {
        using var rig = new Rig(discardSelection: true);
        _ = rig.Settings.SetAsync(UiStateSettings.LastTexturingTool, new ToolState(EditorToolType.Fill, true, PaintGridSize.Grid2x2)).Result;
        rig.Selection.SelectSectors(s_area);
        rig.Selection.HighlightSectors(s_area);

        List<object> messages = rig.RecordAll();
        (SectorSelection Sectors, SectorSelection Highlight, EditorToolType Tool)? seen = null;

        rig.Messenger.Register<ModeChangedMessage>(rig, (_, _) => seen = (rig.Selection.Sectors, rig.Selection.HighlightedSectors, rig.Modes.Tool.Tool));
        rig.Modes.SwitchMode(EditorMode.Map2D);

        Assert.AreEqual((SectorSelection.None, SectorSelection.None, EditorToolType.Fill), seen);
        CollectionAssert.AreEqual(
            new[] { typeof(NotificationsClearedMessage), typeof(SectorSelectionChangedMessage), typeof(SectorHighlightChangedMessage), typeof(ToolChangedMessage), typeof(ModeChangedMessage) },
            messages.Select(static message => message.GetType()).ToArray(),
            "The reactions of the switch come in the order in which the editor ran them, and the switch is announced last.");
        Assert.AreEqual(new ModeChangedMessage(EditorMode.Geometry, EditorMode.Map2D), messages[^1]);
    }

    [TestMethod]
    public void ASwitchBetweenTwo3DModes_KeepsTheMessage_AndKeepsTheSectorsWhenTheSettingsSaySo()
    {
        using var rig = new Rig(discardSelection: false);
        rig.Selection.SelectSectors(s_area);
        rig.Selection.HighlightSectors(s_area);

        List<NotificationsClearedMessage> cleared = rig.Record<NotificationsClearedMessage>();

        rig.Modes.SwitchMode(EditorMode.FaceEdit);

        Assert.AreEqual(0, cleared.Count);
        Assert.AreEqual(s_area, rig.Selection.Sectors);
        Assert.AreEqual(SectorSelection.None, rig.Selection.HighlightedSectors, "A switch always ends the highlight.");
    }

    [TestMethod]
    public void AToolIsRememberedForTheModeAndEndsTheHighlight_BeforeItIsAnnounced()
    {
        using var rig = new Rig();
        rig.Modes.SwitchMode(EditorMode.FaceEdit);
        rig.Selection.HighlightSectors(s_area);

        SectorSelection? seen = null;

        rig.Messenger.Register<ToolChangedMessage>(rig, (_, _) => seen = rig.Selection.HighlightedSectors);
        rig.Modes.SelectTool(new EditorTool { Tool = EditorToolType.Group, TextureUVFixer = false });

        Assert.AreEqual(SectorSelection.None, seen);
        Assert.AreEqual(new ToolState(EditorToolType.Group, false, PaintGridSize.Grid2x2), rig.Settings.Get(UiStateSettings.LastTexturingTool));
    }

    [TestMethod]
    public void AToolOfAnExtension_IsATool_ThatNoSettingsRememberOrReplace_AndAnotherModeLeaves()
    {
        using var rig = new Rig();
        List<ToolChangedMessage> changes = rig.Record<ToolChangedMessage>();
        var tool = new ExtensionTool("Test", "Test", new LevelTool("Paint", "Paint", static _ => Task.CompletedTask));

        rig.Modes.SwitchMode(EditorMode.FaceEdit);
        rig.Modes.SelectTool(new EditorTool { Tool = EditorToolType.Selection });
        rig.Modes.SelectTool(new EditorTool { Tool = EditorToolType.Brush });
        rig.Modes.SelectTool(new EditorTool { Tool = EditorToolType.Selection });
        changes.Clear();

        rig.Modes.SelectTool(new EditorTool { Tool = EditorToolType.Selection, ExtensionTool = tool });
        rig.Modes.SelectTool(new EditorTool { Tool = EditorToolType.Selection, ExtensionTool = tool });
        Assert.AreEqual(1, changes.Count);

        rig.Messenger.Send(new SettingsAppliedMessage(UpdateKeyboardShortcuts: false, UpdateLayout: false, UpdateToolbarLayout: false));
        Assert.AreSame(tool, rig.Modes.Tool.ExtensionTool);

        rig.Modes.SelectTool(new EditorTool { Tool = EditorToolType.Selection });
        Assert.IsNull(rig.Modes.Tool.ExtensionTool);
        Assert.AreEqual(2, changes.Count);

        rig.Modes.SelectTool(new EditorTool { Tool = EditorToolType.Brush });
        rig.Modes.SelectTool(new EditorTool { Tool = EditorToolType.Selection, ExtensionTool = tool });
        rig.Modes.SwitchMode(EditorMode.Geometry);
        Assert.IsNull(rig.Modes.Tool.ExtensionTool);
        rig.Modes.SwitchMode(EditorMode.FaceEdit);
        Assert.AreEqual((EditorToolType.Brush, null), (rig.Modes.Tool.Tool, rig.Modes.Tool.ExtensionTool));
    }

    [TestMethod]
    public void RoomsAreRelitAtOnce_OnlyInTheLightingMode()
    {
        using var rig = new Rig();

        foreach (EditorMode mode in Enum.GetValues<EditorMode>())
        {
            rig.Modes.SwitchMode(mode);

            Assert.AreEqual(mode is EditorMode.Lighting, rig.Modes.ShouldRelight(), mode.ToString());
        }
    }

    [TestMethod]
    public void BeforeTheFirstLevel_TheModeAndTheToolChangeAndNoSelectionIsTouched()
    {
        using var rig = new Rig(openLevel: false);
        List<ModeChangedMessage> modes = rig.Record<ModeChangedMessage>();

        rig.Modes.SwitchMode(EditorMode.Lighting);
        rig.Modes.SelectTool(new EditorTool { Tool = EditorToolType.Pencil });

        Assert.AreEqual(1, modes.Count);
        Assert.AreEqual(EditorToolType.Pencil, rig.Modes.Tool.Tool);
    }

    [TestMethod]
    public void TheModeTheToolAndTheActionStayWhenAnotherLevelIsOpened_AndEverySessionSeesTheSameService()
    {
        using var rig = new Rig();
        var place = new EditorActionPlace(true, static (_, _) => new SinkInstance());

        rig.Modes.SwitchMode(EditorMode.ObjectPlacement);
        rig.Modes.SetAction(place);

        LevelSession next = rig.Host.Open(Level.CreateSimpleLevel());

        Assert.AreSame(rig.Modes, next.Services.GetRequiredService<IModeService>());
        Assert.AreEqual(EditorMode.ObjectPlacement, rig.Modes.Mode);
        Assert.AreSame(place, rig.Modes.Action, "The code that replaces the level ends the action; the service keeps it.");
    }

    [TestMethod]
    [DataRow(-1)]
    [DataRow(IModeService.MaxSplit + 1)]
    public void ASplitOutsideTheKeysIsRefused(int split)
    {
        using var rig = new Rig();
        List<HighlightedSplitChangedMessage> changes = rig.Record<HighlightedSplitChangedMessage>();

        _ = Assert.ThrowsException<ArgumentOutOfRangeException>(() => rig.Modes.HighlightSplit(split));
        Assert.AreEqual(0, rig.Modes.HighlightedSplit);
        Assert.AreEqual(0, changes.Count);
    }

    // The service as the program registers it, over settings in memory and the level session host (scope validation on), with a level open unless asked otherwise.
    private sealed class Rig : IDisposable
    {
        private readonly TombEditorSettingsHost _settingsHost = TombEditorSettingsHost.CreateInMemory();
        private readonly ServiceProvider _services;

        public Rig(bool discardSelection = false, bool openLevel = true)
        {
            _ = Settings.SetAsync(InterfaceSettings.DiscardSelectionOnModeSwitch, discardSelection).Result;

            var services = new ServiceCollection();

            services.AddSingleton(Settings);
            _services = services.AddTombEditorMessenger().AddTombEditorNotifications().AddLevelSessionServices().AddTombEditorModes()
                .BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });
            Host = _services.GetRequiredService<ILevelSessionHost>();
            Modes = _services.GetRequiredService<IModeService>();
            InitialTool = Modes.Tool;

            if (openLevel)
                _ = Host.Open(Level.CreateSimpleLevel());
        }

        public ISettings Settings => _settingsHost.Settings;

        public ILevelSessionHost Host { get; }

        public IModeService Modes { get; }

        public EditorTool InitialTool { get; }

        public IMessenger Messenger
            => _services.GetRequiredService<IMessenger>();

        public ISelectionService Selection
            => Host.Current!.Services.GetRequiredService<ISelectionService>();

        public List<TMessage> Record<TMessage>() where TMessage : class
        {
            var messages = new List<TMessage>();

            Messenger.Register<List<TMessage>, TMessage>(messages, static (log, message) => log.Add(message));

            return messages;
        }

        // Records the messages of the mode service and of the reactions of a switch, in the order in which they are sent.
        public List<object> RecordAll()
        {
            var messages = new List<object>();

            Register<ModeChangedMessage>(messages);
            Register<ToolChangedMessage>(messages);
            Register<ActionChangedMessage>(messages);
            Register<HighlightedSplitChangedMessage>(messages);
            Register<NotificationsClearedMessage>(messages);
            Register<SectorSelectionChangedMessage>(messages);
            Register<SectorHighlightChangedMessage>(messages);

            return messages;
        }

        public void Dispose()
        {
            _services.Dispose();
            _settingsHost.Dispose();
        }

        private void Register<TMessage>(List<object> messages) where TMessage : class
            => Messenger.Register<List<object>, TMessage>(messages, static (log, message) => log.Add(message));
    }
}
