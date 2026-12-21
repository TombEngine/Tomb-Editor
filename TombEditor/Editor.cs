#nullable enable

using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.DependencyInjection;
using NLog;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Threading;
using TombEditor.Composition;
using TombEditor.Features.FlybyTimeline.Preview;
using TombEditor.FileWatching;
using TombEditor.Notifications;
using TombEditor.Selection;
using TombEditor.Services;
using TombEditor.Sessions;
using TombLib;
using TombLib.Graphics;
using TombLib.LevelData;
using TombLib.LevelData.Compilers;
using TombLib.LevelData.IO;
using TombLib.Utils;
using TombLib.Wad;
using TombLib.Wad.Catalog;

#nullable restore

namespace TombEditor
{
    public interface IEditorEvent { }

    public interface IEditorPropertyChangedEvent : IEditorEvent { }

    public interface IEditorCameraEvent : IEditorEvent { }

    public interface IEditorEventCausesUnsavedChanges : IEditorEvent { }

    public interface IEditorRoomEvent : IEditorEvent
    {
        Room Room { get; }
    }

    public interface IEditorRoomChangedEvent : IEditorEventCausesUnsavedChanges, IEditorRoomEvent { }

    public enum ObjectChangeType
    {
        Add,
        Remove,
        Change
    }

    public enum CameraPreviewType
    {
        None,
        Static
    }

    public interface IEditorObjectChangedEvent : IEditorEventCausesUnsavedChanges
    {
        Room Room { get; }
        ObjectInstance Object { get; }
        ObjectChangeType ChangeType { get; }
    }

    public partial class Editor : IDisposable, IEditorChanges, IEditorConfiguration, IEditorMode, ILevelContext, ISelection, IShellCommands, IUndoService
    {
        private static readonly Logger logger = LogManager.GetCurrentClassLogger();

        public event Action<IEditorEvent> EditorEventRaised;

        public StatisticSummary Stats = new StatisticSummary();
        public void RaiseEvent(IEditorEvent eventObj)
        {
            SynchronizationContext.Send(eventObj_ => EditorEventRaised?.Invoke((IEditorEvent)eventObj_), eventObj);
        }

        // --- State of the editor ---
        // Unfortunately implementing this pattern is slightly elaborate in C#.
        // On the positive side, this allows us to catch any state changes from all known and unknown components
        // therefore being very flexible to future components and improveing state safety by guaranteed updates.

        public class LevelChangedEvent : IEditorPropertyChangedEvent
        {
            public Level Previous { get; internal set; }
            public Level Current { get; internal set; }
        }

        public Level Level
        {
            get { return _sessions.Current?.Level; }
            set
            {
                if (value == Level)
                    return;

                // Validate level
                int roomCount = value.Rooms.Count(room => room != null);
                if (roomCount <= 0)
                    value.Rooms[0] = new Room(value, Room.DefaultRoomDimensions, Room.DefaultRoomDimensions,
                                              Level.Settings.DefaultAmbientLight, "Room 0");

                // Reset state that was related to the old level
                _levelSettingsWatcher?.StopReloading();
                SelectedObject = null;
                ChosenItems = Array.Empty<IWadObject>();
                Action = null;
                SelectedTexture = TextureArea.None;
                UndoManager?.ClearAll();

                // The new level gets a session of its own, whose state (the sector selection among it) starts clean, and the session of the old level ends.
                var previousLevel = Level;
                _sessions.Open(value);
                EditorEventRaised?.Invoke(new LevelChangedEvent { Previous = previousLevel, Current = value });
                RoomListChange();
                SelectLastOrDefaultRoom();
                ResetCamera(true);
                LoadedWadsChange(false);
                LoadedSoundsCatalogsChange(false);
                LoadedTexturesChange(null, false);
                LoadedImportedGeometriesChange(false);
                LevelFileNameChange();

                // Start watching for file changes
                _levelSettingsWatcher?.WatchLevelSettings(value.Settings);
                _levelSettingsWatcher?.RestartReloading();

                // Reset unsaved changes flag (needed to be last cause certain events override it)
                HasUnsavedChanges = false;
            }
        }

        public class StepHeightChangedEvent : IEditorEvent
        {
            public int Previous { get; internal set; }
            public int Current { get; internal set; }
        }

        public class HighlightedSplitChangedEvent : IEditorEvent
        {
            public int Previous { get; internal set; }
            public int Current { get; internal set; }
        }

        public class ActionChangedEvent : IEditorPropertyChangedEvent
        {
            public IEditorAction Previous { get; internal set; }
            public IEditorAction Current { get; internal set; }
        }
        private IEditorAction _action;
        public IEditorAction Action
        {
            get { return _action; }
            set
            {
                if (value == _action)
                    return;
                if (value != null && _action != null && value.Equals(_action))
                    return;
                var previous = _action;
                _action = value;
                RaiseEvent(new ActionChangedEvent { Previous = previous, Current = value });
            }
        }

        public class ChosenItemsChangedEvent : IEditorPropertyChangedEvent
        {
            public IReadOnlyList<IWadObject> Previous { get; internal set; }
            public IReadOnlyList<IWadObject> Current { get; internal set; }
        }

        private IWadObject[] _chosenItems = Array.Empty<IWadObject>();
        public IReadOnlyList<IWadObject> ChosenItems
        {
            get { return _chosenItems; }
            set
            {
                var arr = value?.ToArray() ?? Array.Empty<IWadObject>();
                if (_chosenItems.SequenceEqual(arr))
                    return;

                var previous = _chosenItems;
                _chosenItems = arr;

                RaiseEvent(new ChosenItemsChangedEvent { Previous = previous, Current = arr });
            }
        }

        public IWadObject GetFirstWadObject()
        {
            if (ChosenItems == null || ChosenItems.Count == 0)
                return null;

            foreach (var obj in ChosenItems)
            {
                if (obj is WadMoveable || obj is WadStatic)
                    return obj;
            }

            return null;
        }

        public class ModeChangedEvent : IEditorPropertyChangedEvent
        {
            public EditorMode Previous { get; internal set; }
            public EditorMode Current { get; internal set; }
        }
        private EditorMode _mode = EditorMode.Geometry;
        public EditorMode Mode
        {
            get { return _mode; }
            set
            {
                if (value == _mode)
                    return;
                var previous = _mode;
                _mode = value;
                RaiseEvent(new ModeChangedEvent { Previous = previous, Current = value });
            }
        }

        public class ToolChangedEvent : IEditorPropertyChangedEvent
        {
            public EditorTool Previous { get; internal set; }
            public EditorTool Current { get; internal set; }
        }
        private EditorTool _tool = new EditorTool();
        public EditorTool Tool
        {
            get { return _tool; }
            set
            {
                if (value.Tool == _tool.Tool && value.GridSize == _tool.GridSize && value.TextureUVFixer == _tool.TextureUVFixer)
                    return;
                var previous = _tool;
                _tool = value;
                RaiseEvent(new ToolChangedEvent { Previous = previous, Current = value });
            }
        }
        private EditorTool _lastGeometryTool = new EditorTool();
        private EditorTool _lastFaceEditTool = new EditorTool();
        private EditorTool _lastObjectPlacementTool = new EditorTool();

        // Raised when brush settings (radius, density, rotation, etc.) change in the toolbox.
        // Only Panel3D needs to respond, so this avoids the heavier ConfigurationChangedEvent.
        public class ObjectBrushSettingsChangedEvent : IEditorEvent { }
        public void ObjectBrushSettingsChange()
        {
            RaiseEvent(new ObjectBrushSettingsChangedEvent());
        }

        public class SelectedRoomsChangedEvent : IEditorPropertyChangedEvent
        {
            public IReadOnlyList<Room> Previous { get; internal set; }
            public IReadOnlyList<Room> Current { get; internal set; }
        }
        private Room[] _selectedRooms;
        public IReadOnlyList<Room> SelectedRooms
        {
            get { return _selectedRooms; }
            set
            {
                if (_selectedRooms != null && _selectedRooms.SequenceEqual(value))
                    return;
                if (value.Count <= 0)
                    throw new ArgumentException("The selected room list must contain at least 1 room.");
                if (value.Any(room => room == null))
                    throw new ArgumentNullException(nameof(value), "The selected room list may not contain null.");
                var roomSet = new HashSet<Room>(new Room[] { null });
                if (value.Any(room => !roomSet.Add(room)))
                    throw new ArgumentNullException(nameof(value), "The selected room list may not contain duplicates.");

                // Backup first selected room index into previous room variable.
                // Using TRTomb's SelectedRoomChangedEvent is unreliable, because directly referencing Room
                // object may break if a couple of rooms were deleted in a row in 2D map.

                if (Level != null && Level.Rooms != null && _selectedRooms != null)
                {
                    _previousRoom = Array.FindIndex(Level.Rooms, item => item == _selectedRooms[0]);
                    if (_previousRoom == -1) _previousRoom = 0; // Always jump to first room in case something went wrong
                }
                else
                    _previousRoom = 0; // Always jump to first room in case something went wrong

                var previous = _selectedRooms;
                _selectedRooms = value.ToArray();
                if (previous == null || previous[0] != _selectedRooms[0])
                    RaiseEvent(new SelectedRoomChangedEvent(previous, value));
                else
                    RaiseEvent(new SelectedRoomsChangedEvent { Previous = previous, Current = value });

                // Reset sector selection
                Sectors.Clear();

                // Keep last selected room index in level settings
                Level.Settings.LastSelectedRoom = Array.FindIndex(Level.Rooms, item => item == _selectedRooms[0]);
            }
        }
        public bool SelectedRoomsContains(Room room) => Array.IndexOf(_selectedRooms, room) != -1;

        public class SelectedRoomChangedEvent : SelectedRoomsChangedEvent
        {
            public new Room Previous => base.Previous[0];
            public new Room Current => base.Current[0];
            internal SelectedRoomChangedEvent(IReadOnlyList<Room> previous, IReadOnlyList<Room> current)
            {
                base.Current = current;
                base.Previous = previous;
            }
        }

        public Room SelectedRoom
        {
            get
            {
                if (_selectedRooms != null)
                    return _selectedRooms[0];
                else
                    return null;
            }
            set
            {
                if (value == _selectedRooms[0])
                    return;
                SelectedRooms = new[] { value };
            }
        }

        public Room PreviousRoom { get { return Level?.Rooms?[_previousRoom] ?? null; } }
        private int _previousRoom;

        public bool IsSelectedRoomEvent(IEditorEvent eventObj)
        {
            if (eventObj == null)
                return false;
            var roomEvent = eventObj as IEditorRoomChangedEvent;
            if (roomEvent == null)
                return true;
            return SelectedRoom != null && roomEvent.Room == SelectedRoom;
        }

        public class SelectedObjectChangedEvent : IEditorPropertyChangedEvent
        {
            public ObjectInstance Previous { get; internal set; }
            public ObjectInstance Current { get; internal set; }
        }
        private ObjectInstance _selectedObject;
        public ObjectInstance SelectedObject
        {
            get { return _selectedObject; }
            set
            {
                // Check that selected object is a valid choice
                if (value != null)
                {
                    if (value.Room == null)
                        throw new ArgumentException("The object to be selected is not inside a room.");
                    if (Array.IndexOf(Level.Rooms, value.Room) == -1)
                        throw new ArgumentException("The object to be selected is not part of the level.");
                }

                if (value != null && value is ISpatial)
                    Sectors.NoteObjectSelected();

                if (value == _selectedObject)
                    return;

                var previous = _selectedObject;
                _selectedObject = value;
                RaiseEvent(new SelectedObjectChangedEvent { Previous = previous, Current = value });
            }
        }

        public class SelectedSectorsChangedEvent : IEditorPropertyChangedEvent
        {
            public SectorSelection Previous { get; internal set; }
            public SectorSelection Current { get; internal set; }
        }

        public class HighlightedSectorChangedEvent : IEditorPropertyChangedEvent
        {
            public SectorSelection Previous { get; internal set; }
            public SectorSelection Current { get; internal set; }
        }

        public class SelectedTexturesChangedEvent : IEditorPropertyChangedEvent
        {
            public TextureArea Previous { get; internal set; }
            public TextureArea Current { get; internal set; }
        }
        private TextureArea _selectedTexture = TextureArea.None;
        public TextureArea SelectedTexture
        {
            get { return _selectedTexture; }
            set
            {
                if (value == _selectedTexture)
                    return;
                var previous = _selectedTexture;
                _selectedTexture = value;
                RaiseEvent(new SelectedTexturesChangedEvent { Previous = previous, Current = value });
            }
        }

        public class ConfigurationChangedEvent : IEditorPropertyChangedEvent
        {
            public bool UpdateLayout { get; internal set; } = false;
            public bool UpdateKeyboardShortcuts { get; internal set; } = false;
            public bool UpdateToolbarLayout { get; internal set; } = false;
            public bool Save { get; internal set; } = false;
        }
        private Configuration _configuration;
        private bool _lastHighQualityLightPreview;
        public Configuration Configuration
        {
            get { return _configuration; }
            set
            {
                if (value == _configuration)
                    return;

                _configuration = value;
                RaiseEvent(new ConfigurationChangedEvent { UpdateLayout = true, UpdateKeyboardShortcuts = true, Save = true });
                UpdateLightingForPreviewQualityChange();
            }
        }

        public class BookmarkedObjectChanged : IEditorPropertyChangedEvent
        {
            public ObjectInstance Previous { get; internal set; }
            public ObjectInstance Current { get; internal set; }
        }
        private ObjectInstance _bookmarkedObject = null;
        public ObjectInstance BookmarkedObject
        {
            get
            {
                // Check that it's still part of the project
                if (Level == null)
                    return null;
                if (!Level.ExistingRooms.SelectMany(room => room.AnyObjects).Contains(_bookmarkedObject))
                    return null;
                return _bookmarkedObject;
            }
            set
            {
                if (value == _bookmarkedObject)
                    return;
                var previous = _bookmarkedObject;
                _bookmarkedObject = value;
                RaiseEvent(new BookmarkedObjectChanged { Previous = previous, Current = value });
            }
        }

        public class HasUnsavedChangesChangedEvent : IEditorPropertyChangedEvent
        {
            public bool Previous { get; internal set; }
            public bool Current { get; internal set; }
        }

        private bool _hasUnsavedChanges;
        public bool HasUnsavedChanges
        {
            get { return _hasUnsavedChanges; }
            set
            {
                if (value == _hasUnsavedChanges)
                    return;
                var previous = _hasUnsavedChanges;
                _hasUnsavedChanges = value;
                RaiseEvent(new HasUnsavedChangesChangedEvent { Previous = previous, Current = value });
            }
        }

        // This is invoked if the loaded wads changed for the level.
        public interface IUpdateLevelSettingsFileWatcher { bool UpdateLevelSettingsFileWatcher { get; set; } }
        public class LoadedWadsChangedEvent : IEditorEventCausesUnsavedChanges, IUpdateLevelSettingsFileWatcher { public bool UpdateLevelSettingsFileWatcher { get; set; } }
        public void LoadedWadsChange(bool updateLevelSettingsFileWatcher = true)
        {
            RaiseEvent(new LoadedWadsChangedEvent { UpdateLevelSettingsFileWatcher = updateLevelSettingsFileWatcher });
        }

        public class LoadedSoundsCatalogsChangedEvent : IEditorEventCausesUnsavedChanges, IUpdateLevelSettingsFileWatcher { public bool UpdateLevelSettingsFileWatcher { get; set; } }
        public void LoadedSoundsCatalogsChange(bool updateLevelSettingsFileWatcher = true)
        {
            RaiseEvent(new LoadedSoundsCatalogsChangedEvent { UpdateLevelSettingsFileWatcher = updateLevelSettingsFileWatcher });
        }

        // This is invoked if the loaded textures changed for the level.
        public class LoadedTexturesChangedEvent : IEditorEventCausesUnsavedChanges, IUpdateLevelSettingsFileWatcher { public LevelTexture NewToSelect { get; set; } = null; public bool UpdateLevelSettingsFileWatcher { get; set; } }
        public void LoadedTexturesChange(LevelTexture newToSelect = null, bool updateLevelSettingsFileWatcher = true)
        {
            RaiseEvent(new LoadedTexturesChangedEvent { NewToSelect = newToSelect, UpdateLevelSettingsFileWatcher = updateLevelSettingsFileWatcher });
        }

        // This is invoked if the loaded imported geometries changed for the level.
        public class LoadedImportedGeometriesChangedEvent : IEditorEventCausesUnsavedChanges, IUpdateLevelSettingsFileWatcher { public bool UpdateLevelSettingsFileWatcher { get; set; } }
        public void LoadedImportedGeometriesChange(bool updateLevelSettingsFileWatcher = true)
        {
            RaiseEvent(new LoadedImportedGeometriesChangedEvent { UpdateLevelSettingsFileWatcher = updateLevelSettingsFileWatcher });
        }

        // This is invoked if the loaded script has changed for the level.
        public class LoadedScriptsChangedEvent : IEditorEventCausesUnsavedChanges { }
        public void LoadedScriptsChange()
        {
            RaiseEvent(new LoadedScriptsChangedEvent());
        }

        // This is invoked if the animated texture sets changed for the level.
        public class AnimatedTexturesChangedEvent : IEditorEventCausesUnsavedChanges { }
        public void AnimatedTexturesChange()
        {
            RaiseEvent(new AnimatedTexturesChangedEvent());
        }

        // This is invoked when the settings object of the level was replaced by another one, for example by an undo, by the level
        // settings window or by the removal of resources. A tool that keeps a list of the settings must drop it or close when it
        // is raised, because the list belongs to the previous settings and edits of it do not reach the level.
        public class LevelSettingsReplacedEvent : IEditorEvent
        {
            public LevelSettings Previous { get; internal set; }
            public LevelSettings Current { get; internal set; }
        }

        // This is invoked if volume triggers were changed for the level.
        public class EventSetsChangedEvent : IEditorEventCausesUnsavedChanges { }
        public void EventSetsChange()
        {
            RaiseEvent(new EventSetsChangedEvent());
        }

        // This is invoked if merged static list was changed for the level.
        public class MergedStaticsChangedEvent : IEditorEventCausesUnsavedChanges { }
        public void MergedStaticsChange()
        {
            RaiseEvent(new MergedStaticsChangedEvent());
        }

        // This is invoked if the animated texture sets changed for the level.
        public class TextureSoundsChangedEvent : IEditorEventCausesUnsavedChanges { }
        public void TextureSoundsChange()
        {
            RaiseEvent(new TextureSoundsChangedEvent());
        }

        // This is invoked if the animated texture sets changed for the level.
        public class BumpmapsChangedEvent : IEditorEventCausesUnsavedChanges { }
        public void BumpmapsChange()
        {
            RaiseEvent(new BumpmapsChangedEvent());
        }

        // This is invoked if game version is changed for the level.
        public class GameVersionChangedEvent : IEditorEventCausesUnsavedChanges { }
        public void GameVersionChange()
        {
            RaiseEvent(new GameVersionChangedEvent());
        }

        // This is invoked after an autosave
        public class AutosaveEvent : IEditorEvent
        {
            public string FileName { get; set; }
            public Exception Exception { get; set; }
            public DateTime Time { get; set; }
        }
        public void AutoSaveCompleted(Exception exception, string fileName, DateTime time)
        {
            RaiseEvent(new AutosaveEvent { Exception = exception, FileName = fileName, Time = time });
        }

        // This is invoked when ever the applied textures in a room change.
        // "null" can be passed, if it is not determinable what room changed.
        public class RoomTextureChangedEvent : IEditorRoomChangedEvent
        {
            public Room Room { get; internal set; }
        }
        public void RoomTextureChange(Room room)
        {
            RaiseEvent(new RoomTextureChangedEvent { Room = room });
        }

        // This is invoked when ever the geometry of the room changed. (eg the room is moved, individual sectors are moved up or down, ...)
        // This is not invoked when other the properties of the room change
        // Textures, room properties like reverbration, objects changed, ...
        public class RoomGeometryChangedEvent : IEditorRoomChangedEvent
        {
            public Room Room { get; internal set; }
        }
        public void RoomGeometryChange(Room room)
        {
            RaiseEvent(new RoomGeometryChangedEvent { Room = room });
        }

        public class RoomLightingChangedEvent : IEditorRoomEvent
        {
            public Room Room { get; internal set; }
        }
        public void RoomLightingChange(Room room)
        {
            RaiseEvent(new RoomLightingChangedEvent { Room = room });
        }

        public void UpdateRoomLighting(Room room)
        {
            ArgumentNullException.ThrowIfNull(room);
            SynchronizationContext.Send(_ => UpdateRoomLightingCore(room), null);
        }

        public void UpdateRoomsLighting(IEnumerable<Room> rooms)
        {
            ArgumentNullException.ThrowIfNull(rooms);

            var distinctRooms = rooms.Where(room => room is not null).Distinct().ToList();

            SynchronizationContext.Send(_ =>
            {
                if (!ShouldRelight)
                {
                    foreach (var room in distinctRooms)
                        room.InvalidateLighting();

                    return;
                }

                RelightRoomsCore(distinctRooms);
            }, null);
        }

        public void RelightRooms(IEnumerable<Room> rooms)
        {
            var distinctRooms = rooms.Distinct().ToList();

            SynchronizationContext.Send(_ => RelightRoomsCore(distinctRooms), null);
        }

        private void RelightRoomsCore(IReadOnlyCollection<Room> rooms)
        {
            Parallel.ForEach(rooms,
                room => room.RebuildLighting(Configuration.Rendering3D_HighQualityLightPreview));

            foreach (var room in rooms)
                RoomLightingChange(room);
        }

        private void UpdateRoomLightingCore(Room room)
        {
            if (!ShouldRelight)
            {
                room.InvalidateLighting();
                return;
            }

            room.RebuildLighting(Configuration.Rendering3D_HighQualityLightPreview);
            RoomLightingChange(room);
        }

        // This is invoked when room pos is changed.
        public class RoomPositionChangedEvent : IEditorRoomChangedEvent
        {
            public Room Room { get; internal set; }
        }
        public void RoomPositionChange(Room room)
        {
            RaiseEvent(new RoomPositionChangedEvent { Room = room });
        }

        // This is invoked when the level is saved an the file name changed.
        public class LevelFileNameChangedEvent : IEditorEvent { }
        public void LevelFileNameChange()
        {
            RaiseEvent(new LevelFileNameChangedEvent());
        }

        // This is invoked when the amount of rooms is changed. (Rooms have been added or removed)
        // "null" can be passed, if it is not determinable what room changed.
        public class RoomListChangedEvent : IEditorEventCausesUnsavedChanges { }
        public void RoomListChange()
        {
            RaiseEvent(new RoomListChangedEvent());
        }

        // This is invoked for all changes to room flags, "Reverbration", ...
        // "null" can be passed, if it is not determinable what room changed.
        public class RoomPropertiesChangedEvent : IEditorRoomChangedEvent
        {
            public Room Room { get; internal set; }
        }
        public void RoomPropertiesChange(Room room)
        {
            if (room == null)
                throw new ArgumentNullException();
            RaiseEvent(new RoomPropertiesChangedEvent { Room = room });
        }

        // This is invoked for all changes to sectors. (eg setting a trigger, adding a portal, setting a sector to monkey, ...)
        // "null" can be passed, if it is not determinable what room changed.
        public class RoomSectorPropertiesChangedEvent : IEditorRoomChangedEvent
        {
            public Room Room { get; internal set; }
        }
        public void RoomSectorPropertiesChange(Room room)
        {
            if (room == null)
                throw new ArgumentNullException();
            RaiseEvent(new RoomSectorPropertiesChangedEvent { Room = room });
        }

        // This is invoked for all changes to objects. (eg changing a light, changing a moveable, moving a static, ...)
        // "null" can be passed, if it is not determinable what object changed.
        public class ObjectChangedEvent : IEditorObjectChangedEvent
        {
            public Room Room { get; internal set; }
            public ObjectInstance Object { get; internal set; }
            public ObjectChangeType ChangeType { get; internal set; }
        }
        public void ObjectChange(ObjectInstance @object, ObjectChangeType changeType)
        {
            ObjectChange(@object, changeType, @object.Room);
        }
        public void ObjectChange(ObjectInstance @object, ObjectChangeType changeType, Room room)
        {
            if (room == null || @object == null)
                throw new ArgumentNullException();

            if (@object is ObjectGroup)
                foreach (var o in ((ObjectGroup)@object).ToList())
                    RaiseEvent(new ObjectChangedEvent { Room = room, Object = o, ChangeType = changeType });
            else
                RaiseEvent(new ObjectChangedEvent { Room = room, Object = @object, ChangeType = changeType });
        }
        public void ObjectChange(IEnumerable<ObjectInstance> objects, ObjectChangeType changeType)
        {
            foreach (ObjectInstance @object in objects)
                ObjectChange(@object, changeType, @object.Room);
        }
        public void ObjectChange(IEnumerable<ObjectInstance> objects, ObjectChangeType changeType, Room room)
        {
            foreach (ObjectInstance @object in objects)
                ObjectChange(@object, changeType, room);
        }

        // This is invoked when level statistics change.
        public class StatisticsChangedEvent : IEditorEvent { }
        private Task _statsTask;
        private readonly object _statsPendingLock = new object();
        private bool _statsPending;
        private bool _statsPendingOnlyRoom = true;

        // Move the camera to the center of a specific sector.
        public class MoveCameraToSectorEvent : IEditorCameraEvent
        {
            public VectorInt2 Sector { get; set; }
        }
        public void MoveCameraToSector(VectorInt2 sector)
        {
            RaiseEvent(new MoveCameraToSectorEvent { Sector = sector });
        }

        // Center the camera inside the current room.
        public class ResetCameraEvent : IEditorCameraEvent
        {
            public bool NewCamera { get; set; }
            public Room? Room { get; set; }
        }
        public void ResetCamera(bool newCamera = false, Room? room = null)
        {
            RaiseEvent(new ResetCameraEvent { NewCamera = newCamera, Room = room });
        }

        // Toggle FlyMode
        public class ToggleFlyModeEvent : IEditorCameraEvent
        {
            public bool FlyModeState { get; set; }
        }
        public void ToggleFlyMode(bool state)
        {
            RaiseEvent(new ToggleFlyModeEvent { FlyModeState = state });
        }
        public bool FlyMode { get; set; } = false;

        // Toggle camera preview (flyby sequence or static camera).
        public class ToggleCameraPreviewEvent : IEditorCameraEvent
        {
            public bool PreviewState { get; set; }
            public PositionBasedObjectInstance Object { get; set; }
        }
        public void ToggleCameraPreview(bool state, PositionBasedObjectInstance obj = null)
        {
            RaiseEvent(new ToggleCameraPreviewEvent { PreviewState = state, Object = obj });
        }
        public CameraPreviewType CameraPreviewMode { get; set; } = CameraPreviewType.None;

        // The flyby sequence currently visible in the timeline; used to redirect pasted cameras to the correct target sequence.
        public ushort? SelectedFlybySequence { get; set; }

        // Camera preview frame updated (live editing or scrub playback).
        public class CameraPreviewFrameEvent : IEditorCameraEvent
        {
            public FlybyCameraInstance FlybyCameraInstance { get; set; }
            public FlybyFrameState? Frame { get; set; }
        }
        public void CameraPreviewUpdated(FlybyCameraInstance flybyCamera)
        {
            RaiseEvent(new CameraPreviewFrameEvent { FlybyCameraInstance = flybyCamera });
        }
        public void CameraPreviewScrub(FlybyFrameState frame)
        {
            RaiseEvent(new CameraPreviewFrameEvent { Frame = frame });
        }

        // Provides access to the current 3D viewport camera. Set by Panel3D on init.
        public Func<Camera> GetViewportCamera { get; set; }

        // Toggle hidden selection (during color picking)
        public class HideSelectionEvent : IEditorEvent
        {
            public bool HideSelection { get; set; }
        }
        public void ToggleHiddenSelection(bool state)
        {
            HiddenSelection = state;
            RaiseEvent(new HideSelectionEvent { HideSelection = state });
        }
        public bool HiddenSelection { get; private set; } = false;

        // Last used palette color
        public class LastUsedPaletteColorChangedEvent : IEditorEvent
        {
            public ColorC Color { get; set; }
        }
        public void LastUsedPaletteColorChange(ColorC color)
        {
            LastUsedPaletteColor = color;
            RaiseEvent(new LastUsedPaletteColorChangedEvent { Color = color });
        }
        public ColorC LastUsedPaletteColor { get; private set; } = new ColorC(128, 128, 128);

        // For resetting global palette to default
        public class ResetPaletteEvent : IEditorEvent { }

        // Select a texture and center the view
        public class SelectTextureAndCenterViewEvent : IEditorEvent
        {
            public TextureArea Texture { get; internal set; }
        }
        public void SelectTextureAndCenterView(TextureArea texture)
        {
            RaiseEvent(new SelectTextureAndCenterViewEvent { Texture = texture });
        }

        // Select different texture set
        public class SelectedLevelTextureChangedSetEvent : IEditorEvent
        {
            public LevelTexture Texture { get; internal set; }
        }
        public void SelectedLevelTextureChanged(LevelTexture texture)
        {
            RaiseEvent(new SelectedLevelTextureChangedSetEvent { Texture = texture });
        }

        // A message for the user, raised from the notifications (see Editor.Forwarding.cs); an empty message removes the one that is shown.
        public class MessageEvent : IEditorEvent
        {
            public bool ForceInMainWindow { get; internal set; }
            public string Message { get; internal set; }
            public PopupType Type { get; internal set; }
        }

        // Init / quit editor events
        public class InitEvent : IEditorEvent { }
        public class EditorQuitEvent : IEditorEvent { }
        public void Quit()
        {
            RaiseEvent(new EditorQuitEvent());
        }

        // Main window focus event
        public class EditorFocusedEvent : IEditorEvent { }
        public void Focus()
        {
            RaiseEvent(new EditorFocusedEvent());
        }

        // Dock content change event. The name is the panel's logical name (e.g. "TexturePanel"),
        // which the WPF shell maps to its AvalonDock ContentId by lowercasing the first letter.
        public class ToolWindowToggleEvent : IEditorEvent
        {
            public string Name { get; internal set; }
        }
        public void ToggleToolWindow(string name)
        {
            RaiseEvent(new ToolWindowToggleEvent() { Name = name });
        }

        // Layout switch events
        public class LayoutSwitchedEvent : IEditorEvent { }
        public class SwitchLayoutEvent : IEditorEvent
        {
            public int LayoutIndex { get; internal set; }
        }
        public void SwitchLayout(int layoutIndex)
        {
            RaiseEvent(new SwitchLayoutEvent() { LayoutIndex = layoutIndex });
        }

        // Default control engage event
        public class DefaultControlActivationEvent : IEditorEvent
        {
            public string ContainerName { get; internal set; }
        }
        public void ActivateDefaultControl(string containerName)
        {
            RaiseEvent(new DefaultControlActivationEvent() { ContainerName = containerName });
        }

        // The main window shows the command palette.
        public class CommandPaletteRequestedEvent : IEditorEvent { }
        public void RequestCommandPalette()
        {
            RaiseEvent(new CommandPaletteRequestedEvent());
        }

        // Undo-redo manager
        public EditorUndoManager UndoManager { get; private set; }

        public class UndoStackChangedEvent : IEditorEvent
        {
            public bool UndoPossible { get; set; }
            public bool RedoPossible { get; set; }
            public bool UndoReversible { get; set; }
            public bool RedoReversible { get; set; }
        }
        public void UndoStackChanged()
        {
            RaiseEvent(new UndoStackChangedEvent() { UndoPossible = UndoManager.UndoPossible, RedoPossible = UndoManager.RedoPossible,
                UndoReversible = UndoManager.UndoReversible, RedoReversible = UndoManager.RedoReversible });
        }

        // Change sector highlights
        public SectorColoringManager SectorColoringManager { get; private set; }

        public void ConfigurationChange(bool updateKeyboardShortcuts = false, bool updateLayout = false, bool updateToolbarLayout = false, bool save = false)
        {
            RaiseEvent(new ConfigurationChangedEvent
            {
                UpdateKeyboardShortcuts = updateKeyboardShortcuts,
                UpdateLayout = updateLayout,
                Save = save,
                UpdateToolbarLayout = updateToolbarLayout
            });

            UpdateLightingForPreviewQualityChange();
        }

        private void UpdateLightingForPreviewQualityChange()
        {
            bool highQualityLightPreview = Configuration.Rendering3D_HighQualityLightPreview;

            if (highQualityLightPreview == _lastHighQualityLightPreview)
                return;

            _lastHighQualityLightPreview = highQualityLightPreview;

            if (Level is not null)
                UpdateRoomsLighting(Level.ExistingRooms);
        }

        // Select a room and (optonally) center the camera
        public void SelectRoom(Room newRoom)
        {
            if (SelectedRoom == newRoom)
                return;
            Sectors.Clear();
            SelectedRoom = newRoom;

            if (Configuration.Rendering3D_ResetCameraOnRoomSwitch)
                ResetCamera(true);
        }

        // Select rooms
        public void SelectRooms(IEnumerable<Room> newRooms, bool prioritizeCurrentRoom = false)
        {
            var firstRoom = SelectedRoom;

            if (newRooms?.FirstOrDefault() != null)
            {
                if (prioritizeCurrentRoom && firstRoom != null && newRooms.Contains(firstRoom))
                    SelectedRooms = newRooms.OrderBy(r => r != firstRoom).ToList();
                else
                    SelectedRooms = newRooms.ToList();
            }
        }

        // Select rooms and center the camera
        public void SelectRoomsAndResetCamera(IEnumerable<Room> newRooms)
        {
            if (newRooms == null)
                return;

            Room oldRoom = SelectedRoom;
            SelectRooms(newRooms);
            Room newRoom = SelectedRoom;
            if (oldRoom != newRoom)
                ResetCamera(true);
        }

        // Select last used room or first available room if not available
        private void SelectLastOrDefaultRoom()
        {
            if (Level.Settings.LastSelectedRoom >= 0 &&
                Level.Rooms[Level.Settings.LastSelectedRoom] != null)
                SelectedRooms = new[] { Level.Rooms[Level.Settings.LastSelectedRoom] };
            else
                SelectedRooms = new[] { Level.Rooms.First(room => room != null) };
        }

        public Room GetRoomAtPosition(Vector3 pos)
        {
            Room selectedRoom = SelectedRoom;

            foreach (var room in Level.Rooms)
            {
                if (room is null)
                    continue;

                BoundingBox b = room.WorldBoundingBox;
                bool sameAlternate = selectedRoom is null || selectedRoom.IsAlternate == room.IsAlternate;

                if (pos.X >= b.Minimum.X && pos.Y >= b.Minimum.Y && pos.Z >= b.Minimum.Z &&
                    pos.X <= b.Maximum.X && pos.Y <= b.Maximum.Y && pos.Z <= b.Maximum.Z &&
                    sameAlternate)
                {
                    return room;
                }
            }

            return null;
        }

        // Show an object by going to the room it, selecting it and centering the camera appropriately.
        public void ShowObject(ObjectInstance objectInstance)
        {
            if (!SelectedRooms.Contains(objectInstance.Room))
                SelectRoom(objectInstance.Room);
            SelectedObject = objectInstance;
        }

        // Call this methode to easily change the settings of the level.
        // All required update methods will be invoked automatically.
        public void UpdateLevelSettings(LevelSettings newSettings)
        {
            if (Level == null || newSettings == null)
                return;

            // Determine what will change when the new settings are applied
            // This has to be done now, because the old state will be lost after the new settings are applied
            bool importedGeometryChanged = !newSettings.ImportedGeometries.SequenceEqual(Level.Settings.ImportedGeometries);
            bool texturesChanged = !newSettings.Textures.SequenceEqual(Level.Settings.Textures);
            bool wadsChanged = !newSettings.Wads.SequenceEqual(Level.Settings.Wads);
            bool soundsChanged = !newSettings.SoundCatalogs.SequenceEqual(Level.Settings.SoundCatalogs);
            bool animatedTexturesChanged = !newSettings.AnimatedTextureSets.SequenceEqual(Level.Settings.AnimatedTextureSets);
            bool mergedStaticsChanged = !newSettings.AutoStaticMeshMerges.SequenceEqual(Level.Settings.AutoStaticMeshMerges);
            bool levelFilenameChanged = newSettings.MakeAbsolute(newSettings.LevelFilePath) != Level.Settings.MakeAbsolute(Level.Settings.LevelFilePath);
            bool gameVersionChanged = newSettings.GameVersion != Level.Settings.GameVersion ||
                                      newSettings.GameEnableExtraBlendingModes != Level.Settings.GameEnableExtraBlendingModes ||
                                      newSettings.GameEnableExtraReverbPresets != Level.Settings.GameEnableExtraReverbPresets;
            bool lightQualityChanged = newSettings.DefaultLightQuality != Level.Settings.DefaultLightQuality ||
                                       newSettings.OverrideIndividualLightQualitySettings != Level.Settings.OverrideIndividualLightQualitySettings;

            // Update the current settings
            var previousSettings = Level.Settings;

            Level.ApplyNewLevelSettings(newSettings, instance => ObjectChange(instance, ObjectChangeType.Change));

            // Update state
            if (importedGeometryChanged)
                LoadedImportedGeometriesChange(false);

            if (texturesChanged)
                LoadedTexturesChange(null, false);

            if (wadsChanged)
                LoadedWadsChange(false);

            if (soundsChanged)
                LoadedSoundsCatalogsChange(false);

            if (animatedTexturesChanged)
                AnimatedTexturesChange();

            if (mergedStaticsChanged)
                MergedStaticsChange();

            if (levelFilenameChanged)
                LevelFileNameChange();

            if (gameVersionChanged)
                GameVersionChange();

            if (lightQualityChanged && Configuration.Rendering3D_HighQualityLightPreview)
                UpdateRoomsLighting(Level.ExistingRooms);

            _levelSettingsWatcher?.WatchLevelSettings(Level.Settings);

            HasUnsavedChanges = true;

            // Last, so that tools that react to it see the state that the events above announced.
            if (!ReferenceEquals(previousSettings, Level.Settings))
                RaiseEvent(new LevelSettingsReplacedEvent { Previous = previousSettings, Current = Level.Settings });
        }

#nullable enable

        /// <summary>
        /// Applies new level settings like <see cref="UpdateLevelSettings"/> and makes the change undoable. Use it for changes that the
        /// user makes, not for pasting. Nothing is pushed for the settings if they did not change.
        /// </summary>
        /// <param name="newSettings">The settings to apply.</param>
        /// <param name="companions">Further undo steps of the same user action, which are pushed together with the settings step.</param>
        public void UpdateLevelSettingsWithUndo(LevelSettings newSettings, params UndoRedoInstance[] companions)
        {
            if (Level is null)
                return;

            var before = LevelSettingsSnapshot.Capture(Level, newSettings);

            UpdateLevelSettings(newSettings);
            UndoManager.PushLevelSettingsChanged(before, companions);
        }

        // The resource changes that run in the background and have not pushed their undo step yet. Another resource change would push
        // its step first and the late step of the background change would land on top of it, against the order of the actions.
        private int _pendingBackgroundResourceChanges;

        /// <summary>
        /// Returns whether a change of the level resources may start. While one runs in the background it may not: the user gets a
        /// message and the caller must not run its action.
        /// </summary>
        public bool EnsureNoResourceChangePending()
        {
            if (_pendingBackgroundResourceChanges == 0)
                return true;

            _notifications.Notify("A resource is still being reloaded; try again when it finishes.", PopupType.Info);
            return false;
        }

        internal void EndBackgroundResourceChange()
            => _pendingBackgroundResourceChanges--;

        /// <summary>
        /// Starts the undo step of a change of the level resources that the caller applies in place, for example adding a wad or a
        /// texture, or changing the path of a resource. Dispose the returned scope after the change. Use
        /// <see cref="UpdateLevelSettingsWithUndo"/> instead for a change that removes resources, because it applies a replacement.
        /// </summary>
        /// <param name="announceChange">
        /// Applies the change to a copy of the settings, so the step knows the resources that the change adds. Leave it out for a
        /// change that only edits the values of resources that already exist.
        /// </param>
        /// <param name="blockUndoReason">
        /// Blocks undo and redo with this message until the scope is disposed, for a change that is applied in the background.
        /// </param>
        public ResourceChangeScope BeginResourceChange(Action<LevelSettings>? announceChange = null, string? blockUndoReason = null)
        {
            if (Level is null)
                return new ResourceChangeScope(this, null, null);

            var replacement = Level.Settings.Clone();

            announceChange?.Invoke(replacement);

            var undoBlock = blockUndoReason is null ? null : UndoManager.BlockUndo(blockUndoReason);

            if (undoBlock is not null)
                _pendingBackgroundResourceChanges++;

            return new ResourceChangeScope(this, LevelSettingsSnapshot.Capture(Level, replacement), undoBlock);
        }

#nullable restore

        // Configuration
        private LevelSettingsWatcher _levelSettingsWatcher;
        private FileSystemWatcherManager _configurationWatcher;
        private bool _configurationIsLoadedFromFile = false;

        private class ConfigurationWatchedObj : FileSystemWatcherManager.WatchedObj
        {
            public Editor Parent;
            public override IEnumerable<string> Directories => null;
            public override IEnumerable<string> Files { get { return new[] { Parent.Configuration.GetDefaultPath() }; } }

            public override string Name => "Configuration";
            public override bool IsRepresentingSameObject(FileSystemWatcherManager.WatchedObj other) => other is ConfigurationWatchedObj;
            public override void TryReload(FileSystemWatcherManager sender, FileSystemWatcherManager.ReloadArgs e)
            {
                Configuration configuration = Parent.Configuration.Load<Configuration>(Parent.Configuration.GetDefaultPath());

                // Update configuration
                Parent.SynchronizationContext.Send(o =>
                {
                    try
                    {
                        Parent._configurationIsLoadedFromFile = true; // Don't save the configuration in a loop.
                        Parent.Configuration = configuration;
                    }
                    finally
                    {
                        Parent._configurationIsLoadedFromFile = false;
                    }
                }, null);
            }
        }

        private void Editor_EditorEventRaised(IEditorEvent obj)
        {
            // Update configuration watcher
            if (obj is ConfigurationChangedEvent)
            {
                if (((ConfigurationChangedEvent)obj).Save && !_configurationIsLoadedFromFile)
                    Configuration.SaveTry();

                _autoSavingTimer.Interval = Configuration.AutoSave_TimeInSeconds > 0
                    ? TimeSpan.FromSeconds(Configuration.AutoSave_TimeInSeconds) : TimeSpan.FromMilliseconds(int.MaxValue);
                _autoSavingTimer.IsEnabled = Configuration.AutoSave_Enable && HasUnsavedChanges;

                if (Configuration.Editor_ReloadFilesAutomaticallyWhenChanged != (_levelSettingsWatcher != null))
                    if (Configuration.Editor_ReloadFilesAutomaticallyWhenChanged)
                    {
                        _levelSettingsWatcher = new LevelSettingsWatcher(
                            (sender, e) => LoadedTexturesChange(null, false),
                            (sender, e) => LoadedWadsChange(false),
                            (sender, e) => LoadedSoundsCatalogsChange(false),
                            (sender, e) => LoadedImportedGeometriesChange(true),
                            SynchronizationContext);
                    }
                    else
                    {
                        _levelSettingsWatcher?.Dispose();
                        _levelSettingsWatcher = null;
                    }

                // Update coloring info
                SectorColoringManager.ColoringInfo.SectorColorScheme = Configuration.UI_ColorScheme;

                // Resize undo stack if needed
                UndoManager.Resize(Configuration.Editor_UndoDepth);

                // Update tools
                _lastFaceEditTool = Configuration.UI_LastTexturingTool;
                _lastGeometryTool = Configuration.UI_LastGeometryTool;
                _lastObjectPlacementTool = Configuration.UI_LastObjectPlacementTool;

                if (Mode == EditorMode.Geometry)
                    Tool = Configuration.UI_LastGeometryTool;
                else
                    Tool = Configuration.UI_LastTexturingTool;
            }

            if (obj is IEditorObjectChangedEvent ||
                obj is SelectedRoomsChangedEvent ||
                obj is MergedStaticsChangedEvent ||
                obj is LoadedImportedGeometriesChangedEvent ||
                obj is LoadedWadsChangedEvent ||
                obj is LoadedTexturesChangedEvent ||
                obj is GameVersionChangedEvent ||
                obj is ConfigurationChangedEvent)
            {
                UpdateLevelStatistics(false);
            }

            if (obj is RoomGeometryChangedEvent ||
                obj is RoomTextureChangedEvent ||
                obj is RoomPropertiesChangedEvent)
            {
                if ((obj as IEditorRoomChangedEvent).Room == SelectedRoom)
                    UpdateLevelStatistics(true);
            }

            if (obj is LevelCompilationCompletedEvent)
            {
                var evt = obj as LevelCompilationCompletedEvent;
                Stats.BoxCount = evt.BoxCount;
                Stats.OverlapCount = evt.OverlapCount;
                Stats.TextureCount = evt.TextureCount;
                UpdateLevelStatistics(false, false, true);
            }

            if (obj is LevelChangedEvent)
            {
                var evnt = obj as LevelChangedEvent;
                var settings = evnt.Current.Settings;
                UpdateLevelStatistics(false, true);
            }

            // Reset notifications, when changeing between 2D and 3D mode
            // Also reset selected sectors if wanted and restore last tool for desired mode
            if (obj is ModeChangedEvent)
            {
                var @event = (ModeChangedEvent)obj;
                if ((@event.Previous == EditorMode.Map2D) != (@event.Current == EditorMode.Map2D))
                    _notifications.Clear();
                if (Configuration.UI_DiscardSelectionOnModeSwitch)
                    Sectors.Clear();

                if (@event.Current == EditorMode.Geometry)
                    Tool = _lastGeometryTool;
                else if (@event.Current == EditorMode.ObjectPlacement)
                    Tool = _lastObjectPlacementTool;
                else
                    Tool = _lastFaceEditTool;

                // If the mode switched to lighting mode, relight all rooms which have `PendingRelight` set to true
                if (@event.Current == EditorMode.Lighting)
                {
                    RelightRoomsCore(Level.Rooms.Where(room => room?.PendingRelight == true).ToList());
                }
            }

            // Backup last used tool for next mode
            if (obj is ToolChangedEvent)
            {
                var @event = (ToolChangedEvent)obj;
                if (Mode == EditorMode.Geometry)
                {
                    _lastGeometryTool = @event.Current;
                    Configuration.UI_LastGeometryTool = _lastGeometryTool;
                }
                else if (Mode == EditorMode.ObjectPlacement)
                {
                    _lastObjectPlacementTool = @event.Current;
                    Configuration.UI_LastObjectPlacementTool = _lastObjectPlacementTool;
                }
                else
                {
                    _lastFaceEditTool = @event.Current;
                    Configuration.UI_LastTexturingTool = _lastFaceEditTool;
                }
            }

            // Reset highlight, because otherwise it will stuck until _toolHandler.Disengage() is
            // explicitly called. The constructor sets the tool before the first level has a session.
            if (obj is ModeChangedEvent || obj is ToolChangedEvent)
                _sectors?.Highlight(SectorSelection.None);

            // Update room selection so that no deleted rooms are selected
            if (obj is RoomListChangedEvent)
            {
                if (SelectedRooms == null) return;
                List<Room> newSelection = SelectedRooms.Intersect(Level.ExistingRooms).ToList();
                if (newSelection.FirstOrDefault() == null)
                    SelectLastOrDefaultRoom();
                else if (newSelection.Contains(SelectedRoom))
                    SelectRooms(newSelection);
                else
                    SelectRoomsAndResetCamera(newSelection);

                if (SelectedObject != null && !newSelection.Contains(SelectedObject.Room))
                    SelectedObject = null;

                UpdateLevelStatistics(false);
            }

            // Update unsaved changes state
            if (obj is IEditorEventCausesUnsavedChanges)
            {
                HasUnsavedChanges = true;
                _autoSavingTimer.IsEnabled = _configuration.AutoSave_Enable;
            }

            // Make sure an object that was removed isn't selected
            if ((obj as IEditorObjectChangedEvent)?.ChangeType == ObjectChangeType.Remove)
            {
                var removedObject = ((IEditorObjectChangedEvent)obj).Object;

                if (removedObject == SelectedObject)
                {
                    SelectedObject = null;
                }
                else
                {
                    var og = SelectedObject as ObjectGroup;
                    var item = removedObject as ItemInstance;
                    if (og != null && item != null)
                    {
                        og.Remove(item);

                        if (!og.Any())
                            SelectedObject = null;
                    }
                }
            }

            // Update level settings watcher
            if (obj is IUpdateLevelSettingsFileWatcher && ((IUpdateLevelSettingsFileWatcher)obj).UpdateLevelSettingsFileWatcher)
                _levelSettingsWatcher?.WatchLevelSettings(Level.Settings);

            // Update bookmarks
            if (obj is LevelChangedEvent ||
                (obj is ObjectChangedEvent &&
                    ((ObjectChangedEvent)obj).ChangeType == ObjectChangeType.Remove) &&
                    ((ObjectChangedEvent)obj).Object == _bookmarkedObject)
            {
                BookmarkedObject = null;
            }
        }

        private void UpdateLevelStatistics(bool onlyRoom, bool resetCompilationStats = false, bool force = false)
        {
            // Don't update stats if option is unset or there is no level

            if (!Configuration.Window_Layout.ShowStats || Level == null)
                return;

            // Don't update stats if already updating

            if (_statsTask != null &&
               (_statsTask.IsCompleted == false ||
                _statsTask.Status == TaskStatus.Running ||
                _statsTask.Status == TaskStatus.WaitingToRun ||
                _statsTask.Status == TaskStatus.WaitingForActivation))
            {
                // Remember the request: the running pass may have started before the last change (for example before
                // the selected room was set while a level is loading) and would leave stale numbers.
                lock (_statsPendingLock)
                {
                    _statsPending = true;
                    _statsPendingOnlyRoom &= onlyRoom;
                }

                return;
            }

            // Parallelize stats collection to speed up things

            _statsTask = Task.Factory.StartNew(() =>
            {
                bool again;

                do
                {
                again = false;

                // Wrap updating into try-catch block to ignore stats updating
                // in case there's race condition which is unlikely from tests

                try
                {
                    StatisticSummary stats;

                    if (onlyRoom)
                    {
                        stats = Stats;
                        if (resetCompilationStats)
                            stats.BoxCount = stats.OverlapCount = stats.TextureCount = 0;
                    }
                    else
                    {
                        if (resetCompilationStats)
                            stats = new StatisticSummary();
                        else
                            stats = new StatisticSummary() { BoxCount = Stats.BoxCount, OverlapCount = Stats.OverlapCount, TextureCount = Stats.TextureCount };
                    }

                    if (SelectedRoom != null)
                        SelectedRoom.GetGeometryStatistics(out stats.RoomStats.VertexCount, out stats.RoomStats.FaceCount);

                    // Ignore object stats if only room geometry is updated
                    if (!onlyRoom) foreach (var r in Level.ExistingRooms)
                    {
                        stats.RoomCount++;

                        foreach (var obj in r.Objects)
                        {
                            if (obj is MoveableInstance)
                            {
                                // Ignore AI objects since they don't count as moveables
                                if (TrCatalog.IsMoveableAI(Level.Settings.GameVersion, (obj as MoveableInstance).WadObjectId.TypeId))
                                    continue;

                                stats.LevelStats.MoveableCount++;
                                if (r == SelectedRoom)
                                    stats.RoomStats.MoveableCount++;
                            }

                            if (obj is StaticInstance)
                            {
                                stats.LevelStats.StaticCount++;
                                if (r == SelectedRoom)
                                    stats.RoomStats.StaticCount++;
                            }

                            if (obj is LightInstance)
                            {
                                // Ignore disabled and effect lights since they never added

                                var light = obj as LightInstance;
                                if (!light.Enabled)
                                    continue;

                                stats.LevelStats.LightCount++;
                                if (r == SelectedRoom)
                                    stats.RoomStats.LightCount++;

                                // Additionally count dynamic lights separately

                                if (light.Type != LightType.Effect && light.IsDynamicallyUsed)
                                {
                                    stats.LevelStats.DynLightCount++;
                                    if (r == SelectedRoom)
                                        stats.RoomStats.DynLightCount++;
                                }
                            }

                            if (obj is CameraInstance)
                            {
                                stats.LevelStats.CameraCount++;
                                if (r == SelectedRoom)
                                    stats.RoomStats.CameraCount++;
                            }

                            if (obj is FlybyCameraInstance)
                            {
                                stats.LevelStats.FlybyCount++;
                                if (r == SelectedRoom)
                                    stats.RoomStats.FlybyCount++;
                            }
                        }

                        foreach (var obj in r.SectorObjects)
                        {
                            if (obj is TriggerInstance)
                            {
                                stats.LevelStats.TriggerCount++;
                                if (r == SelectedRoom)
                                    stats.RoomStats.TriggerCount++;
                            }
                        }
                    }

                    if (onlyRoom || force || stats != Stats)
                    {
                        Stats = stats;
                        RaiseEvent(new StatisticsChangedEvent());
                    }
                }
                catch
                {
                    logger.Warn("Statistics update collision, data was updated faster than stats collection.");
                }

                lock (_statsPendingLock)
                {
                    if (_statsPending)
                    {
                        onlyRoom = _statsPendingOnlyRoom;
                        _statsPending = false;
                        _statsPendingOnlyRoom = true;
                        again = true;
                    }
                }
                }
                while (again);
            });
        }

        public class LevelCompilationCompletedEvent : IEditorEvent
        {
            public int BoxCount { get; internal set; }
            public int OverlapCount { get; internal set; }
            public int TextureCount { get; internal set; }
            public String InfoString { get;internal set; }
        }

        public class SuspendRenderingEvent : IEditorEvent { }
        public class ResumeRenderingEvent : IEditorEvent { }

        // Auto saving
#nullable enable
        private readonly DispatcherTimer _autoSavingTimer = new(DispatcherPriority.Background);
        private volatile bool _currentlyAutoSaving;
        private void OnAutoSaveTick(object? sender, EventArgs e) => AutoSave();
#nullable restore

        private void AutoSave()
        {
            Level level = Level; // Copy the member variables to local variables so that the we will have slightly higher chance to succeed in the parallel thread.
            Configuration configuration = Configuration;
            if (!configuration.AutoSave_Enable)
                return;
            if (!HasUnsavedChanges || level == null)
                return;

            // Start a new thread
            // This may be a little bit unsafe and produce a corrupt file but let's hope for the best :/
            var threadAutosave = new Thread(() =>
            {
                if (_currentlyAutoSaving)
                    return;
                try
                {
                    _currentlyAutoSaving = true;

                    // Figure out data folder
                    string path;
                    string fileNameBase;
                    if (string.IsNullOrEmpty(level.Settings.LevelFilePath))
                    {
                        // An untitled level has no folder of its own: its backups go to the user data of Tomb Editor, never to the install folder.
                        path = Path.Combine(SuiteUserData.GetToolFolder(SuiteUserData.TombEditor), "Autosave");
                        Directory.CreateDirectory(path);
                        fileNameBase = "Untitled";
                    }
                    else
                    {
                        path = Path.GetDirectoryName(level.Settings.LevelFilePath);
                        fileNameBase = Path.GetFileNameWithoutExtension(level.Settings.LevelFilePath);
                    }

                    // Create the new filename
                    DateTime Now = DateTime.Now;
                    string fileName;
                    if (configuration.AutoSave_NamePutDateFirst)
                        fileName = Now.ToString(configuration.AutoSave_DateTimeFormat, System.Globalization.CultureInfo.CurrentCulture) + configuration.AutoSave_NameSeparator + fileNameBase;
                    else
                        fileName = fileNameBase + configuration.AutoSave_NameSeparator + Now.ToString(configuration.AutoSave_DateTimeFormat, System.Globalization.CultureInfo.CurrentCulture);
                    fileName = Path.Combine(path, fileName + ".backup.prj2");

                    // Save project
                    Prj2Writer.SaveToPrj2(fileName, level);

                    // Consider cleaning up directory
                    if (configuration.AutoSave_CleanupEnable)
                    {
                        // Get all compatible projects
                        var directory = new DirectoryInfo(path);
                        var filesOrdered = directory.EnumerateFiles(configuration.AutoSave_NamePutDateFirst ? "*" + configuration.AutoSave_NameSeparator + fileNameBase + ".backup.prj2" : fileNameBase + configuration.AutoSave_NameSeparator + "*.backup.prj2")
                                                    .OrderBy(d => d.Name)
                                                    .Select(d => d.Name)
                                                    .ToList();

                        // Clean a bit the directory
                        int numFilesToDelete = filesOrdered.Count - configuration.AutoSave_CleanupMaxAutoSaves;
                        for (int i = 0; i < numFilesToDelete; i++)
                            File.Delete(Path.Combine(path, filesOrdered[i]));
                    }

                    AutoSaveCompleted(null, fileName, Now);
                }
                catch (Exception exc)
                {
                    logger.Error(exc, "Auto save failed!");
                    AutoSaveCompleted(exc, "", DateTime.Now);
                }
                finally
                {
                    _currentlyAutoSaving = false;
                }
            });
            threadAutosave.Start();
        }

        // Construction
        public SynchronizationContext SynchronizationContext { get; }

        // The level session host holds the level and the state of the level; the messenger carries the changes of that state, and the notifications post the messages for the user
        // on it. The program passes the ones of its container, and an editor made without them (tests, tools) makes a small container of its own.
        private readonly ILevelSessionHost _sessions;
        private readonly IMessenger _messenger;
        private readonly INotificationService _notifications;

        public Editor(SynchronizationContext synchronizationContext, Configuration configuration, Level level)
            : this(synchronizationContext, configuration, level, CreateOwnServices())
        { }

        private Editor(SynchronizationContext synchronizationContext, Configuration configuration, Level level, IServiceProvider ownServices)
            : this(synchronizationContext, configuration, level, ownServices.GetRequiredService<ILevelSessionHost>(), ownServices.GetRequiredService<IMessenger>(),
                ownServices.GetRequiredService<INotificationService>())
        { }

        public Editor(SynchronizationContext synchronizationContext, Configuration configuration, Level level, ILevelSessionHost sessions, IMessenger messenger,
            INotificationService notifications)
        {

            if (synchronizationContext == null)
                throw new ArgumentNullException(nameof(synchronizationContext));
            Editor.Instance = this;
            SynchronizationContext = synchronizationContext;
            _sessions = sessions;
            _messenger = messenger;
            _notifications = notifications;
            RegisterServiceMessages();
            Configuration = configuration;
            SectorColoringManager = new SectorColoringManager(this);
            UndoManager = new EditorUndoManager(this, configuration.Editor_UndoDepth);
            EditorEventRaised += Editor_EditorEventRaised;

            _configurationWatcher = new FileSystemWatcherManager();
            _configurationWatcher.UpdateAllFiles(new[] { new ConfigurationWatchedObj { Parent = this } });
            _autoSavingTimer.Tick += OnAutoSaveTick;

            _configurationIsLoadedFromFile = true;
            Editor_EditorEventRaised(new ConfigurationChangedEvent { UpdateKeyboardShortcuts = true });
            _configurationIsLoadedFromFile = false;
            Level = level;

            // Make border wall grids, as in dxtre3d
            if (configuration.Editor_GridNewRoom)
                EditorActions.GridWallsSquares(level.Rooms[0], level.Rooms[0].LocalArea, false, false);
        }

        public void Dispose()
        {
            SectorColoringManager?.Dispose();
            _autoSavingTimer.Stop();
            _autoSavingTimer.Tick -= OnAutoSaveTick;
            _levelSettingsWatcher?.Dispose();
            _configurationWatcher?.Dispose();
            _messenger.UnregisterAll(this);
        }

        public Editor(SynchronizationContext synchronizationContext, Configuration configuration, ILevelSessionHost sessions, IMessenger messenger, INotificationService notifications)
            : this(synchronizationContext, configuration, Level.CreateSimpleLevel(configuration.Editor_DefaultProjectGameVersion), sessions, messenger, notifications)
        { }

        // The small container is not disposed with the editor: that would end the level session, and views that outlive a disposed editor still read its level. It holds no
        // resource besides the session.
        private static ServiceProvider CreateOwnServices()
            => new ServiceCollection().AddTombEditorMessenger().AddTombEditorNotifications().AddLevelSessionServices().BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });

        public static Editor Instance;

        private int _highlightedSplit;

        /// <summary>
        /// 0 means that QA WS ED RF will behave as usual, while 1 - 9 will make them behave as if the corresponding number key was pressed.
        /// </summary>
        public int HighlightedSplit
        {
            get { return _highlightedSplit; }
            set
            {
                if (_highlightedSplit == value)
                    return;

                int previous = _highlightedSplit;
                _highlightedSplit = value;

                RaiseEvent(new HighlightedSplitChangedEvent { Previous = previous, Current = value });
            }
        }

        public bool IsPreciseGeometryAllowed
            => Level.Settings.GameVersion is TRVersion.Game.TombEngine || Configuration.Editor_EnableStepHeightControlsForUnsupportedEngines;

        public int IncrementReference => IsPreciseGeometryAllowed ? Configuration.Editor_StepHeight : Level.FullClickHeight;

        public bool ShouldRelight => Mode is EditorMode.Lighting;
    }
}
