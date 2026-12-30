using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.DependencyInjection;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using TestSupport;
using TombEditor.Controls.Panel3D.Gestures;
using TombEditor.Documents;
using TombEditor.Navigation;
using TombEditor.Selection;
using TombEditor.Settings;
using TombEditor.Shell;
using TombEditor.Tests.Infrastructure;
using TombEditor.Tests.KeyBindings;
using TombEditor.Tests.Surfaces;
using TombEditor.Viewport;
using TombLib;
using TombLib.Graphics;
using TombLib.Input;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorEnums.Extensions;
using TombLib.LevelData.SectorStructs;
using TombLib.Rendering;
using TombLib.Utils;
using TombLib.Wad;
using TombLib.WPF.Controls.Rendering;
using TombLib.WPF.Input;
using LevelPanel = TombEditor.Controls.Panel3D.Panel3D;

namespace TombEditor.Tests.Controls.Panel3D;

/// <summary>
/// What each button, key and drag does in the 3D view, with every tool: the messages in their order, how often the view asks for a frame, and what the state is afterwards. The view has no graphics
/// device here, so it has no gizmo; the drags of the gizmo are in <see cref="LevelViewportTests"/>.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class ViewportGestureTests
{
    private const uint KeyDown = 0x0100;
    private const uint KeyUp = 0x0101;
    private const uint KillFocus = 0x0008;
    private const uint MouseMove = 0x0200;
    private const uint LeftDown = 0x0201;
    private const uint LeftUp = 0x0202;
    private const uint LeftDouble = 0x0203;
    private const uint RightDown = 0x0204;
    private const uint RightUp = 0x0205;
    private const uint RightDouble = 0x0206;
    private const uint MiddleDown = 0x0207;
    private const uint MiddleUp = 0x0208;
    private const uint Wheel = 0x020A;

    private static readonly TimeSpan s_timeToLetGo = TimeSpan.FromSeconds(10);

    private static readonly string s_goldens = Path.Combine(Golden.RepositoryRoot, "Tests", "TombEditor.Tests", "Characterization", "Goldens");

    [TestMethod]
    public void EveryGestureDoesWhatItDid_AlsoInASecondLevel() => StaUiThread.Run(static () =>
    {
        using var script = new Script();

        string first = script.Run();
        string firstLevel = script.DescribeLevel();
        Level kept = script.Workspace.Level;

        script.OpenAnotherLevel();

        string second = script.Run();

        Assert.AreNotSame(kept, script.Workspace.Level);
        Golden.Verify(s_goldens, "ViewportGestures", first);
        Assert.AreEqual(first, second, "The view works on the level that is open.");
        Assert.AreEqual(firstLevel, script.DescribeLevel(kept), "The first level is left alone.");
    });

    [TestMethod]
    public void TheViewLetsGoOfALevelThatWasUsedWithEveryGesture()
        => CheckThatTheViewLetsGo(static script =>
        {
            script.Run();
            script.LeaveMenuOpen();
        });

    // The parts that hand something of the level to Windows or WPF, each alone, so that a failure names the one that keeps the level.
    [TestMethod]
    [DataRow("a click")]
    [DataRow("an object that is selected")]
    [DataRow("an object that is dragged out of the view")]
    [DataRow("a menu that was closed")]
    [DataRow("a menu that is still open")]
    public void TheViewLetsGoOfALevelAfter(string use)
        => CheckThatTheViewLetsGo(script => script.Use(use));

    private static void CheckThatTheViewLetsGo(Action<Script> use) => StaUiThread.Run(() =>
    {
        using var script = new Script();
        WeakReference closed = UseLevel(script, use);

        script.OpenAnotherLevel();

        // The menus and the bindings let go when the queued work is done, and a menu that fades out only after some time.
        for (var time = Stopwatch.StartNew(); closed.IsAlive && time.Elapsed < s_timeToLetGo; Thread.Sleep(20))
        {
            SurfaceRig.PumpUntilIdle();
            GC.Collect();
            GC.WaitForPendingFinalizers();
        }

        Assert.IsFalse(closed.IsAlive);
    });

    // No local of the test may hold the level, so this is a call of its own.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference UseLevel(Script script, Action<Script> use)
    {
        // The rig keeps the first one.
        script.OpenAnotherLevel();
        use(script);

        return new WeakReference(script.Workspace.Level);
    }

    private sealed class Script : IDisposable
    {
        private readonly StrongReferenceMessenger _messenger = new();
        private readonly SurfaceRig _rig;
        private readonly LevelPanel _panel;
        private readonly IDisposable _window;
        private readonly IDisposable _requests;
        private readonly PostedKeys _keys = new();
        private readonly FieldInfo _renderPending = typeof(RenderingPanel).GetField("_renderPending", BindingFlags.Instance | BindingFlags.NonPublic)!;
        private readonly FieldInfo _gesture = typeof(LevelPanel).GetField("_gesture", BindingFlags.Instance | BindingFlags.NonPublic)!;
        private readonly FieldInfo _hills = typeof(HeightDragGesture).GetField("_hills", BindingFlags.Instance | BindingFlags.NonPublic)!;
        private readonly FieldInfo _menu = typeof(LevelPanel).GetField("_currentWpfContextMenu", BindingFlags.Instance | BindingFlags.NonPublic)!;

        private ReactionLog _log = new();
        private FixtureHandles _handles;
        private Dictionary<string, string> _state = [];
        private bool _inStep;
        private List<string>? _unordered;

        public Script()
        {
            // The recorder registers before every view, so it hears a message before what the views do with it.
            foreach (Type message in typeof(ISelectionService).Assembly.GetTypes().Where(static type => type.IsClass && type.Name.EndsWith("Message", StringComparison.Ordinal)))
                typeof(Script).GetMethod(nameof(Hear), BindingFlags.Instance | BindingFlags.NonPublic)!.MakeGenericMethod(message).Invoke(this, null);

            _rig = SurfaceRig.Create(configure: services => services.AddSingleton<IMessenger>(_messenger));
            _handles = _rig.Handles;
            _requests = Workspace.Get<ShellCommands>().Attach(new RequestWindow(HearRequest, _rig.Window));
            _panel = ViewportRig.CreatePanel(_rig, (instance, _) => _log.Add("the window of " + instance.GetType().Name + " opens"));
            _window = ViewportRig.Show(_panel);
            _panel.ResetCamera(forceNewCamera: true);
            _keys.Hold();

            Set(ViewportSettings.CursorWarping, false);
            Set(ViewportSettings.AnimateCameraOnReset, false);
            Set(ViewportSettings.AnimateCameraOnRelocation, false);
            Set(ViewportSettings.AnimateCameraOnDoubleClickRoomSwitch, false);
            Set(ViewportSettings.AnimateGhostBlockUnfolding, false);
            Set(ViewportSettings.AutoswitchCurrentRoom, false);
            Set(ViewportSettings.SelectObjectsInAnyRoom, true);
            Set(ViewportSettings.AutoBookmarkSelectedObject, true);
        }

        public Workspace Workspace => _rig.Workspace;

        public void OpenAnotherLevel()
        {
            (Level level, _handles) = FixtureLevel.CreateLevel();
            Workspace.Open(level);
        }

        public string DescribeLevel(Level? level = null)
            => string.Join('\n', (level ?? Workspace.Level).ExistingRooms.Select(room => $"{room.Name} {room.Position} {HeightsOf(room)} {string.Join(',', room.Objects.Select(static instance => instance.Position))}"));

        // The state before the first step is the same for both levels.
        public string Run()
        {
            _log = new ReactionLog();
            Set(UiStateSettings.ObjectBrushRadius, Level.SectorSizeUnit * 0.5f);
            Set(UiStateSettings.ObjectBrushDensity, 1.0f);
            Set(UiStateSettings.ObjectBrushRotation, 0.0f);
            Set(UiStateSettings.ObjectBrushRandomizeRotation, false);
            Set(UiStateSettings.ObjectBrushRandomizeScale, false);
            Set(UiStateSettings.ObjectBrushFollowMouseDirection, false);
            Set(UiStateSettings.ObjectBrushPlaceInAdjacentRooms, false);
            Workspace.Modes.SwitchMode(EditorMode.Geometry);
            Use(EditorToolType.Selection);
            Workspace.Modes.SetAction(null);
            Workspace.Get<RoomNavigation>().SelectRoom(_handles.Annex);
            Workspace.Get<RoomNavigation>().SelectRoom(_handles.Hall);
            Workspace.Selection.SelectObject(null);
            Workspace.Selection.SelectSectors(SectorSelection.None);
            Workspace.Selection.HighlightSectors(SectorSelection.None);
            Workspace.Picks.SetBookmark(null);
            Workspace.Picks.ChooseItems([]);
            Workspace.Undo.ClearAll();
            _panel.ShowAllRooms = false;
            _panel.ShowPortals = false;
            _panel.ShowStatics = _panel.ShowMoveables = _panel.ShowOtherObjects = _panel.ShowVolumes = _panel.ShowGhostBlocks = _panel.ShowImportedGeometry = false;
            LookAt(_handles.Hall);
            _state = Describe();

            SelectSectors();
            UseTheOtherButtons();
            ClickObjects();
            EditGeometry();
            Texture();
            PlaceObjects();
            UseTheBrush();
            UseKeysAndCameras();
            DragWithKeys();
            DigRooms();
            FlattenExtraSplits();
            UseHalvesOfSplitSectors();
            FillSectors();
            DragObjectsOutAndIn();

            return _log.ToString();
        }

        private void SelectSectors()
        {
            Step("the pointer moves over the floor", () => Move((2, 3), (4, 6)));
            Step("a sector is clicked", () => Click(2, 3));
            Step("the selected sector is clicked again", () => Click(2, 3));
            Step("and again", () => Click(2, 3));
            Step("the pointer trembles during a click", () => Press(LeftDown, 1, At(4, 6), At(4, 6) + 2, LeftUp));
            Step("a rectangle is dragged", () => Drag((2, 5), (4, 6), (5, 8)));
            Step("a sector is added with Ctrl and Shift", () => With(() => Click(7, 3), control: true, shift: true));
            Step("a sector is taken out with Ctrl and Shift", () => With(() => Click(4, 6), control: true, shift: true));
            Step("sectors are added by a drag with Ctrl and Shift", () => With(() => Drag((7, 6), (8, 7), (8, 8)), control: true, shift: true));
            Step("a sector outside is clicked with Shift", () => With(() => Click(6, 1), shift: true));
            Step("a sector outside is clicked with Alt", () => With(() => Click(1, 8), alt: true));
            Step("a sector is selected for the next ones", () => Click(5, 5));
            Step("the selected sector is clicked with Shift", () => With(() => Click(5, 5), shift: true));
            Step("the selected sector is clicked with Alt", () => With(() => Click(5, 5), alt: true));
            Step("that is undone", () => Workspace.Undo.Undo());
            Step("objects are selected by a drag with Ctrl", () => With(() => Drag((1, 1), (3, 3), (8, 8)), control: true));
            Step("the place beside the room is clicked", () => Press(LeftDown, 1, Outside, LeftUp));
            Step("a sector is selected", () => Click(6, 6));
            Step("the place beside the room is pressed and left again", () => Press(LeftDown, 1, Outside, Outside + 12, LeftUp));
            Step("the pointer leaves the room during a drag", () => Press(LeftDown, 1, At(3, 7), At(5, 7), Outside, LeftUp));
            Step("the right button is used during a drag", () =>
            {
                Send(LeftDown, 1, At(2, 6));
                Send(RightDown, 3, At(2, 6));
                Send(MouseMove, 3, At(4, 6));
                Send(RightUp, 1, At(4, 6));
                Send(MouseMove, 1, At(4, 7));
                Send(LeftUp, 0, At(4, 7));
            });
        }

        private void UseTheOtherButtons()
        {
            Step("the right button turns the camera", () => Press(RightDown, 2, At(3, 3), At(3, 3) + 30, RightUp));
            LookAt(_handles.Hall);
            Step("the right button with Shift moves the camera", () => With(() => Press(RightDown, 2 | 4, At(3, 3), At(3, 3) + 30, RightUp), shift: true));
            LookAt(_handles.Hall);
            Step("the right button with Ctrl zooms", () => With(() => Press(RightDown, 2 | 8, At(3, 3), At(3, 3) + (30 << 16), RightUp), control: true));
            LookAt(_handles.Hall);
            Step("the middle button moves the camera", () => Press(MiddleDown, 16, At(3, 3), At(3, 3) + 30, MiddleUp));
            LookAt(_handles.Hall);
            Step("the wheel zooms", () => Send(Wheel, 120 << 16, ToScreen(At(3, 3))));
            Step("the right button is clicked twice", () => { Send(RightDouble, 2, At(3, 3)); Send(RightUp, 0, At(3, 3)); CloseMenu(); });
            LookAt(_handles.Hall);
            Step("a selected sector is clicked with the right button", () => { Click(4, 6); OpenMenu(At(4, 6), 0); });
            Step("a sector that is not selected is clicked with the right button", () => OpenMenu(At(7, 3), 3));
            Step("the right button is dragged a little more", () => OpenMenu(At(7, 3), 5));
            LookAt(_handles.Hall);

            _panel.ShowAllRooms = true;
            LookAt(_handles.Annex);
            Step("another room is clicked", () => Press(LeftDown, 1, At(5, 5, _handles.Annex), LeftUp));
            Step("another room is clicked twice with Shift", () => With(() => ClickTwice(At(5, 5, _handles.Annex)), shift: true));
            Step("another room is clicked twice", () => ClickTwice(At(5, 5, _handles.Annex)));
            Step("the room is clicked twice", () => ClickTwice(At(5, 5, _handles.Annex)));
            Set(ViewportSettings.AutoswitchCurrentRoom, true);
            LookAt(_handles.Hall);
            Step("another room is clicked, which selects it with the option", () => Press(LeftDown, 1, At(3, 3), LeftUp));
            Set(ViewportSettings.AutoswitchCurrentRoom, false);
            _panel.ShowAllRooms = false;
            Workspace.Get<RoomNavigation>().SelectRoom(_handles.Hall);
            LookAt(_handles.Hall);
        }

        private void ClickObjects()
        {
            _panel.ShowOtherObjects = true;
            _panel.ShowMoveables = true;
            Step("an object is clicked", () => Press(LeftDown, 1, At(_handles.Sink!), LeftUp));
            Step("another object is clicked with Ctrl", () => With(() => Press(LeftDown, 1, At(_handles.Camera!), LeftUp), control: true));
            Step("it is clicked with Ctrl again", () => With(() => Press(LeftDown, 1, At(_handles.Camera!), LeftUp), control: true));
            Step("an object is clicked with Alt", () => With(() => Press(LeftDown, 1, At(_handles.Door), LeftUp), alt: true));
            Step("an object is clicked twice", () => ClickTwice(At(_handles.Camera!)));
            Step("an object is clicked twice with Shift", () => With(() => ClickTwice(At(_handles.Camera!)), shift: true));
            Step("an object is clicked with the right button", () => OpenMenu(At(_handles.Camera!), 0));
            Step("the place beside the room is clicked with an object selected", () => Press(LeftDown, 1, Outside, LeftUp));
            _panel.ShowOtherObjects = false;
            _panel.ShowMoveables = false;
        }

        private void EditGeometry()
        {
            foreach (EditorToolType tool in new[] { EditorToolType.Brush, EditorToolType.Pencil, EditorToolType.Shovel, EditorToolType.Smooth, EditorToolType.Flatten })
            {
                Use(tool);
                Step($"{tool}: sectors are painted", () => Drag((6, 6), (7, 6), (7, 6), (7, 7)));
                Step($"{tool}: sectors are painted with Ctrl", () => With(() => Drag((6, 6), (7, 6)), control: true));
                Step($"{tool}: a sector is clicked with Alt", () => With(() => Click(6, 7), alt: true));
                Step($"{tool}: a sector is clicked with Shift", () => With(() => Click(6, 7), shift: true));
                Step($"{tool}: it is undone", () => UndoAll());
            }

            Use(EditorToolType.Selection);
            Drag((5, 6), (7, 8));

            foreach (EditorToolType tool in new[] { EditorToolType.Drag, EditorToolType.Ramp, EditorToolType.QuarterPipe, EditorToolType.HalfPipe, EditorToolType.Bowl, EditorToolType.Pyramid, EditorToolType.Terrain })
            {
                Use(tool);
                Step($"{tool}: the selected sectors are dragged", () => Press(LeftDown, 1, At(6, 7), At(6, 7) - (10 << 16), At(6, 7) - (40 << 16), At(6, 7) - (70 << 16), LeftUp), describesHeights: tool != EditorToolType.Terrain);
                Step($"{tool}: they are dragged with Ctrl", () => With(() => Press(LeftDown, 1, At(6, 7), At(6, 7) - (40 << 16), LeftUp), control: true), describesHeights: tool != EditorToolType.Terrain);
                Step($"{tool}: a split is dragged", () =>
                {
                    Workspace.Modes.HighlightSplit(3);
                    Press(LeftDown, 1, At(6, 7), At(6, 7) + (40 << 16), LeftUp);
                    Workspace.Modes.HighlightSplit(0);
                }, describesHeights: tool != EditorToolType.Terrain);
                Step($"{tool}: another sector is clicked", () => Click(2, 7), describesHeights: tool != EditorToolType.Terrain);
                Step($"{tool}: it is undone", () => { UndoAll(); Workspace.Selection.SelectSectors(new SectorSelection { Start = new VectorInt2(5, 6), End = new VectorInt2(7, 8) }); });
            }

            Step("the tool is switched during a drag", () =>
            {
                Use(EditorToolType.Drag);
                Send(LeftDown, 1, At(6, 7));
                Send(MouseMove, 1, At(6, 7) - (30 << 16));
                Use(EditorToolType.Ramp);
                Send(MouseMove, 1, At(6, 7) - (60 << 16));
                Send(LeftUp, 0, At(6, 7) - (60 << 16));
            });
            Step("the mode is switched during a drag", () =>
            {
                Use(EditorToolType.Drag);
                Send(LeftDown, 1, At(6, 7));
                Send(MouseMove, 1, At(6, 7) - (30 << 16));
                Workspace.Modes.SwitchMode(EditorMode.FaceEdit);
                Send(MouseMove, 1, At(6, 7) - (60 << 16));
                Send(LeftUp, 0, At(6, 7) - (60 << 16));
                Workspace.Modes.SwitchMode(EditorMode.Geometry);
            });
            Step("the focus is lost during a drag", () =>
            {
                Use(EditorToolType.Drag);
                Send(LeftDown, 1, At(6, 7));
                Send(MouseMove, 1, At(6, 7) - (30 << 16));
                Send(KillFocus, 0, 0);
                Send(MouseMove, 0, At(6, 7) - (60 << 16));
            });
            Step("that is undone", UndoAll);
            Step("a room is dug", () =>
            {
                Use(EditorToolType.PortalDigger);
                Workspace.Selection.SelectSectors(new SectorSelection { Start = new VectorInt2(6, 7), End = new VectorInt2(7, 8) });
                Press(LeftDown, 1, At(6, 7), At(6, 7) + (20 << 16), At(6, 7) + (40 << 16), LeftUp);
            });
            Step("that is undone", UndoAll);
            Use(EditorToolType.Selection);
        }

        private void Texture()
        {
            Workspace.Modes.SwitchMode(EditorMode.FaceEdit);
            Workspace.Selection.SelectSectors(SectorSelection.None);
            Workspace.Picks.SelectTexture(new TextureArea { Texture = _handles.Texture, TexCoord1 = new(16, 0), TexCoord2 = new(16, 16), TexCoord3 = new(0, 16) });

            foreach (EditorToolType tool in new[] { EditorToolType.Brush, EditorToolType.Pencil, EditorToolType.Fill, EditorToolType.Group, EditorToolType.GridPaint })
            {
                Use(tool);
                Step($"{tool}: the pointer moves over the floor", () => Move((6, 6), (6, 6), (7, 6)));
                Step($"{tool}: faces are painted", () => Drag((6, 6), (7, 6), (7, 6), (8, 8)));
                Step($"{tool}: a face is clicked with Shift", () => With(() => Click(6, 6), shift: true));
                Step($"{tool}: a face is clicked with Ctrl", () => With(() => Click(6, 6), control: true));
                Step($"{tool}: a face is clicked with Alt", () => With(() => Click(6, 6), alt: true));
                Step($"{tool}: the pointer leaves the room", () => Send(MouseMove, 0, Outside));
                Step($"{tool}: it is undone", UndoAll);
            }

            Workspace.Modes.SwitchMode(EditorMode.Lighting);
            Set(ViewportSettings.AllowTexturingInLightingMode, false);
            Use(EditorToolType.Brush);
            Step("faces are painted in the lighting mode, which the option forbids", () => Drag((6, 6), (7, 6)));
            Set(ViewportSettings.AllowTexturingInLightingMode, true);
            Step("faces are painted in the lighting mode, which the option allows", () => Drag((6, 6), (7, 6)));
            Step("that is undone", UndoAll);
            Use(EditorToolType.Selection);
            Workspace.Modes.SwitchMode(EditorMode.Geometry);
        }

        private void PlaceObjects()
        {
            Step("an object is waiting for its place", () => Workspace.Modes.SetAction(new EditorActionPlace(false, static (_, _) => new SinkInstance())));
            Step("it is placed", () => Click(6, 6));
            Step("objects are placed one after the other", () =>
            {
                Workspace.Modes.SetAction(new EditorActionPlace(true, static (_, _) => new SinkInstance()));
                Click(6, 7);
                Click(7, 7);
                Workspace.Modes.SetAction(null);
            });
            Step("they are undone", UndoAll);
            Step("the camera is waiting for its place", () => Workspace.Modes.SetAction(new EditorActionRelocateCamera()));
            Step("it is placed", () => Click(6, 6));
            Workspace.Modes.SetAction(null);
            LookAt(_handles.Hall);
        }

        private void UseTheBrush()
        {
            Workspace.Modes.SwitchMode(EditorMode.ObjectPlacement);
            Workspace.Picks.ChooseItems([new WadStatic(new WadStaticId(3))]);

            foreach (EditorToolType tool in new[] { EditorToolType.Pencil, EditorToolType.Line, EditorToolType.ObjectSelection, EditorToolType.ObjectDeselection, EditorToolType.Eraser })
            {
                Use(tool);
                Step($"{tool}: the pointer moves over the floor", () => Move((6, 6), (6, 7)));
                Step($"{tool}: a stroke is made", () => Drag((6, 5), (6, 6), (6, 7), (6, 8)));
                Step($"{tool}: a stroke starts beside the room", () => Press(LeftDown, 1, Outside, At(6, 6), LeftUp));
            }

            // The eraser takes the objects from a set, which has no order.
            Step("the strokes are undone", UndoAll, ordered: false);
            Use(EditorToolType.Pencil);
            Step("the radius follows the pointer with Shift", () => With(() => Move((6, 6), (6, 7), (7, 7)), shift: true));
            Step("the pointer goes on without a key", () => Move((6, 6)));
            Step("the density follows the pointer with Ctrl and Shift", () => With(() => Move((6, 6), (6, 7), (7, 7)), control: true, shift: true));
            Step("the pointer goes on without a key", () => Move((6, 6)));
            Step("the rotation follows the pointer with Alt", () => With(() => Move((6, 6), (6, 7), (7, 7)), alt: true));
            Step("the pointer goes on without a key", () => Move((6, 6)));
            Step("the wheel is turned with Alt", () => With(() => Send(Wheel, 120 << 16, ToScreen(At(6, 6))), alt: true));
            Step("the wheel is turned with Shift", () => With(() => Send(Wheel, 120 << 16, ToScreen(At(6, 6))), shift: true));
            Step("the wheel is turned with Ctrl and Shift", () => With(() => Send(Wheel, 120 << 16, ToScreen(At(6, 6))), control: true, shift: true));
            Step("the wheel is turned a little with Alt", () => With(() => Send(Wheel, 40 << 16, ToScreen(At(6, 6))), alt: true));
            Use(EditorToolType.Selection);
            Workspace.Modes.SwitchMode(EditorMode.Geometry);
            LookAt(_handles.Hall);
        }

        private void UseKeysAndCameras()
        {
            Step("the highlight of a split ends with its key", () =>
            {
                Workspace.Modes.HighlightSplit(2);
                Send(KeyDown, 0x26, 0);
                Send(KeyUp, 0x26, 0);
            });
            Step("the highlight of a split ends with the focus", () => Send(KillFocus, 0, 0));
            Step("a camera is previewed", () => Workspace.Get<ICameraRequests>().ToggleCameraPreview(true, _handles.Camera));
            Step("the pointer moves during the preview", () => Move((4, 4), (5, 5)));
            Step("a click ends the preview", () => Click(4, 4));
            Step("the flight starts", () => Workspace.Get<ICameraRequests>().ToggleFlyMode(true));
            Step("the mouse does nothing during the flight", () =>
            {
                Send(MouseMove, 0, At(4, 4));
                Send(LeftDown, 1, At(4, 4));
                Send(LeftUp, 0, At(4, 4));
            });
            Step("the flight ends", () => Workspace.Get<ICameraRequests>().ToggleFlyMode(false));
            LookAt(_handles.Hall);
            Step("the camera goes to a sector", () => Workspace.Get<ICameraRequests>().MoveCameraToSector(new VectorInt2(3, 4)));
            Step("the camera is reset", () => Workspace.Get<ICameraRequests>().ResetCamera());
            LookAt(_handles.Hall);
        }

        // The drag tools with the keys that change how they work. A height map that is the same everywhere takes the place of the random one of the terrain.
        private void DragWithKeys()
        {
            var sectors = new SectorSelection { Start = new VectorInt2(5, 6), End = new VectorInt2(7, 8), Arrow = ArrowType.EdgeN };

            foreach (EditorToolType tool in new[] { EditorToolType.Drag, EditorToolType.Ramp, EditorToolType.QuarterPipe, EditorToolType.HalfPipe, EditorToolType.Bowl, EditorToolType.Pyramid, EditorToolType.Terrain })
            {
                Use(tool);

                foreach ((string keys, bool shift, bool alt) in new[] { ("no key", false, false), ("Alt", false, true), ("Shift", true, false) })
                {
                    Workspace.Selection.SelectSectors(sectors);
                    Step($"{tool}: sectors with an arrow are dragged with {keys}", () => With(() =>
                    {
                        Send(LeftDown, 1, At(6, 7));

                        if (_gesture.GetValue(_panel) is HeightDragGesture drag && _hills.GetValue(drag) is float[,] map)
                            MemoryMarshal.CreateSpan(ref map[0, 0], map.Length).Fill(1.0f);

                        Send(MouseMove, 1, At(6, 7) - (40 << 16));
                        Send(MouseMove, 1, At(6, 7) - (100 << 16));
                        Send(LeftUp, 0, At(6, 7) - (100 << 16));
                    }, shift: shift, alt: alt));
                    UndoUnseen();
                }
            }

            Use(EditorToolType.Selection);
        }

        private void DigRooms()
        {
            // The floor and the ceiling are uneven there, so it shows when Alt makes them flat.
            var area = new RectangleInt2(6, 6, 7, 7);
            float middle = Room.DefaultHeight * 0.5f;

            foreach ((string side, float rotation, float height) in new[] { ("floor", 1.35f, 0.0f), ("ceiling", -1.35f, Room.DefaultHeight) })
            {
                LookAt(_handles.Hall, rotation, 0.0f, height);
                nint outwards = side == "floor" ? 30 << 16 : -(30 << 16);

                Dig(side, area, new Vector3(6.4f, height, 6.4f), outwards);
                Dig(side + " with Shift", area, new Vector3(6.4f, height, 6.4f), outwards, shift: true);
                Dig(side + " with Ctrl", area, new Vector3(6.4f, height, 6.4f), outwards, control: true);
                Dig(side + " with Alt", area, new Vector3(6.4f, height, 6.4f), outwards, alt: true);
            }

            foreach ((string side, float rotation, RectangleInt2 wall, Vector3 point) in new[]
            {
                ("south wall", 0.0f, new RectangleInt2(6, 0, 7, 0), new Vector3(6.5f, middle, 1.0f)),
                ("west wall", MathF.PI * 0.5f, new RectangleInt2(0, 6, 0, 7), new Vector3(1.0f, middle, 6.5f)),
                ("north wall", MathF.PI, new RectangleInt2(6, 9, 7, 9), new Vector3(6.5f, middle, 9.0f)),
                ("east wall", MathF.PI * 1.5f, new RectangleInt2(9, 6, 9, 7), new Vector3(9.0f, middle, 6.5f))
            })
            {
                LookAt(_handles.Hall, 0.0f, rotation, middle);
                Dig(side, wall, point, -(30 << 16));

                if (rotation == 0.0f)
                {
                    Dig(side + " and dragged against the room", wall, point, 30 << 16);
                    Dig(side + " with Shift", wall, point, -(30 << 16), shift: true);
                    Dig(side + " with Ctrl", wall, point, -(30 << 16), control: true);
                    Dig(side + " with Alt", wall, point, -(30 << 16), alt: true);
                }
            }

            Use(EditorToolType.Selection);
            LookAt(_handles.Hall);
        }

        // Digs a room at a side of the hall; the point is in sectors, but for its height.
        private void Dig(string side, RectangleInt2 area, Vector3 point, nint move, bool control = false, bool shift = false, bool alt = false)
        {
            nint start = At(_handles.Hall.WorldPos + new Vector3(point.X * Level.SectorSizeUnit, point.Y, point.Z * Level.SectorSizeUnit));

            Use(EditorToolType.PortalDigger);
            Workspace.Selection.SelectSectors(new SectorSelection { Region = area });
            HashSet<Room> before = [.. Workspace.Level.ExistingRooms];
            Step("a room is dug at the " + side, () =>
            {
                With(() => Press(LeftDown, 1, start, start + move, start + 2 * move, LeftUp), control, shift, alt);

                foreach (Room room in Workspace.Level.ExistingRooms.Except(before))
                    _log.Add($"  {room.Name}: {room.NumXSectors} by {room.NumZSectors} sectors at {room.Position}, heights {room.GetLowestCorner()} to {room.GetHighestCorner()}");
            });

            if (alt)
                Step("that is undone", UndoAll);
            else
                UndoUnseen();
        }

        // A sector that is made flat loses the extra splits of the surface that is painted, and only those.
        private void FlattenExtraSplits()
        {
            foreach (bool floor in new[] { true, false })
            {
                float height = floor ? 0.0f : Room.DefaultHeight;

                LookAt(_handles.Hall, floor ? 1.35f : -1.35f, 0.0f, height);

                foreach (int x in new[] { 6, 7, 8 })
                {
                    _handles.Hall.Sectors[x, 5].ExtraFloorSplits.AddRange([new SectorSplit(-256), new SectorSplit(-512)]);
                    _handles.Hall.Sectors[x, 5].ExtraCeilingSplits.Add(new SectorSplit(Room.DefaultHeight + 256));
                }

                Use(EditorToolType.Flatten);
                Workspace.Selection.SelectSectors(SectorSelection.None);
                Step($"Flatten: {(floor ? "floors" : "ceilings")} with extra splits are painted", () =>
                {
                    Press(LeftDown, 1, At(6, 5, height), At(7, 5, height), LeftUp);
                    TellSplits();
                });
                Step("that is undone", () =>
                {
                    UndoAll();
                    TellSplits();
                });

                foreach (int x in new[] { 6, 7, 8 })
                {
                    _handles.Hall.Sectors[x, 5].ExtraFloorSplits.Clear();
                    _handles.Hall.Sectors[x, 5].ExtraCeilingSplits.Clear();
                }
            }

            Use(EditorToolType.Selection);
            LookAt(_handles.Hall);

            void TellSplits()
            {
                foreach (int x in new[] { 6, 7, 8 })
                    _log.Add($"  sector {x}: {_handles.Hall.Sectors[x, 5].ExtraFloorSplits.Count} floor splits, {_handles.Hall.Sectors[x, 5].ExtraCeilingSplits.Count} ceiling splits");
            }
        }

        // Clicks and drags on each half of the four splits, on the floor and on the ceiling.
        private void UseHalvesOfSplitSectors()
        {
            DiagonalSplit[] splits = [DiagonalSplit.XnZp, DiagonalSplit.XpZp, DiagonalSplit.XpZn, DiagonalSplit.XnZn];
            Room hall = _handles.Hall;

            Step("sectors are split", () =>
            {
                for (int index = 0; index < splits.Length; index++)
                {
                    Sector sector = hall.Sectors[1 + 2 * index, 8];

                    (sector.Floor.DiagonalSplit, sector.Ceiling.DiagonalSplit) = (splits[index], splits[index]);
                    sector.Floor.SetHeight(splits[index].GetApex(), 512);
                    sector.Ceiling.SetHeight(splits[index].GetApex(), Room.DefaultHeight - 512);
                }

                hall.BuildGeometry();
            });

            foreach (bool floor in new[] { true, false })
            {
                LookAt(hall, floor ? 1.35f : -1.35f, 0.0f, floor ? 0.0f : Room.DefaultHeight);

                for (int index = 0; index < splits.Length; index++)
                {
                    int x = 1 + 2 * index;

                    foreach (SurfaceHalf half in new[] { SurfaceHalf.Main, SurfaceHalf.Step })
                    {
                        string name = $"the {half} half of the {(floor ? "floor" : "ceiling")} split {splits[index]}";
                        nint point = AtHalf(x, floor, half);

                        if (index == 0)
                        {
                            foreach (bool halves in new[] { true, false })
                            {
                                Set(ViewportSettings.SelectSplitSectorHalves, halves);
                                Workspace.Selection.SelectSectors(SectorSelection.None);
                                Step($"{name} is clicked twice, with the option {(halves ? "on" : "off")}", () =>
                                {
                                    Press(LeftDown, 1, point, LeftUp);
                                    _log.Add("  selected: " + Workspace.Selection.Sectors.Region.PartAt(x, 8));
                                    Press(LeftDown, 1, point, LeftUp);
                                });
                            }

                            Set(ViewportSettings.SelectSplitSectorHalves, true);
                        }

                        Use(EditorToolType.Drag);
                        Workspace.Selection.SelectSectors(new SectorSelection { Start = new VectorInt2(x, 8), End = new VectorInt2(x, 8) });
                        Step($"{name} is dragged", () =>
                        {
                            Press(LeftDown, 1, point, point - (40 << 16), LeftUp);
                            _log.Add("  floor " + Describe(hall.Sectors[x, 8].Floor));
                            _log.Add("  ceiling " + Describe(hall.Sectors[x, 8].Ceiling));
                        }, describesHeights: false);
                        UndoUnseen();
                        Use(EditorToolType.Selection);
                    }
                }
            }

            LookAt(hall);

            static string Describe(SectorSurface surface)
                => $"{surface.XnZp}/{surface.XpZp}/{surface.XpZn}/{surface.XnZn}{(surface.StepHalfDetached ? ", detached" : string.Empty)}";
        }

        // Each cell of the fill is one sector here and holds one place, so the number of the objects does not depend on where in the sectors they come to lie.
        private void FillSectors()
        {
            Workspace.Modes.SwitchMode(EditorMode.ObjectPlacement);
            Set(UiStateSettings.ObjectBrushDensity, 1.0f);
            Use(EditorToolType.Fill);
            Workspace.Selection.SelectSectors(new SectorSelection { Region = SectorRegion.FromRectangles([new RectangleInt2(6, 6, 6, 6), new RectangleInt2(8, 6, 8, 6)]) });
            Step("Fill: the selected sectors are filled", () =>
            {
                Click(1, 1);
                _log.AddRange(_handles.Hall.Objects.OfType<StaticInstance>().Skip(1).Select(static item => $"  in sector {item.SectorPosition}").Order(StringComparer.Ordinal));
            });
            Step("that is undone", UndoAll);
            Use(EditorToolType.Selection);
            Workspace.Modes.SwitchMode(EditorMode.Geometry);
        }

        private void DragObjectsOutAndIn()
        {
            _panel.ShowOtherObjects = true;
            Step("a camera is dragged out of the view", () => DragOut(_handles.Camera!));
            Step("a light is dragged out of the view, which it cannot", () => DragOut(_handles.Light!));
            _panel.ShowOtherObjects = false;

            var item = new WadStatic(new WadStaticId(3));
            var moveable = new WadMoveable(new WadMoveableId(10));

            Step("an item is dropped", () => Drop(item, At(6, 6)));
            Step("a moveable is dropped", () => Drop(moveable, At(6, 6)));
            Step("an imported geometry is dropped", () => Drop(_handles.Imported!.Model, At(6, 6)));
            Step("two items are dropped together", () => Drop(new IWadObject[] { item, moveable }, At(7, 6)));
            Step("a list of one item is dropped", () => Drop(new IWadObject[] { item }, At(7, 6)));
            Step("something else is dropped", () => Drop("text", At(7, 6)));
            Step("an item is dropped beside the room", () => Drop(item, Outside));
            Step("they are undone", UndoAll);

            _panel.ShowAllRooms = true;
            LookAt(_handles.Annex);
            Step("an item is dropped into another room", () => Drop(item, At(5, 5, _handles.Annex)));
            Set(ViewportSettings.AutoswitchCurrentRoom, true);
            Step("an item is dropped into another room, which selects it with the option", () => Drop(item, At(5, 5, _handles.Annex)));
            Set(ViewportSettings.AutoswitchCurrentRoom, false);
            _panel.ShowAllRooms = false;
            UndoUnseen();
        }

        // The drag asks at once whether it goes on, and Escape or the answer ends it, so it neither waits for the mouse nor reaches a window.
        private void DragOut(PositionBasedObjectInstance instance)
        {
            QueryContinueDragEventHandler cancel = (_, e) =>
            {
                _log.Add("(an object is dragged)");
                (e.Action, e.Handled) = (DragAction.Cancel, true);
            };

            _panel.QueryContinueDrag += cancel;

            try
            {
                Send(LeftDown, 1, At(instance));
                PostedKeys.Post(_panel.Handle, PostedKeys.WmKeyDown, 0x1B);
                Send(MouseMove, 1, Outside);
                Send(LeftUp, 0, Outside);
            }
            finally
            {
                _panel.QueryContinueDrag -= cancel;
            }
        }

        private void Drop(object data, nint position)
        {
            var transfer = new WpfDataTransfer();

            transfer.SetData(data);

            System.Drawing.Point screen = _panel.PointToScreen(new System.Drawing.Point((short)position, (short)(position >> 16)));
            var drag = new PointerDragEventArgs(transfer, 0, screen.X, screen.Y, TransferEffects.All, TransferEffects.None);
            HashSet<ObjectInstance> before = [.. Workspace.Level.ExistingRooms.SelectMany(static room => room.Objects)];

            foreach (string handler in new[] { "OnDragEnter", "OnDragDrop" })
                typeof(LevelPanel).GetMethod(handler, BindingFlags.Instance | BindingFlags.NonPublic, [typeof(PointerDragEventArgs)])!.Invoke(_panel, [drag]);

            _log.Add("  effect: " + drag.Effect);

            foreach (PositionBasedObjectInstance placed in Workspace.Level.ExistingRooms.SelectMany(static room => room.Objects).Where(instance => !before.Contains(instance)))
                _log.Add($"  {placed.GetType().Name} in {placed.Room.Name} at {Round(placed.Position)}");
        }

        private void Step(string name, Action gesture, bool describesHeights = true, bool ordered = true)
        {
            _log.Begin(name);
            _renderPending.SetValue(_panel, false);
            _unordered = ordered ? null : [];
            _inStep = true;
            gesture();
            _inStep = false;

            foreach (string message in _unordered?.Order(StringComparer.Ordinal) ?? Enumerable.Empty<string>())
                _log.Add(message);

            TakeFrame();

            foreach ((string key, string value) in Describe())
            {
                if (_state[key] != value && (describesHeights || key != "heights"))
                    _log.Add($"  {key}: {value}");

                _state[key] = value;
            }
        }

        private Dictionary<string, string> Describe() => new()
        {
            ["mode"] = Workspace.Modes.Mode.ToString(),
            ["tool"] = Workspace.Modes.Tool.Tool.ToString(),
            ["action"] = Workspace.Modes.Action?.GetType().Name ?? "none",
            ["rooms"] = string.Join(", ", Workspace.Selection.Rooms.Select(static room => room.Name)),
            ["sectors"] = Workspace.Selection.Sectors.Valid ? $"{Workspace.Selection.Sectors.Start} to {Workspace.Selection.Sectors.End}, {Workspace.Selection.Sectors.Region.Count} sectors, {Workspace.Selection.Sectors.Arrow}" : "none",
            ["highlighted sectors"] = Workspace.Selection.HighlightedSectors.Valid ? $"{Workspace.Selection.HighlightedSectors.Start} to {Workspace.Selection.HighlightedSectors.End}" : "none",
            ["split"] = Workspace.Modes.HighlightedSplit.ToString(CultureInfo.InvariantCulture),
            ["object"] = Name(Workspace.Selection.Object),
            ["bookmark"] = Name(Workspace.Picks.Bookmark),
            ["items"] = Workspace.Picks.ChosenItems.Count.ToString(CultureInfo.InvariantCulture),
            ["camera"] = $"at {Round(_panel.Camera.GetPosition())}, turned {Round(_panel.Camera.RotationX)} {Round(_panel.Camera.RotationY)}",
            ["cursor"] = _panel.Cursor?.ToString() ?? "none",
            ["heights"] = HeightsOf(_handles.Hall),
            ["textured faces"] = _handles.Hall.Sectors.Cast<Sector>().Sum(static sector => sector.GetFaceTextures().Count(static face => face.Value.Texture is not null)).ToString(CultureInfo.InvariantCulture),
            ["objects"] = _handles.Hall.Objects.Count.ToString(CultureInfo.InvariantCulture),
            ["brush"] = $"{Round(Workspace.Settings.Get(UiStateSettings.ObjectBrushRadius))} {Round(Workspace.Settings.Get(UiStateSettings.ObjectBrushDensity))} {Round(Workspace.Settings.Get(UiStateSettings.ObjectBrushRotation))}"
        };

        private static string Name(ObjectInstance? instance) => instance switch
        {
            null => "none",
            ObjectGroup group => "a group of " + string.Join(", ", group.Select(static member => member.GetType().Name)),
            _ => instance.GetType().Name
        };

        private static string HeightsOf(Room room)
            => string.Join(' ', room.Sectors.Cast<Sector>().Select((sector, index) => (sector, index)).Where(static entry => !entry.sector.IsAnyWall && (entry.sector.Floor.Min != 0 || entry.sector.Floor.Max != 0))
                .Select(static entry => $"{entry.index}:{entry.sector.Floor.XnZp}/{entry.sector.Floor.XpZp}/{entry.sector.Floor.XpZn}/{entry.sector.Floor.XnZn}"))
                + " | ceilings " + room.Sectors.Cast<Sector>().Sum(static sector => sector.Ceiling.XnZp + sector.Ceiling.XpZp + sector.Ceiling.XpZn + sector.Ceiling.XnZn);

        private static string Round(float value)
            => MathF.Round(value, 1).ToString(CultureInfo.InvariantCulture);

        private static string Round(Vector3 value)
            => $"{Round(value.X)} {Round(value.Y)} {Round(value.Z)}";

        private void Hear<TMessage>() where TMessage : class
            => _messenger.Register<Script, TMessage>(this, static (script, _) =>
            {
                // What the statistics bar counts comes later, from the queue of the UI thread.
                // The notice of a change of the level says nothing about a gesture that the other messages do not.
                if (typeof(TMessage) != typeof(LevelChangedMessage) && !typeof(TMessage).Name.StartsWith("LevelStatistics", StringComparison.Ordinal))
                    script.Write(typeof(TMessage).Name);
            });

        // The recorded file has names of its own for the two requests of a rebuild.
        private void HearRequest(string request)
            => Write(request switch
            {
                "SuspendRenderingEvent" => "RenderingSuspendedMessage",
                "ResumeRenderingEvent" => "RenderingResumedMessage",
                _ => request
            });

        private void Write(string name)
        {
            if (!_inStep)
                return;

            if (_unordered is null)
                _log.Add(name);
            else
                _unordered.Add(name);
        }

        private void TakeFrame()
        {
            if ((bool)_renderPending.GetValue(_panel)!)
            {
                _log.Add("(a frame)");
                ShowFrame();
            }

            _renderPending.SetValue(_panel, false);
        }

        // What a frame changes for the next click, without the drawing: the camera and the rooms that are in sight.
        private void ShowFrame()
        {
            _panel.UpdateDisplayedCamera();
            _panel.CollectVisibleRooms();
        }

        private void Send(uint message, nint buttons, nint position)
        {
            _ = SendMessage(_panel.Handle, message, buttons, position);
            TakeFrame();
        }

        private void Move(params (int X, int Z)[] sectors)
        {
            foreach ((int x, int z) in sectors)
                Send(MouseMove, 0, At(x, z));
        }

        private void Click(int x, int z)
            => Press(LeftDown, 1, At(x, z), LeftUp);

        private void Drag(params (int X, int Z)[] sectors)
        {
            Send(LeftDown, 1, At(sectors[0].X, sectors[0].Z));

            foreach ((int x, int z) in sectors.Skip(1))
                Send(MouseMove, 1, At(x, z));

            Send(LeftUp, 0, At(sectors[^1].X, sectors[^1].Z));
        }

        private void Press(uint down, nint buttons, nint position, uint up)
        {
            Send(down, buttons, position);
            Send(up, 0, position);
        }

        private void Press(uint down, nint buttons, nint position, nint next, uint up)
            => Press(down, buttons, position, [next], up);

        private void Press(uint down, nint buttons, nint position, nint next, nint last, uint up)
            => Press(down, buttons, position, [next, last], up);

        private void Press(uint down, nint buttons, nint position, nint next, nint then, nint last, uint up)
            => Press(down, buttons, position, [next, then, last], up);

        private void Press(uint down, nint buttons, nint position, nint[] moves, uint up)
        {
            Send(down, buttons, position);

            foreach (nint move in moves)
                Send(MouseMove, buttons, move);

            Send(up, 0, moves[^1]);
        }

        private void ClickTwice(nint position)
        {
            Press(LeftDown, 1, position, LeftUp);
            Send(LeftDouble, 1, position);
            Send(LeftUp, 0, position);
        }

        private void With(Action gesture, bool control = false, bool shift = false, bool alt = false)
        {
            _keys.Hold(control, shift, alt);

            try
            {
                gesture();
            }
            finally
            {
                _keys.Hold();
            }
        }

        private void OpenMenu(nint position, int moved)
        {
            if (moved == 0)
                Press(RightDown, 2, position, RightUp);
            else
                Press(RightDown, 2, position, position + moved, RightUp);

            CloseMenu();
        }

        // The menu opens once the message has been handled.
        private void CloseMenu()
        {
            var frame = new DispatcherFrame();

            Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.SystemIdle, new Action(() => frame.Continue = false));
            Dispatcher.PushFrame(frame);

            if (_menu.GetValue(_panel) is not ContextMenu menu)
            {
                _log.Add("no menu");
                return;
            }

            foreach (MenuItem item in menu.Items.OfType<MenuItem>())
                _log.Add($"menu: {item.Header}{(item.IsEnabled ? string.Empty : ", disabled")}{(item.IsChecked ? ", checked" : string.Empty)}");

            menu.IsOpen = false;
            _menu.SetValue(_panel, null);
        }

        // Uses the level in one way alone.
        public void Use(string use)
        {
            _log.Begin(use);
            Workspace.Modes.SwitchMode(EditorMode.Geometry);
            Use(EditorToolType.Selection);
            LookAt(_handles.Hall);

            switch (use)
            {
                case "a click":
                    Click(3, 3);
                    break;

                case "an object that is selected":
                    _panel.ShowOtherObjects = true;
                    Press(LeftDown, 1, At(_handles.Camera!), LeftUp);
                    Assert.AreSame(_handles.Camera, Workspace.Selection.Object);
                    break;

                case "an object that is dragged out of the view":
                    _panel.ShowOtherObjects = true;
                    DragOut(_handles.Camera!);
                    Assert.IsTrue(_log.ToString().Contains("(an object is dragged)", StringComparison.Ordinal));
                    break;

                case "a menu that was closed":
                    OpenMenu(At(3, 3), 0);
                    Assert.IsTrue(_log.ToString().Contains("menu: ", StringComparison.Ordinal));
                    break;

                case "a menu that is still open":
                    LeaveMenuOpen();
                    break;

                default:
                    throw new ArgumentException(use, nameof(use));
            }
        }

        // As when the next level is opened with a key while the menu of a sector is still the last one.
        public void LeaveMenuOpen()
        {
            Workspace.Get<RoomNavigation>().SelectRoom(_handles.Hall);
            LookAt(_handles.Hall);
            Press(RightDown, 2, At(3, 3), RightUp);
            SurfaceRig.PumpUntilIdle();
            Assert.IsNotNull(_menu.GetValue(_panel));
        }

        private void UndoAll()
        {
            for (int step = 0; step < 50 && Workspace.Undo.UndoPossible; step++)
                Workspace.Undo.Undo();
        }

        // Undoes what a step did, without a word in the record.
        private void UndoUnseen()
        {
            UndoAll();
            ShowFrame();
            _state = Describe();
        }

        private void Use(EditorToolType tool)
            => Workspace.Modes.SelectTool(new EditorTool { Tool = tool, TextureUVFixer = Workspace.Modes.Tool.TextureUVFixer, GridSize = Workspace.Modes.Tool.GridSize });

        private void Set<T>(TombLib.Workbench.Settings.SettingDescriptor<T> setting, T value)
            => Workspace.Settings.SetAsync(setting, value).Wait();

        // From straight above, if nothing else is asked for, so every sector of the floor is in sight, and with room around the walls.
        private void LookAt(Room room, float rotationX = 1.35f, float rotationY = 0.0f, float height = 0.0f)
        {
            _panel.Camera = new ArcBallCamera(room.WorldPos + room.GetLocalCenter() with { Y = height }, rotationX, rotationY, -1.57f, 1.57f, 16384.0f, 10.0f, 1000000.0f, 1.0f);
            ShowFrame();
            _state["camera"] = Describe()["camera"];
        }

        private nint Outside => (4 << 16) | 4;

        private nint At(int x, int z, Room? room = null)
            => At((room ?? _handles.Hall).WorldPos + new Vector3((x + 0.4f) * Level.SectorSizeUnit, 0.0f, (z + 0.4f) * Level.SectorSizeUnit));

        private nint At(int x, int z, float height)
            => At(_handles.Hall.WorldPos + new Vector3((x + 0.4f) * Level.SectorSizeUnit, height, (z + 0.4f) * Level.SectorSizeUnit));

        // The middle of a half of a split sector in the row 8 of the hall, whose own corner is higher or lower than the rest.
        private nint AtHalf(int x, bool floor, SurfaceHalf half)
        {
            Sector sector = _handles.Hall.Sectors[x, 8];
            SectorSurface surface = floor ? sector.Floor : sector.Ceiling;
            SectorEdge corner = surface.DiagonalSplit.GetOwnCorner(half);
            float east = corner is SectorEdge.XpZp or SectorEdge.XpZn ? 0.75f : 0.25f;
            float north = corner is SectorEdge.XnZp or SectorEdge.XpZp ? 0.75f : 0.25f;

            return At(_handles.Hall.WorldPos + new Vector3((x + east) * Level.SectorSizeUnit, surface.GetHeight(corner), (8 + north) * Level.SectorSizeUnit));
        }

        private nint At(PositionBasedObjectInstance instance)
            => At(instance.WorldPosition);

        private nint At(Vector3 point)
        {
            var size = _panel.ClientSize;
            Vector4 clip = Vector4.Transform(new Vector4(point, 1.0f), _panel.Camera.GetViewProjectionMatrix(size.Width, size.Height));

            return ((nint)((0.5f - clip.Y / clip.W * 0.5f) * size.Height) << 16) | (nint)((0.5f + clip.X / clip.W * 0.5f) * size.Width);
        }

        private nint ToScreen(nint position)
        {
            System.Drawing.Point point = _panel.PointToScreen(new System.Drawing.Point((short)position, (short)(position >> 16)));

            return ((nint)(ushort)(short)point.Y << 16) | (ushort)(short)point.X;
        }

        public void Dispose()
        {
            _keys.Dispose();
            _requests.Dispose();
            _window.Dispose();
            _panel.Dispose();
            _rig.Dispose();
        }
    }

    [DllImport("user32.dll", EntryPoint = "SendMessageW")]
    private static extern nint SendMessage(nint window, uint message, nint buttons, nint position);
}
