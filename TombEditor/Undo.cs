#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using TombEditor.Settings;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.SectorStructs;
using TombLib.Utils;
using TombLib.Wad;

namespace TombEditor
{
    public abstract class EditorUndoRedoInstance : UndoRedoInstance
    {
        public EditorUndoManager Parent;

        public Room? Room { get; internal set; }
        protected EditorUndoRedoInstance(EditorUndoManager parent, Room? room) { Parent = parent; Room = room; }
    }

    public class EditorUndoRedoBatch : EditorUndoRedoInstance
    {
        private readonly List<EditorUndoRedoInstance> _instances;

        public EditorUndoRedoBatch(EditorUndoManager parent, IEnumerable<EditorUndoRedoInstance> instances) : base(parent, null)
        {
            _instances = [.. instances];

            Valid = () => _instances.All(instance => instance.Valid == null || instance.Valid());
            UndoAction = () => Execute(() => _instances.ForEach(instance => instance.UndoAction?.Invoke()));
            RedoInstance = () => new EditorUndoRedoBatch(Parent, _instances.Select(instance => (EditorUndoRedoInstance)instance.RedoInstance()));
        }

        internal IReadOnlyList<EditorUndoRedoInstance> Instances => _instances;

        private void Execute(Action action)
        {
            Parent.BeginLightingBatch();

            try
            {
                action();
            }
            finally
            {
                Parent.EndLightingBatch();
            }
        }
    }

    public class AddSectorBasedObjectUndoInstance : EditorUndoRedoInstance
    {
        private SectorBasedObjectInstance SectorObject;

        public AddSectorBasedObjectUndoInstance(EditorUndoManager parent, SectorBasedObjectInstance obj) : base(parent, obj.Room)
        {
            SectorObject = obj;
            Valid = () => SectorObject != null && SectorObject.Room != null && Room != null && SectorObject.Room == Room && Room.ExistsInLevel;
            UndoAction = () => EditorActions.DeleteObjectWithoutUpdate(SectorObject);

            // The redo puts a trigger back at its place in the trigger lists of its sectors, which are recorded before the undo deletes it.
            if (obj is TriggerInstance trigger)
                RedoInstance = () => ObjectsDeletionUndoInstance.Capture(Parent, trigger);
        }
    }

    public class AddRoomUndoInstance : EditorUndoRedoInstance
    {
        public AddRoomUndoInstance(EditorUndoManager parent, Room room) : base(parent, room)
        {
            // The undo deletes the room without a record, which also deletes the triggers that point at the room (as their target, timer or extra).
            // Such a trigger can only come from an edit that has no undo step, and it would be lost for good.
            Valid = () => Room != null && Room.ExistsInLevel && Room.AnyObjects.Count() == 0 && !IsPointedAtFromOutside(parent.Editor.Level, Room);
            UndoAction = () => EditorActions.DeleteRooms(new[] { Room }, null, recordUndo: false);
        }

        internal static bool IsPointedAtFromOutside(Level level, Room room)
            => level.FindTriggersPointingAt([], [room]).Any(trigger => trigger.Room != room);
    }

    public class AddAdjoiningRoomUndoInstance : EditorUndoRedoInstance
    {
        private Room? ParentRoom;

        public AddAdjoiningRoomUndoInstance(EditorUndoManager parent, Room room) : base(parent, room)
        {
            ParentRoom = room.Portals.Count() == 1 ? room.Portals.First().AdjoiningRoom : null;

            Valid = () => Room != null && ParentRoom != null &&
                         Room.ExistsInLevel && ParentRoom.ExistsInLevel &&
                         Room.Portals.Count(p => p.AdjoiningRoom == ParentRoom) == 1 && Room.AnyObjects.Count(obj => (obj is PortalInstance)) == 1 &&
                         Room.AnyObjects.Count(obj => !(obj is PortalInstance)) == 0 &&
                         !AddRoomUndoInstance.IsPointedAtFromOutside(parent.Editor.Level, Room);

            UndoAction = () =>
            {
                Parent.Editor.SelectedRoom = ParentRoom;
                EditorActions.DeleteRooms(new[] { Room }, null, recordUndo: false);
            };
        }
    }

    public class MoveRoomsUndoInstance : EditorUndoRedoInstance
    {
        VectorInt3 Delta;
        List<Room> Rooms;
        Dictionary<Room, VectorInt2> Sizes = new Dictionary<Room, VectorInt2>();

        public MoveRoomsUndoInstance(EditorUndoManager parent, List<Room> rooms, VectorInt3 delta) : base(parent, null)
        {
            Delta = -delta;
            Rooms = rooms;
            Rooms.ForEach(room => Sizes.Add(room, room.SectorSize));

            Valid = () => Rooms != null && Rooms.All(room => room != null && room.ExistsInLevel && !room.Properties.Locked) &&
                                           Rooms.All(room => !Parent.Editor.Level.GetConnectedRooms(room).Except(Rooms).Any()) &&
                                           Rooms.All(room => Sizes.ContainsKey(room) && room.SectorSize == Sizes[room]);
            UndoAction = () => EditorActions.MoveRooms(Delta, Rooms, true);
            RedoInstance = () => new MoveRoomsUndoInstance(Parent, Rooms, Delta);
        }

        internal IReadOnlyList<Room> MovedRooms => Rooms;
    }

#nullable enable
    public class AddRemoveObjectUndoInstance : EditorUndoRedoInstance
    {
        private PositionBasedObjectInstance UndoObject;
        private bool Created;
        private readonly ObjectDeletionRecord? _deletion;

        public AddRemoveObjectUndoInstance(EditorUndoManager parent, PositionBasedObjectInstance obj, bool created, Room? room = null) : base(parent, room ?? obj.Room)
        {
            Created = created;
            UndoObject = obj;

            // Deleting the object also deletes the triggers that point to it: record them and the place of the object while it is still in its room.
            if (!created)
                _deletion = ObjectDeletionRecord.Capture(parent.Editor.Level, [obj], [], Room);

            Valid = () =>
            {
                var result = UndoObject != null && ((Created && UndoObject.Room != null) ||
                (!Created && Room is { ExistsInLevel: true } && _deletion is not null && _deletion.CanRestore(Parent.Editor.Level)));

                if (!result) return result;

                // Special case for imported geometry: in case user deletes model from geometry list, we should prevent it from reappearing on the map.

                if (UndoObject is ImportedGeometryInstance { Model: { } model } && Room?.Level.Settings.ImportedGeometries.Contains(model) != true)
                    return false;

                return result;
            };

            UndoAction = () =>
            {
                if (Created)
                {
                    if (Parent.Editor.SelectedObject is ObjectGroup group && group.Contains(UndoObject))
                        Parent.Editor.SelectedObject = null;

                    EditorActions.DeleteObjectWithoutUpdate(UndoObject);
                }
                else
                {
                    // Back into the room at its old index, with the triggers that were deleted with it.
                    _deletion?.Restore(Parent.Editor);
                    Parent.Editor.SelectedObject = UndoObject;
                    EditorActions.RebuildLightsForObject(UndoObject);
                    Parent.Editor.ObjectChange(UndoObject, ObjectChangeType.Change);
                }
            };

            RedoInstance = () =>
            {
                var result = new AddRemoveObjectUndoInstance(Parent, UndoObject, !Created);
                result.Room = Room; // Relink parent room
                return result;
            };
        }

        // Whether the step that pushed the instance created the object, so the undo removes it; otherwise the step removed it.
        internal bool IsCreation => Created;
    }

#nullable restore

    public class TransformObjectUndoInstance : EditorUndoRedoInstance
    {
        private PositionBasedObjectInstance UndoObject;
        private Vector3 Position;

        // Optional fields for various interface types

        private Vector3? Size = null;
        private float? Scale = null;
        private float? RotationY = null;
        private float? RotationX = null;
        private float? Roll = null;

        public TransformObjectUndoInstance(EditorUndoManager parent, PositionBasedObjectInstance obj) : base(parent, obj.Room)
        {
            UndoObject = obj;
            Position = obj.Position;

            if (obj is ISizeable) Size = ((ISizeable)obj).Size;
            if (obj is IScaleable) Scale = ((IScaleable)obj).Scale;
            if (obj is IRotateableY) RotationY = ((IRotateableY)obj).RotationY;
            if (obj is IRotateableYX) RotationX = ((IRotateableYX)obj).RotationX;
            if (obj is IRotateableYXRoll) Roll = ((IRotateableYXRoll)obj).Roll;

            Valid = () => UndoObject != null && UndoObject.Room != null && Room.ExistsInLevel;

            UndoAction = () =>
            {
                bool roomChanged = false;
                Room oldRoom = null;

                if (UndoObject.Room != Room)
                {
                    oldRoom = UndoObject.Room;
                    oldRoom.RemoveObject(Parent.Editor.Level, UndoObject);
                    Parent.Editor.ObjectChange(UndoObject, ObjectChangeType.Remove, oldRoom);

                    Room.AddObject(Parent.Editor.Level, UndoObject);
                    Parent.Editor.ObjectChange(UndoObject, ObjectChangeType.Add);

                    roomChanged = true;
                }

                UndoObject.Position = Position;
                if (UndoObject is ISizeable && Size.HasValue) ((ISizeable)obj).Size = Size.Value;
                if (UndoObject is IScaleable && Scale.HasValue) ((IScaleable)obj).Scale = Scale.Value;
                if (UndoObject is IRotateableY && RotationY.HasValue) ((IRotateableY)obj).RotationY = RotationY.Value;
                if (UndoObject is IRotateableYX && RotationX.HasValue) ((IRotateableYX)obj).RotationX = RotationX.Value;
                if (UndoObject is IRotateableYXRoll && Roll.HasValue) ((IRotateableYXRoll)obj).Roll = Roll.Value;

                // Rebuild lighting!
                if (UndoObject is LightInstance)
                {
                    if (roomChanged)
                        Parent.UpdateRoomsLighting([oldRoom, Room]);
                    else
                        Parent.UpdateRoomLighting(Room);
                }

                // Move origin of object group, if it contains object
                if (Parent.Editor.SelectedObject is ObjectGroup)
                {
                    var group = ((ObjectGroup)Parent.Editor.SelectedObject);
                    if (group.RootObject == UndoObject)
                        group.SetOrigin(group.RootObject.Position);
                }

                if (!roomChanged)
                    Parent.Editor.ObjectChange(UndoObject, ObjectChangeType.Change);
            };
            RedoInstance = () => new TransformObjectUndoInstance(Parent, UndoObject);
        }
    }

    public class ChangeObjectPropertyUndoInstance : EditorUndoRedoInstance
    {
        private PositionBasedObjectInstance UndoObject;
        private object Base;
        private List<object> Properties;

        public ChangeObjectPropertyUndoInstance(EditorUndoManager parent, PositionBasedObjectInstance obj) : base(parent, obj.Room)
        {
            UndoObject = obj;

            if (UndoObject is MoveableInstance)
            {
                var uo = (MoveableInstance)UndoObject;
                Base = uo.WadObjectId;
                Properties = new List<object> { uo.Ocb, uo.Invisible, uo.ClearBody, uo.CodeBits, uo.Color };
            }
            else if (UndoObject is StaticInstance)
            {
                var uo = (StaticInstance)UndoObject;
                Base = uo.WadObjectId;
                Properties = new List<object> { uo.Ocb, uo.Color };
            }
            else if (UndoObject is ImportedGeometryInstance)
            {
                var uo = (ImportedGeometryInstance)UndoObject;
                Base = uo.Model;
                Properties = new List<object> { uo.Scale, uo.Color };
            }
            else if (UndoObject is SpriteInstance)
            {
                var uo = (SpriteInstance)UndoObject;
                Properties = new List<object> { uo.Sequence, uo.Frame };
            }
            else if (UndoObject is FlybyCameraInstance)
            {
                var uo = (FlybyCameraInstance)UndoObject;
                Properties = new List<object> { uo.Sequence, uo.Number, uo.Timer, uo.Flags, uo.Speed, uo.Fov, uo.Roll, uo.RotationX, uo.RotationY, uo.DofDistance, uo.DofRange, uo.DofStrength, uo.DofMode };
            }
            else if (UndoObject is LightInstance)
            {
                var uo = (LightInstance)UndoObject;
                Properties = new List<object> { uo.Color, uo.Type, uo.Quality, uo.Intensity,
                    uo.InnerRange, uo.OuterRange, uo.InnerAngle, uo.OuterAngle,
                    uo.RotationX, uo.RotationY, uo.Enabled, uo.IsObstructedByRoomGeometry,
                    uo.IsDynamicallyUsed, uo.IsStaticallyUsed, uo.IsUsedForImportedGeometry, uo.CastDynamicShadows };
            }
            else if (UndoObject is SinkInstance)
                Properties = new List<object> { ((SinkInstance)UndoObject).Strength };
            else if (UndoObject is SoundSourceInstance)
                Properties = new List<object> { ((SoundSourceInstance)UndoObject).SoundId };

            Valid = () => UndoObject != null && UndoObject.Room != null && Room.ExistsInLevel;

            UndoAction = () =>
            {
                if (UndoObject is MoveableInstance)
                {
                    var uo = ((MoveableInstance)UndoObject);
                    uo.WadObjectId = (WadMoveableId)Base;
                    uo.Ocb = (short)Properties[0];
                    uo.Invisible = (bool)Properties[1];
                    uo.ClearBody = (bool)Properties[2];
                    uo.CodeBits = (byte)Properties[3];
                    uo.Color = (Vector3)Properties[4];
                }
                else if (UndoObject is StaticInstance)
                {
                    var uo = ((StaticInstance)UndoObject);
                    uo.WadObjectId = (WadStaticId)Base;
                    uo.Ocb = (short)Properties[0];
                    uo.Color = (Vector3)Properties[1];
                }
                else if (UndoObject is ImportedGeometryInstance)
                {
                    var uo = ((ImportedGeometryInstance)UndoObject);
                    uo.Model = (ImportedGeometry)Base;
                    uo.Scale = (float)Properties[0];
                    uo.Color = (Vector3)Properties[1];
                }
                else if (UndoObject is SpriteInstance)
                {
                    var uo = ((SpriteInstance)UndoObject);
                    uo.Sequence = (int)Properties[0];
                    uo.Frame    = (int)Properties[1];
                }
                else if (UndoObject is FlybyCameraInstance)
                {
                    var uo = ((FlybyCameraInstance)UndoObject);
                    uo.Sequence = (ushort)Properties[0];
                    uo.Number = (ushort)Properties[1];
                    uo.Timer = (short)Properties[2];
                    uo.Flags = (ushort)Properties[3];
                    uo.Speed = (float)Properties[4];
                    uo.Fov = (float)Properties[5];
                    uo.Roll = (float)Properties[6];
                    uo.RotationX = (float)Properties[7];
                    uo.RotationY = (float)Properties[8];
                    uo.DofDistance = (float)Properties[9];
                    uo.DofRange = (float)Properties[10];
                    uo.DofStrength = (float)Properties[11];
                    uo.DofMode = (DofMode)Properties[12];
                }
                else if (UndoObject is LightInstance)
                {
                    var uo = (LightInstance)UndoObject;
                    uo.Color = (Vector3)Properties[0];
                    uo.Type = (LightType)Properties[1];
                    uo.Quality = (LightQuality)Properties[2];
                    uo.Intensity = (float)Properties[3];
                    uo.InnerRange = (float)Properties[4];
                    uo.OuterRange = (float)Properties[5];
                    uo.InnerAngle = (float)Properties[6];
                    uo.OuterAngle = (float)Properties[7];
                    uo.RotationX = (float)Properties[8];
                    uo.RotationY = (float)Properties[9];
                    uo.Enabled = (bool)Properties[10];
                    uo.IsObstructedByRoomGeometry = (bool)Properties[11];
                    uo.IsDynamicallyUsed = (bool)Properties[12];
                    uo.IsStaticallyUsed = (bool)Properties[13];
                    uo.IsUsedForImportedGeometry = (bool)Properties[14];
                    uo.CastDynamicShadows = (bool)Properties[15];
                    parent.UpdateRoomLighting(uo.Room);
                }
                else if (UndoObject is SinkInstance)
                    ((SinkInstance)UndoObject).Strength = (short)Properties[0];
                else if (UndoObject is SoundSourceInstance)
                    ((SoundSourceInstance)UndoObject).SoundId = (short)Properties[0];

                parent.Editor.ObjectChange(UndoObject, ObjectChangeType.Change);
            };

            RedoInstance = () => new ChangeObjectPropertyUndoInstance(Parent, UndoObject);
        }
    }

    public class AddRemoveGhostBlockUndoInstance : EditorUndoRedoInstance
    {
        private GhostBlockInstance UndoObject;
        private bool Created;

        public AddRemoveGhostBlockUndoInstance(EditorUndoManager parent, GhostBlockInstance obj, bool created) : base(parent, obj.Room)
        {
            Created = created;
            UndoObject = obj;

            Valid = () => UndoObject != null && ((Created && UndoObject.Room != null) ||
                        (!Created && Room.ExistsInLevel)) && !Room.CoordinateInvalid(UndoObject.SectorPosition);

            UndoAction = () =>
            {
                if (Created)
                    EditorActions.DeleteObjectWithoutUpdate(UndoObject);
                else
                {
                    var backupPos = obj.SectorPosition; // Preserve original position and reassign it after placement
                    EditorActions.PlaceGhostBlockWithoutUpdate(Room, obj.SectorPosition, UndoObject);
                }
            };

            RedoInstance = () =>
            {
                var result = new AddRemoveGhostBlockUndoInstance(Parent, UndoObject, !Created);
                result.Room = Room; // Relink parent room
                return result;
            };
        }

        // Whether the step that pushed the instance created the ghost block, so the undo removes it; otherwise the step removed it.
        internal bool IsCreation => Created;
    }

    public class TransformGhostBlockUndoInstance : EditorUndoRedoInstance
    {
        private GhostBlockInstance UndoObject;
        private SectorSurface Floor;
        private SectorSurface Ceiling;

        public TransformGhostBlockUndoInstance(EditorUndoManager parent, GhostBlockInstance obj) : base(parent, obj.Room)
        {
            UndoObject = obj;
            Floor = obj.Floor;
            Ceiling = obj.Ceiling;

            Valid = () => UndoObject != null && UndoObject.Room != null && Room.ExistsInLevel &&
                          !Room.CoordinateInvalid(UndoObject.SectorPosition);

            UndoAction = () =>
            {
                UndoObject.Floor = Floor;
                UndoObject.Ceiling = Ceiling;
                Parent.Editor.ObjectChange(UndoObject, ObjectChangeType.Change);
            };
            RedoInstance = () => new TransformGhostBlockUndoInstance(Parent, UndoObject);
        }
    }

    public class RoomPropertyUndoInstance : EditorUndoRedoInstance
    {
        private RoomProperties Properties;

        public RoomPropertyUndoInstance(EditorUndoManager parent, Room room) : base(parent, room)
        {
            Properties = room.Properties.Clone();

            Valid = () => Room != null && Room.ExistsInLevel;

            UndoAction = () =>
            {
                bool rebuildLighting = Room.Properties.AmbientLight != Properties.AmbientLight;
                Room.Properties = Properties;
                if (rebuildLighting)
                    parent.Editor.UpdateRoomLighting(Room);
                Parent.Editor.RoomPropertiesChange(Room);
            };
            RedoInstance = () => new RoomPropertyUndoInstance(Parent, Room);
        }
    }

    public class GeometryUndoInstance : EditorUndoRedoInstance
    {
        private RectangleInt2 Area;
        private Sector[,] Sectors;

        public GeometryUndoInstance(EditorUndoManager parent, Room room) : base(parent, room)
        {
            Area.Start = VectorInt2.Zero;
            Area.End = new VectorInt2(room.NumXSectors, room.NumZSectors);

            Sectors = new Sector[Area.Size.X + 1, Area.Size.Y + 1];

            for (int x = Area.X0, i = 0; x < Area.X1; x++, i++)
                for (int z = Area.Y0, j = 0; z < Area.Y1; z++, j++)
                    Sectors[i, j] = Room.Sectors[x, z].Clone();

            Valid = () => (Room != null && Room.ExistsInLevel && Room.SectorSize == Area.Size);

            UndoAction = () =>
            {
                Parent.Editor.RaiseEvent(new Editor.SuspendRenderingEvent());

                for (int x = Area.X0, i = 0; x < Area.X1; x++, i++)
                    for (int z = Area.Y0, j = 0; z < Area.Y1; z++, j++)
                        Room.Sectors[x, z].ReplaceGeometry(Parent.Editor.Level, Sectors[i, j]);

                Room.Rebuild(parent.Editor.ShouldRelight, parent.Editor.Settings.Get(ViewportSettings.HighQualityLightPreview));
                Parent.Editor.RoomGeometryChange(Room);
                Parent.Editor.RoomSectorPropertiesChange(Room);
                var relevantRooms = room.Portals.Select(p => p.AdjoiningRoom).Distinct();
                Parallel.ForEach(relevantRooms, r => r.Rebuild(parent.Editor.ShouldRelight, parent.Editor.Settings.Get(ViewportSettings.HighQualityLightPreview)));


                foreach (Room relevantRoom in relevantRooms)
                    Parent.Editor.RoomGeometryChange(relevantRoom);

                Parent.Editor.RaiseEvent(new Editor.ResumeRenderingEvent());
            };
            RedoInstance = () => new GeometryUndoInstance(Parent, Room);
        }
    }

    public class EditorUndoManager : UndoManager, IDisposable
    {
        public Editor Editor;
        private HashSet<Room> _lightingBatchRooms;
        private readonly List<string> _undoBlocks = [];
        private readonly IDisposable _undoDepthSubscription;

        public EditorUndoManager(Editor editor, int undoDepth) : base(undoDepth)
        {
            Editor = editor;
            Bridge = new LegacyUndoBridge(this, undoDepth);

            UndoStackChanged += (s, e) => Editor.UndoStackChanged();
            MessageSent += (s, e) => Editor.SendMessage(e.Message, TombLib.Utils.PopupType.Warning);

            // The history follows the undo depth of the settings until the editor is disposed.
            _undoDepthSubscription = editor.Settings.Subscribe(GeneralSettings.UndoDepth, Resize);
        }

        /// <summary>
        /// Stops following the undo depth of the settings.
        /// </summary>
        public void Dispose()
            => _undoDepthSubscription.Dispose();

#nullable enable

        /// <summary>
        /// The history that holds the steps (the stacks of the base class are not used): see <see cref="LegacyUndoBridge"/>.
        /// </summary>
        public LegacyUndoBridge Bridge { get; }

        public override void Push(List<UndoRedoInstance> instance) => Bridge.Push(instance);
        public override void Resize(int newSize) => Bridge.Resize(newSize);
        public override void ClearAll() => Bridge.ClearAll();
        public override void UndoClear() => Bridge.ClearUndo();
        public override void RedoClear() => Bridge.ClearRedo();
        public override bool UndoReversible => Bridge.UndoReversible;
        public override bool RedoReversible => Bridge.RedoReversible;

        /// <summary>
        /// Takes note of the command run that is open now, for a change that ends later and may be posted to the UI thread while another command is open: its push joins this run and no other.
        /// </summary>
        public LegacyRunMark CaptureRun() => Bridge.CaptureRun();

        internal void RaiseStackChanged() => RaiseUndoStackChanged();
        internal void RaiseWarning(string message) => RaiseMessageSent(message);

#nullable restore

        internal void BeginLightingBatch()
        {
            _lightingBatchRooms = [];
        }

        internal void EndLightingBatch()
        {
            var rooms = _lightingBatchRooms;
            _lightingBatchRooms = null;

            Editor.UpdateRoomsLighting(rooms);
        }

        internal void UpdateRoomLighting(Room room)
        {
            if (_lightingBatchRooms is not null)
            {
                _lightingBatchRooms.Add(room);
                return;
            }

            Editor.UpdateRoomLighting(room);
        }

        internal void UpdateRoomsLighting(IEnumerable<Room> rooms)
        {
            if (_lightingBatchRooms is not null)
            {
                foreach (var room in rooms)
                {
                    if (room is not null)
                        _lightingBatchRooms.Add(room);
                }

                return;
            }

            Editor.UpdateRoomsLighting(rooms);
        }

        public void PushRoomCreated(Room room) => Push(new AddRoomUndoInstance(this, room));
        public void PushAdjoiningRoomCreated(Room room) => Push(new AddAdjoiningRoomUndoInstance(this, room));
        public void PushRoomsMoved(List<Room> rooms, VectorInt3 delta) { if (delta != VectorInt3.Zero) Push(new MoveRoomsUndoInstance(this, rooms, delta)); }
        public void PushSectorObjectCreated(SectorBasedObjectInstance obj) => Push(new AddSectorBasedObjectUndoInstance(this, obj));
        public void PushSectorObjectCreated(List<SectorBasedObjectInstance> objs) => Push(objs.Select(obj => (new AddSectorBasedObjectUndoInstance(this, obj)) as UndoRedoInstance).ToList());
        public void PushGeometryChanged(Room room) => Push(new GeometryUndoInstance(this, room));
        public void PushGeometryChanged(IEnumerable<Room> rooms) => Push(rooms.Select(room => (new GeometryUndoInstance(this, room)) as UndoRedoInstance).ToList());
        public void PushGhostBlockCreated(GhostBlockInstance obj) => Push(new AddRemoveGhostBlockUndoInstance(this, obj, true));
        public void PushGhostBlockCreated(List<GhostBlockInstance> objs) => Push(objs.Select(obj => (new AddRemoveGhostBlockUndoInstance(this, obj, true)) as UndoRedoInstance).ToList());
        public void PushGhostBlockDeleted(GhostBlockInstance obj) => Push(new AddRemoveGhostBlockUndoInstance(this, obj, false));
        public void PushGhostBlockTransformed(GhostBlockInstance obj) => Push(new TransformGhostBlockUndoInstance(this, obj));

        /// <summary>
        /// Snapshots the properties of a room and pushes them as one undo step. Call it before the properties change.
        /// </summary>
        public void PushRoomPropertiesChanged(Room room) => Push(new RoomPropertyUndoInstance(this, room));

        /// <summary>
        /// Snapshots the properties of several rooms and pushes them as one undo step. Call it before the properties change.
        /// </summary>
        public void PushRoomPropertiesChanged(IEnumerable<Room> rooms)
        {
            var instances = rooms.Select(room => (UndoRedoInstance)new RoomPropertyUndoInstance(this, room)).ToList();

            if (instances.Count > 0)
                Push(instances);
        }

        /// <summary>
        /// Pushes the geometry of one room and the properties of another room as one undo step. Call it before they change.
        /// </summary>
        public void PushGeometryAndRoomPropertiesChanged(Room geometryRoom, Room propertiesRoom)
            => Push([new GeometryUndoInstance(this, geometryRoom), new RoomPropertyUndoInstance(this, propertiesRoom)]);

        /// <summary>
        /// Snapshots the name of a room and pushes it as one undo step. Call it before the name changes.
        /// </summary>
        public void PushRoomNameChanged(Room room) => Push(new RoomNameUndoInstance(this, room));

        /// <summary>
        /// Snapshots the opacity and effect of a portal and pushes them as one undo step. Call it before they change.
        /// </summary>
        public void PushPortalPropertiesChanged(PortalInstance portal) => Push(new PortalPropertyUndoInstance(this, portal));

        /// <summary>
        /// Snapshots the flip group number of a room and its flipped counterpart and pushes them as one undo step.
        /// Call it before the group number changes.
        /// </summary>
        public void PushAlternateGroupChanged(Room room, Room alternateOpposite) => Push(new AlternateGroupUndoInstance(this, room, alternateOpposite));

#nullable enable

        /// <summary>
        /// Pushes one undo step that restores the event sets to a snapshot taken before they changed.
        /// Nothing is pushed if the current state equals the snapshot. Returns whether a step was pushed.
        /// </summary>
        public bool PushEventSetsChanged(EventSetsSnapshot before)
        {
            if (before.IsSameAs(EventSetsSnapshot.Capture(Editor.Level)))
                return false;

            Push(new EventSetsUndoInstance(this, before));
            return true;
        }

        /// <summary>
        /// Pushes one undo step that restores the level settings, and what applying new settings destroyed, to a snapshot taken before
        /// the new settings were applied. The companions are further steps of the same user action, for example the change of an object.
        /// They are pushed even if the settings did not change. Returns whether a settings step was pushed. A change that ends in the background gives the mark that
        /// <see cref="CaptureRun"/> took when it began, so the step does not join another command that is open when the change ends.
        /// </summary>
        public bool PushLevelSettingsChanged(LevelSettingsSnapshot before, IEnumerable<UndoRedoInstance>? companions = null, LegacyRunMark? runMark = null)
        {
            var steps = new List<UndoRedoInstance>();
            bool settingsChanged = !before.IsSameAs(Editor.Level.Settings);

            if (settingsChanged)
            {
                before.RecordApplied(Editor.Level);
                steps.Add(new LevelSettingsUndoInstance(this, before));
            }

            if (companions is not null)
                steps.AddRange(companions);

            if (steps.Count > 0)
                Bridge.Push(steps, runMark);

            return settingsChanged;
        }

        /// <summary>
        /// Blocks undo and redo until the returned token is disposed, for a modeless editor that keeps a copy of the state it edits.
        /// Disposing the token again does nothing. While blocked, undo and redo only tell the user why they do nothing.
        /// </summary>
        public IDisposable BlockUndo(string reason)
        {
            _undoBlocks.Add(reason);
            Editor.UndoStackChanged();

            return new UndoBlock(this, reason);
        }

        /// <inheritdoc/>
        /// <remarks>False while undo is blocked, so the buttons and menu items of undo are disabled.</remarks>
        public override bool UndoPossible => _undoBlocks.Count == 0 && Bridge.CanUndo;

        /// <inheritdoc/>
        /// <remarks>False while undo is blocked, so the buttons and menu items of redo are disabled.</remarks>
        public override bool RedoPossible => _undoBlocks.Count == 0 && Bridge.CanRedo;

        /// <inheritdoc/>
        /// <remarks>While undo is blocked, the bridge only tells the user why nothing happens.</remarks>
        public override void Undo() => Bridge.Undo();

        /// <inheritdoc/>
        /// <remarks>While undo is blocked, the bridge only tells the user why nothing happens.</remarks>
        public override void Redo() => Bridge.Redo();

        /// <summary>
        /// The reason of the newest block, or <see langword="null"/> when undo and redo are not blocked.
        /// </summary>
        internal string? CurrentBlockReason => _undoBlocks.Count == 0 ? null : _undoBlocks[^1];

        private sealed class UndoBlock(EditorUndoManager manager, string reason) : IDisposable
        {
            private bool _disposed;

            public void Dispose()
            {
                if (_disposed)
                    return;

                _disposed = true;
                manager._undoBlocks.Remove(reason);
                manager.Editor.UndoStackChanged();
            }
        }

#nullable restore

        public void PushObjectCreated(PositionBasedObjectInstance obj) => Push(new AddRemoveObjectUndoInstance(this, obj, true));
        public void PushObjectDeleted(PositionBasedObjectInstance obj) => Push(new AddRemoveObjectUndoInstance(this, obj, false));

        public void PushObjectPropertyChanged(PositionBasedObjectInstance obj)
        {
            if (obj is ObjectGroup)
                Push(new EditorUndoRedoBatch(this, ((ObjectGroup)obj).Select(o => new ChangeObjectPropertyUndoInstance(this, o))));
            else
                Push(new ChangeObjectPropertyUndoInstance(this, obj));
        }

        /// <summary>
        /// Snapshots the properties of several objects and pushes them as one undo step. Call it before the properties change.
        /// </summary>
        public void PushObjectPropertiesChanged(IEnumerable<PositionBasedObjectInstance> objs)
        {
            var instances = objs.Select(obj => (UndoRedoInstance)new ChangeObjectPropertyUndoInstance(this, obj)).ToList();

            if (instances.Count > 0)
                Push(instances);
        }

        public void PushObjectTransformed(PositionBasedObjectInstance obj)
        {
            if (obj is ObjectGroup)
                Push(new EditorUndoRedoBatch(this, ((ObjectGroup)obj).Select(o => new TransformObjectUndoInstance(this, o))));
            else
                Push(new TransformObjectUndoInstance(this, obj));
        }
    }
}
