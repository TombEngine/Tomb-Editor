using Microsoft.Extensions.DependencyInjection;
using System.Numerics;
using System.Reflection;
using System.Windows;
using System.Windows.Input;
using TestSupport;
using TombEditor.Commands.CopyPaste;
using TombEditor.Commands;
using TombEditor.Composition;
using TombEditor.Controls;
using TombEditor.Controls.Panel3D;
using TombEditor.Documents;
using TombEditor.Features.DockableViews.RoomsPanel;
using TombEditor.Features.FlybyTimeline.ViewModel;
using TombEditor.Features.Map2D;
using TombEditor.Features.StatisticsBar;
using TombEditor.Features.StatusBar;
using TombEditor.Navigation;
using TombEditor.Objects;
using TombEditor.Rooms;
using TombEditor.Selection;
using TombEditor.Sessions;
using TombEditor.Settings;
using TombEditor.Tests.Infrastructure;
using TombLib;
using TombLib.Graphics;
using TombLib.LevelData;

namespace TombEditor.Tests.Surfaces;

/// <summary>
/// The views outlive a level: what they edit after another level was opened is that level, and the change is announced on it.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class SecondLevelTests
{
    private static readonly Matrix4x4 s_camera
        = Matrix4x4.CreateLookAt(new Vector3(0.0f, 8000.0f, 1000.0f), Vector3.Zero, Vector3.UnitY) * Matrix4x4.CreatePerspectiveFieldOfView(1.0f, 1.0f, 10.0f, 100000.0f);

    // The modal windows, which edit the settings or an object of one level and close when another level opens.
    private static readonly string[] s_windowsOfOneLevel = ["ImportedGeometryListEditor", "ImportedGeometryWindowViewModel", "LevelSettingsWindowViewModel", "MoveableWindowViewModel", "ReloadableRow", "StaticWindowViewModel", "TextureRemapWindowViewModel"];

    [TestMethod]
    public void TheMapTheDepthBarAndTheGizmoEditTheLevelThatIsOpen() => StaUiThread.Run(() =>
    {
        using var rig = SurfaceRig.Create();
        Workspace workspace = rig.Workspace;
        Panel3DSettings view = Panel3DSettings.Read(workspace.Settings);
        using Panel2DMap map = workspace.Attached(new Panel2DMap { Width = 480.0, Height = 400.0 });
        var bar = new DepthBar(workspace.MakePanel<MapRooms>()) { MinDepth = -100.0f, MaxDepth = 100.0f };
        var gizmo = workspace.MakePanel<Gizmo>(() => view);

        // Each of them works on the first level, so whatever it keeps from there it keeps from now on.
        Room first = OpenLevel(workspace);
        LightInstance firstLight = AddLight(workspace);

        DragOnMap(map, first);
        DragInDepthBar(bar);
        DragGizmo(workspace, gizmo, view, firstLight);

        VectorInt3 firstPosition = first.Position;
        Vector3 firstLightPosition = firstLight.Position;
        Room second = OpenLevel(workspace);
        LightInstance light = AddLight(workspace);
        VectorInt3 start = second.Position;
        Vector3 lightStart = light.Position;
        var heard = new List<string>();

        workspace.Hear(change => heard.Add(change switch
        {
            RoomPositionChangedMessage moved => "room " + (moved.Room == second),
            ObjectChangedMessage changed => "object " + (changed.Object == light),
            _ => string.Empty
        }));

        DragOnMap(map, second);
        VectorInt3 onMap = second.Position;
        int heardOfMap = heard.Count(static change => change == "room True");

        DragInDepthBar(bar);
        VectorInt3 inBar = second.Position;

        Assert.AreEqual(start + new VectorInt3(3, 0, 0), onMap);
        Assert.AreEqual(onMap + new VectorInt3(0, Clicks.ToWorld(20), 0), inBar);
        CollectionAssert.AreEqual(new[] { "room True" }, heard.Where(static change => change.StartsWith("room", StringComparison.Ordinal)).Distinct().ToArray());
        Assert.IsTrue(heardOfMap > 0, "The drag on the map announced its move.");
        Assert.IsTrue(heard.Count(static change => change == "room True") > heardOfMap, "The drag in the depth bar announced its move.");

        DragGizmo(workspace, gizmo, view, light);

        Assert.AreNotEqual(lightStart, light.Position);
        CollectionAssert.AreEqual(new[] { "object True" }, heard.Where(static change => change.StartsWith("object", StringComparison.Ordinal)).Distinct().ToArray());

        workspace.Undo.Undo();
        workspace.Undo.Undo();
        workspace.Undo.Undo();

        Assert.AreEqual(lightStart, light.Position);
        Assert.AreEqual(start, second.Position);
        Assert.AreEqual(firstPosition, first.Position, "The first level is left alone.");
        Assert.AreEqual(firstLightPosition, firstLight.Position);
    });

    [TestMethod]
    public void TheFlybyTimelineEditsTheLevelThatIsOpen() => StaUiThread.Run(() =>
    {
        using var rig = SurfaceRig.Create();
        Workspace workspace = rig.Workspace;
        _ = workspace.Settings.SetAsync(InterfaceSettings.WarnBeforeDeletingObjects, false).Result;
        FlybyTimelineViewModel timeline = workspace.MakeFlybyTimeline();
        Room first = OpenLevel(workspace);

        // The timeline works on the first level, so whatever it keeps from there it keeps from now on.
        timeline.AddSequenceCommand.Execute(null);
        timeline.AddCameraCommand.Execute(null);
        timeline.AddCameraCommand.Execute(null);
        timeline.DeleteSelectedCameras();

        FlybyCameraInstance left = first.Objects.OfType<FlybyCameraInstance>().Single();
        Room second = OpenLevel(workspace);

        Assert.AreEqual(0, timeline.CameraList.Count);

        timeline.AddSequenceCommand.Execute(null);
        timeline.AddCameraCommand.Execute(null);
        timeline.AddCameraCommand.Execute(null);

        FlybyCameraInstance[] added = [.. second.Objects.OfType<FlybyCameraInstance>()];

        Assert.AreEqual(2, added.Length);
        Assert.AreSame(added[1], workspace.Selection.Object);
        Assert.AreEqual(timeline.SelectedSequence, workspace.Picks.FlybySequence);

        timeline.DeleteSelectedCameras();
        CollectionAssert.AreEqual(new[] { added[0] }, second.Objects.OfType<FlybyCameraInstance>().ToArray());

        workspace.Undo.Undo();
        Assert.AreEqual(2, second.Objects.OfType<FlybyCameraInstance>().Count());

        CollectionAssert.AreEqual(new[] { left }, first.Objects.OfType<FlybyCameraInstance>().ToArray(), "The first level is left alone.");
        timeline.Cleanup();
    });

    [TestMethod]
    public void TheBarsShowTheLevelThatIsOpen() => StaUiThread.Run(() =>
    {
        using var rig = SurfaceRig.Create();
        Workspace workspace = rig.Workspace;
        var status = workspace.MakePanel<StatusBarViewModel>();
        var statistics = workspace.MakePanel<StatisticsBarViewModel>();

        // The bars show the first level, so whatever they keep from there they keep from now on.
        Room first = OpenLevel(workspace);
        first.Name = "First";
        workspace.Document.AnnounceRoomPropertiesChange(first);
        workspace.Selection.SelectSectors(new SectorSelection { Start = new VectorInt2(1, 1), End = new VectorInt2(2, 2) });
        StringAssert.Contains(status.SelectedRoomText, "First");

        Room second = OpenLevel(workspace);
        second.Name = "Second";
        workspace.Document.AnnounceRoomPropertiesChange(second);
        StringAssert.Contains(status.SelectedRoomText, "Second");

        workspace.Selection.SelectSectors(new SectorSelection { Start = new VectorInt2(1, 1), End = new VectorInt2(4, 3) });
        Assert.AreEqual("Size: 4 x 3", status.SelectionSizeText);

        // The step of the height is offered only by the engine of the open level.
        workspace.Level.Settings.GameVersion = TRVersion.Game.TombEngine;
        workspace.Document.AnnounceGameVersionChange();
        Assert.IsTrue(statistics.IsStepHeightVisible);

        status.Cleanup();
        statistics.Cleanup();
    });

    [TestMethod]
    public void NoClassKeepsAnEditClassLongerThanItsLevel()
    {
        HashSet<Type> edits = [.. new ServiceCollection().AddTombEditorRooms().AddTombEditorSectorEditing().AddTombEditorTriggers().AddTombEditorLights().AddTombEditorObjects().AddTombEditorTexturing()
            .AddTombEditorLevelResources().AddTombEditorCommandServices().AddTombEditorInteractiveCommands().AddTombEditorDockPanels().AddTombEditorWindows().AddTombEditorExtensions()
            .Where(static service => service.Lifetime == ServiceLifetime.Scoped)
            .SelectMany(static service => new[] { service.ServiceType, service.ImplementationType, service.ImplementationType?.BaseType }.OfType<Type>())
            .Where(static type => type != typeof(object))];

        Assert.IsTrue(edits.Contains(typeof(RoomMoves)) && edits.Contains(typeof(ObjectTransforms)) && edits.Contains(typeof(SectorServices)), "The registrations are read.");

        // The undo history ends with its level too, and the steps in it need the rebuild of the rooms.
        string[] keepers = [.. typeof(MainWindow).Assembly.GetTypes()
            .Where(type => type != typeof(EditorUndoManager) && !edits.Contains(type) && !edits.Contains(type.DeclaringType!) && !type.Name.StartsWith('<') && !s_windowsOfOneLevel.Contains(type.Name))
            .Where(type => type.GetFields(BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic).Any(field => edits.Contains(field.FieldType)))
            .Select(static type => type.FullName!)];

        Assert.AreEqual(0, keepers.Length, "Ask for the class at each use, as the class ends with its level: " + string.Join(", ", keepers));
    }

    // The namespaces of what stays when another level opens: the panels, the 3D view with its toolboxes, the menus, the 2D map, the bars, the flyby timeline, and the dialogs of the level files.
    private static readonly string[] s_viewNamespaces = ["TombEditor.Features.DockableViews", "TombEditor.Controls.Panel3D", "TombEditor.Features.Panel3D", "TombEditor.Features.ContextMenus",
        "TombEditor.Features.Map2D", "TombEditor.Features.StatusBar", "TombEditor.Features.StatisticsBar", "TombEditor.Features.Toolbar", "TombEditor.Features.FlybyTimeline", "TombEditor.LevelFiles"];

    [TestMethod]
    public void NoPanelKeepsAServiceOfALevel()
    {
        HashSet<Type> services = [.. new ServiceCollection().AddTombEditorState()
            .Where(static service => service.Lifetime == ServiceLifetime.Scoped)
            .SelectMany(static service => new[] { service.ServiceType, service.ImplementationType }.OfType<Type>())];

        Assert.IsTrue(services.Contains(typeof(ISelectionService)) && services.Contains(typeof(LevelSession)) && services.Contains(typeof(EditorUndoManager)), "The registrations are read.");

        Type[] panels = [.. typeof(MainWindow).Assembly.GetTypes()
            .Where(static type => s_viewNamespaces.Any(name => type.Namespace?.StartsWith(name, StringComparison.Ordinal) == true) || type == typeof(Gizmo) || type == typeof(ObjectClipboard) || type == typeof(RoomClipboard) || typeof(WpfTextureMapView).IsAssignableFrom(type) || type == typeof(TextureMapSource) || type == typeof(EditorItemPreview))
            .Where(type => !services.Contains(type) && !type.Name.StartsWith('<'))];

        Assert.IsTrue(panels.Contains(typeof(RoomsViewModel)) && panels.Contains(typeof(Panel3D)), "The panels are read.");

        string[] keepers = [.. panels
            .Where(type => type.GetFields(BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic).Any(field => services.Contains(field.FieldType)))
            .Select(static type => type.FullName!)];

        Assert.AreEqual(0, keepers.Length, "A panel lives longer than a level, so it takes the service as ICurrent and asks for it at each use: " + string.Join(", ", keepers));
    }

    private static Room OpenLevel(Workspace workspace)
    {
        Level level = Level.CreateSimpleLevel();
        var room = new Room(level, 10, 8, Vector3.One) { Position = new VectorInt3(43, 0, 44) };

        level.Rooms[0] = room;
        workspace.Open(level);
        workspace.Get<RoomNavigation>().SelectRoom(room);

        return room;
    }

    private static LightInstance AddLight(Workspace workspace)
    {
        var light = new LightInstance(LightType.Point) { Position = new Vector3(3072.0f, 512.0f, 3072.0f) };

        workspace.Room.AddObject(workspace.Level, light);

        return light;
    }

    // Moves the room by three sectors.
    private static void DragOnMap(Panel2DMap map, Room room)
    {
        map.Measure(new Size(480.0, 400.0));
        map.Arrange(new Rect(0.0, 0.0, 480.0, 400.0));
        map.UpdateLayout();
        map.ViewScale = 12.0f;

        var start = new Vector2(46.5f, 47.5f);

        map.BeginRoomMove(room, start);
        map.MoveRooms(map.ToVisualCoord(start + new Vector2(3.0f, 0.0f)), copyMode: false);
        map.EndRoomMove();
    }

    // Raises the room, which stands at height 0 in the middle of the bar, by twenty clicks; five pixels are one click.
    private static void DragInDepthBar(DepthBar bar)
    {
        var size = new Size(400.0, 1064.0);
        Rect area = bar.GetBarArea(size);
        var start = new Point(area.X + area.Width / 2.0, area.Y + area.Height / 2.0 - 25.0);

        bar.MouseDown(start, MouseButton.Left, size, new Vector2(48.0f, 47.0f));
        bar.MouseMove(start with { Y = start.Y - 100.0 }, size);
        bar.MouseUp();
    }

    // Drags the arrow of the X axis of the light, seen from above.
    private static void DragGizmo(Workspace workspace, Gizmo gizmo, Panel3DSettings view, LightInstance light)
    {
        workspace.Selection.SelectObject(light);

        Vector3 origin = light.Position + light.Room.WorldPos;
        PickingResultGizmo arrow = gizmo.DoPicking(Down(new GizmoArrow(origin, Vector3.UnitX, view.GizmoSize, 1.0f).ShaftEnd)) ?? throw new InvalidOperationException("The gizmo has no arrow along X.");

        gizmo.BeginDrag(arrow);

        foreach (float distance in new[] { 4000.0f, 9000.0f })
            _ = gizmo.MouseMoved(s_camera, Down(origin + new Vector3(distance, 0.0f, 0.0f)));

        gizmo.MouseUp();
    }

    private static Ray Down(Vector3 position)
        => new(position + new Vector3(0.0f, 20000.0f, 0.0f), -Vector3.UnitY);
}
