using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.DependencyInjection;
using System.Collections;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Windows.Input;
using TestSupport;
using TombEditor.Controls.Panel3D.Gestures;
using TombEditor.Documents;
using TombEditor.Lighting;
using TombEditor.Modes;
using TombEditor.Rendering;
using TombEditor.Selection;
using TombEditor.Sessions;
using TombEditor.Settings;
using TombEditor.Shell;
using TombEditor.Tests.Infrastructure;
using TombEditor.Tests.Surfaces;
using TombEditor.Viewport;
using TombLib;
using TombLib.LevelData;
using TombLib.Rendering.Graphics.Rhi;
using LevelPanel = TombEditor.Controls.Panel3D.Panel3D;

namespace TombEditor.Tests.Controls.Panel3D;

/// <summary>
/// What the 3D view does with each message: whether it asks for a frame, which meshes of which rooms it drops, whether a drag of the pointer ends and which cursor it shows. The meshes and the drag
/// are put into the view, because they need no picture to be dropped.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class ViewportReactionTests
{
    private const BindingFlags Members = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

    private static readonly string s_goldens = Path.Combine(Golden.RepositoryRoot, "Tests", "TombEditor.Tests", "Characterization", "Goldens");

    [TestMethod]
    public void TheViewDropsAndDrawsWhatAMessageChanges() => StaUiThread.Run(static () =>
    {
        using var rig = SurfaceRig.Create();
        using LevelPanel panel = ViewportRig.CreatePanel(rig);
        using IDisposable window = ViewportRig.Show(panel);
        var probe = new Probe(rig, panel);

        probe.Run("geometry");
        panel.ShowSeamCracks = true;
        probe.Run("geometry with the seam cracks");
        panel.ShowSeamCracks = false;
        rig.Workspace.Modes.SwitchMode(EditorMode.Map2D);
        probe.Run("2D map");
        rig.Workspace.Modes.SwitchMode(EditorMode.Geometry);
        rig.Workspace.Modes.SelectTool(new EditorTool { Tool = EditorToolType.PortalDigger });
        probe.Run("geometry with the portal digger");
        rig.Workspace.Modes.SelectTool(new EditorTool { Tool = EditorToolType.Selection });
        probe.OpenLevel();

        Golden.Verify(s_goldens, "ViewportReactions", probe.ToString());
    });

    private sealed class Probe
    {
        private readonly ReactionLog _log = new();
        private readonly SurfaceRig _rig;
        private readonly LevelPanel _panel;
        private readonly FixtureHandles _handles;
        private readonly IMessenger _messenger;
        private readonly LevelRenderer _renderer;
        private readonly Action<Room?> _redrawRoom;
        private readonly object _visibility;

        public Probe(SurfaceRig rig, LevelPanel panel)
        {
            (_rig, _panel, _handles) = (rig, panel, rig.Handles);
            _messenger = rig.Provider.GetRequiredService<IMessenger>();
            _renderer = new LevelRenderer(new RecordingDevice(), (WadSceneGeometry)Get(panel, "_wadGeometry"));
            Set(panel, "_levelRenderer", _renderer);
            _redrawRoom = typeof(LevelPanel).GetMethod("InvalidateRoom", Members)!.CreateDelegate<Action<Room?>>(panel);
            _visibility = Get(panel, "_visibility");
            panel.ResetCamera(forceNewCamera: true);
        }

        public void Run(string view)
        {
            Room hall = _handles.Hall;
            SectorSelection sectors = SectorSelection.None;
            ObjectInstance sink = _handles.Sink!;

            Hear(new SettingsAppliedMessage(false, false, false));
            Hear(new RoomGeometryChangedMessage(hall));
            Hear(new RoomTextureChangedMessage(hall));
            Hear(new RoomPositionChangedMessage(hall));
            Hear(new RoomPropertiesChangedMessage(hall));
            Hear(new RoomSectorPropertiesChangedMessage(hall));
            Hear(new RoomsRelitMessage([hall, _handles.Annex]));
            Hear(new RoomsRelitMessage([]), "no room");
            Hear(new RoomListChangedMessage());
            Hear(new ObjectChangedMessage(hall, sink, ObjectChangeType.Change), "a sink");
            Hear(new ObjectChangedMessage(hall, _handles.Light!, ObjectChangeType.Change), "a light");
            Hear(new ObjectChangedMessage(_handles.Annex, _handles.Light!, ObjectChangeType.Remove), "a removed light");
            Hear(new ObjectChangedMessage(hall, _handles.WallPortal!, ObjectChangeType.Change), "a portal");
            Hear(new ObjectChangedMessage(hall, _handles.Memo!, ObjectChangeType.Change), "a memo");
            Hear(new ObjectChangedMessage(hall, _handles.Memo!, ObjectChangeType.Add), "a new memo");
            Hear(new ObjectChangedMessage(hall, _handles.Ghost!, ObjectChangeType.Change), "a ghost block");
            Hear(new LoadedWadsChangedMessage(false));
            Hear(new LoadedTexturesChangedMessage(null, false));
            Hear(new LoadedImportedGeometriesChangedMessage(false));
            Hear(new LoadedSoundCatalogsChangedMessage(false));
            Hear(new AnimatedTexturesChangedMessage());
            Hear(new MergedStaticsChangedMessage());
            Hear(new EventSetsChangedMessage());
            Hear(new GameVersionChangedMessage());
            Hear(new RoomSelectionChangedMessage([_handles.Annex], [hall]), "another room");
            Hear(new RoomSelectionChangedMessage([hall], [hall, _handles.Annex]), "one more room");
            Hear(new ObjectSelectionChangedMessage(null, sink));
            Hear(new SectorSelectionChangedMessage(sectors, sectors));
            Hear(new SectorHighlightChangedMessage(sectors, sectors));
            Hear(new ModeChangedMessage(EditorMode.Lighting, _rig.Workspace.Modes.Mode));
            Hear(new ToolChangedMessage(_rig.Workspace.Modes.Tool, _rig.Workspace.Modes.Tool));
            Hear(new HighlightedSplitChangedMessage(0, 1));
            Hear(new ActionChangedMessage(null, new EditorActionPlace(false, static (_, _) => new SinkInstance())), "place");
            Hear(new ActionChangedMessage(null, new EditorActionRelocateCamera()), "relocate the camera");
            Hear(new ActionChangedMessage(new EditorActionRelocateCamera(), null), "none");
            Hear(new ObjectBrushSettingsChangedMessage());
            Hear(new SelectionHiddenChangedMessage(false, true));
            Hear(new SectorColoringChangedMessage());
            Hear(new FlyModeToggledMessage(false));
            Hear(new ShellActivatedMessage());
            MoveRoom();

            void Hear<TMessage>(TMessage message, string? detail = null) where TMessage : class
                => Record($"{view}: {typeof(TMessage).Name}{(detail is null ? string.Empty : ", " + detail)}", () => _messenger.Send(message));
        }

        public void OpenLevel()
            => Record("another level", () => _rig.Workspace.Open(FixtureLevel.CreateLevel().Level));

        public override string ToString()
            => _log.ToString();

        // The camera follows a room that moves on the 2D map.
        private void MoveRoom()
        {
            Room hall = _handles.Hall;
            VectorInt3 position = hall.Position;

            Record("the selected room moved", () =>
            {
                hall.Position = position + new VectorInt3(2, 0, 0);
                _messenger.Send(new RoomPositionChangedMessage(hall));
            });

            hall.Position = position;
            _messenger.Send(new RoomPositionChangedMessage(hall));
        }

        private void Record(string name, Action change)
        {
            _log.Begin(name);

            var meshes = (IDictionary)Get(_renderer, "_roomMeshes");
            var ghosts = (IDictionary)Get(_renderer, "_roomGhosts");
            Type kinds = meshes.GetType().GetGenericArguments()[0].GetProperty("Kind")!.PropertyType;
            Room[] rooms = [.. _rig.Workspace.Level.ExistingRooms];

            foreach (Room room in rooms)
            {
                foreach (object kind in Enum.GetValues(kinds))
                    meshes[Create(meshes, 0, room, kind)] = Create(meshes, 1, default(BufferHandle), 0, 0, 0, 0, kind.ToString() == "Geometry");

                ghosts[room] = Array.Empty<GhostBlockInstance>();
                Fill("_bounds", room);
                Fill("_portals", room);
                Fill("_memos", room);
            }

            Set(_panel, "_gesture", new Drag((ICurrent<ISelectionService>)Get(_panel, "_selection"), _redrawRoom, rooms[^1]));
            Set(_panel, "_brushWheelRemainder", 40);
            Set(_panel, "_highlightedObjects", null);
            Set(_panel, "_renderPending", false);
            _panel.Cursor = Cursors.Hand;

            var camera = _panel.Camera.Target;
            float view = _panel.Camera.FieldOfView = 0.5f;

            change();

            AddDropped("meshes", meshes.Keys.Cast<object>().Select(static key => $"{key.GetType().GetProperty("Kind")!.GetValue(key)} of {((Room)key.GetType().GetProperty("Room")!.GetValue(key)!).Name}"),
                Enum.GetNames(kinds).SelectMany(kind => rooms.Select(room => $"{kind} of {room.Name}")));
            AddDropped("ghost blocks", ghosts.Keys.Cast<Room>().Select(static room => room.Name), rooms.Select(static room => room.Name));
            AddDropped("bounds", ((IDictionary)Get(_visibility, "_bounds")).Keys.Cast<Room>().Select(static room => room.Name), rooms.Select(static room => room.Name));
            AddDropped("portals", ((IDictionary)Get(_visibility, "_portals")).Keys.Cast<Room>().Select(static room => room.Name), rooms.Select(static room => room.Name));
            AddDropped("memos", ((IDictionary)Get(_visibility, "_memos")).Keys.Cast<Room>().Select(static room => room.Name), rooms.Select(static room => room.Name));

            if (Get(_panel, "_gesture") is null)
                _log.Add("the drag ends");

            if ((int)Get(_panel, "_brushWheelRemainder") == 0)
                _log.Add("the rest of the wheel is gone");

            if (Get(_panel, "_highlightedObjects") is not null)
                _log.Add("other objects are highlighted");

            if (_panel.Cursor != Cursors.Hand)
                _log.Add("the cursor is " + _panel.Cursor);

            if (_panel.Camera.Target != camera)
                _log.Add($"the camera moves by {_panel.Camera.Target - camera}");

            if (_panel.Camera.FieldOfView != view)
                _log.Add("the camera has another field of view");

            if ((bool)Get(_panel, "_renderPending"))
                _log.Add("a frame");
        }

        private void Fill(string name, Room room)
        {
            var entries = (IDictionary)Get(_visibility, name);
            Type value = entries.GetType().GetGenericArguments()[1];

            entries[room] = value.IsArray ? Array.CreateInstance(value.GetElementType()!, 0) : Activator.CreateInstance(value);
        }

        private void AddDropped(string what, IEnumerable<string> left, IEnumerable<string> all)
        {
            string[] entries = [.. all];
            string[] dropped = [.. entries.Except(left)];

            if (dropped.Length > 0)
                _log.Add($"drops the {what}: {(dropped.Length == entries.Length ? "all" : string.Join(", ", dropped))}");
        }

        private static object Create(IDictionary dictionary, int argument, params object[] values)
            => Activator.CreateInstance(dictionary.GetType().GetGenericArguments()[argument], Members, null, values, null)!;

        private static object Get(object target, string name)
            => Find(target, name) switch
            {
                FieldInfo field => field.GetValue(target)!,
                PropertyInfo property => property.GetValue(target)!,
                _ => throw new InvalidOperationException(name)
            };

        private static void Set(object target, string name, object? value)
            => ((FieldInfo)Find(target, name)).SetValue(target, value);

        private static MemberInfo Find(object target, string name)
        {
            for (Type? type = target.GetType(); type is not null; type = type.BaseType)
            {
                if (((MemberInfo?)type.GetField(name, Members | BindingFlags.DeclaredOnly) ?? type.GetProperty(name, Members | BindingFlags.DeclaredOnly)) is { } member)
                    return member;
            }

            throw new InvalidOperationException($"{target.GetType().Name} has no {name}.");
        }
    }

    // A drag of a tool that changes a room, without a tool: how it ends is the same for all of them.
    private sealed class Drag(ICurrent<ISelectionService> selection, Action<Room?> redrawRoom, Room room) : RoomEditGesture(selection, redrawRoom, room)
    {
        public override void Begin() { }

        public override bool Move(Point location)
            => false;
    }
}
