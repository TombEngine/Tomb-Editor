#nullable enable

using CommunityToolkit.Mvvm.Messaging;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using TombEditor.Composition;
using TombEditor.Documents;
using TombEditor.Lighting;
using TombEditor.Modes;
using TombEditor.Notifications;
using TombEditor.Selection;
using TombEditor.Services;
using TombEditor.Sessions;
using TombEditor.Settings;
using TombEditor.Shell;
using TombEditor.Undo;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.SectorStructs;
using TombLib.Utils;
using TombLib.Wad;
using TombLib.Workbench.AgentBridge;
using TombLib.Workbench.Settings;

namespace TombEditor
{
    public abstract class EditorUndoRedoInstance : UndoRedoInstance
    {
        public EditorUndoManager Parent;

        public Room? Room { get; internal set; }
        protected EditorUndoRedoInstance(EditorUndoManager parent, Room? room) { Parent = parent; Room = room; }

        /// <summary>Tells whether the state that the instance recorded differs from the present one, for a caller that pushes a step only after a real change.</summary>
        /// <returns><see langword="true"/> when the undo would change something, or for a kind of instance that cannot tell.</returns>
        internal virtual bool HasChanged() => true;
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

        internal override bool HasChanged() => _instances.Any(instance => instance.HasChanged());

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
            Valid = () => Room != null && Room.ExistsInLevel && Room.AnyObjects.Count() == 0 && !IsPointedAtFromOutside(parent.Level, Room);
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
                         !AddRoomUndoInstance.IsPointedAtFromOutside(parent.Level, Room);

            UndoAction = () =>
            {
                if (ParentRoom is not null && Parent.Selection.Room != ParentRoom)
                    Parent.Selection.SelectRooms([ParentRoom]);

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
                                           Rooms.All(room => !Parent.Level.GetConnectedRooms(room).Except(Rooms).Any()) &&
                                           Rooms.All(room => Sizes.ContainsKey(room) && room.SectorSize == Sizes[room]);
            UndoAction = () => EditorActions.MoveRooms(Delta, Rooms, true);
            RedoInstance = () => new MoveRoomsUndoInstance(Parent, Rooms, Delta);
        }

        internal IReadOnlyList<Room> MovedRooms => Rooms;
    }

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
                _deletion = ObjectDeletionRecord.Capture(parent.Level, [obj], [], Room);

            Valid = () =>
            {
                var result = UndoObject != null && ((Created && UndoObject.Room != null) ||
                (!Created && Room is { ExistsInLevel: true } && _deletion is not null && _deletion.CanRestore(Parent.Level)));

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
                    if (Parent.Selection.Object is ObjectGroup group && group.Contains(UndoObject))
                        Parent.Selection.SelectObject(null);

                    EditorActions.DeleteObjectWithoutUpdate(UndoObject);
                }
                else
                {
                    // Back into the room at its old index, with the triggers that were deleted with it.
                    _deletion?.Restore(Parent.Level, Parent.Changes);
                    Parent.Selection.SelectObject(UndoObject);
                    EditorActions.RebuildLightsForObject(UndoObject);
                    Parent.Changes.ObjectChange(UndoObject, ObjectChangeType.Change);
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
                    oldRoom.RemoveObject(Parent.Level, UndoObject);
                    Parent.Changes.ObjectChange(UndoObject, ObjectChangeType.Remove, oldRoom);

                    Room.AddObject(Parent.Level, UndoObject);
                    Parent.Changes.ObjectChange(UndoObject, ObjectChangeType.Add);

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
                if (Parent.Selection.Object is ObjectGroup)
                {
                    var group = ((ObjectGroup)Parent.Selection.Object);
                    if (group.RootObject == UndoObject)
                        group.SetOrigin(group.RootObject.Position);
                }

                if (!roomChanged)
                    Parent.Changes.ObjectChange(UndoObject, ObjectChangeType.Change);
            };
            RedoInstance = () => new TransformObjectUndoInstance(Parent, UndoObject);
        }

        internal override bool HasChanged()
            => UndoObject.Room != Room || UndoObject.Position != Position ||
               (UndoObject as ISizeable)?.Size != Size || (UndoObject as IScaleable)?.Scale != Scale ||
               (UndoObject as IRotateableY)?.RotationY != RotationY || (UndoObject as IRotateableYX)?.RotationX != RotationX ||
               (UndoObject as IRotateableYXRoll)?.Roll != Roll;
    }

    public class ChangeObjectPropertyUndoInstance : EditorUndoRedoInstance
    {
        private PositionBasedObjectInstance UndoObject;
        private readonly object[] _properties = [];

        public ChangeObjectPropertyUndoInstance(EditorUndoManager parent, PositionBasedObjectInstance obj) : base(parent, obj.Room)
        {
            UndoObject = obj;

            if (UndoObject is MoveableInstance)
            {
                var uo = (MoveableInstance)UndoObject;
                _properties = [uo.Ocb, uo.Invisible, uo.ClearBody, uo.CodeBits, uo.Color, uo.WadObjectId];
            }
            else if (UndoObject is StaticInstance)
            {
                var uo = (StaticInstance)UndoObject;
                _properties = [uo.Ocb, uo.Color, uo.WadObjectId];
            }
            else if (UndoObject is SpriteInstance)
            {
                var uo = (SpriteInstance)UndoObject;
                _properties = [uo.Sequence, uo.Frame];
            }
            else if (UndoObject is FlybyCameraInstance)
            {
                var uo = (FlybyCameraInstance)UndoObject;
                _properties = [uo.Sequence, uo.Number, uo.Timer, uo.Flags, uo.Speed, uo.Fov, uo.Roll, uo.RotationX, uo.RotationY, uo.DofDistance, uo.DofRange, uo.DofStrength, uo.DofMode];
            }
            else if (UndoObject is LightInstance)
            {
                var uo = (LightInstance)UndoObject;
                _properties = [uo.Color, uo.Type, uo.Quality, uo.Intensity,
                    uo.InnerRange, uo.OuterRange, uo.InnerAngle, uo.OuterAngle,
                    uo.RotationX, uo.RotationY, uo.Enabled, uo.IsObstructedByRoomGeometry,
                    uo.IsDynamicallyUsed, uo.IsStaticallyUsed, uo.IsUsedForImportedGeometry, uo.CastDynamicShadows];
            }
            else if (UndoObject is SinkInstance)
                _properties = [((SinkInstance)UndoObject).Strength];
            else if (UndoObject is SoundSourceInstance)
                _properties = [((SoundSourceInstance)UndoObject).SoundId];

            Valid = () => UndoObject != null && UndoObject.Room != null && Room.ExistsInLevel;

            RedoInstance = () => new ChangeObjectPropertyUndoInstance(Parent, UndoObject);

            if (obj is ImportedGeometryInstance geometry)
            {
                ObjectState before = ObjectStateCaptures.ImportedGeometry(geometry)();

                UndoAction = () =>
                {
                    before.Restore();
                    parent.Changes.ObjectChange(geometry, ObjectChangeType.Change);
                };

                return;
            }

            UndoAction = () =>
            {
                if (UndoObject is MoveableInstance)
                {
                    var uo = ((MoveableInstance)UndoObject);
                    uo.WadObjectId = (WadMoveableId)_properties[5];
                    uo.Ocb = (short)_properties[0];
                    uo.Invisible = (bool)_properties[1];
                    uo.ClearBody = (bool)_properties[2];
                    uo.CodeBits = (byte)_properties[3];
                    uo.Color = (Vector3)_properties[4];
                }
                else if (UndoObject is StaticInstance)
                {
                    var uo = ((StaticInstance)UndoObject);
                    uo.WadObjectId = (WadStaticId)_properties[2];
                    uo.Ocb = (short)_properties[0];
                    uo.Color = (Vector3)_properties[1];
                }
                else if (UndoObject is SpriteInstance)
                {
                    var uo = ((SpriteInstance)UndoObject);
                    uo.Sequence = (int)_properties[0];
                    uo.Frame    = (int)_properties[1];
                }
                else if (UndoObject is FlybyCameraInstance)
                {
                    var uo = ((FlybyCameraInstance)UndoObject);
                    uo.Sequence = (ushort)_properties[0];
                    uo.Number = (ushort)_properties[1];
                    uo.Timer = (short)_properties[2];
                    uo.Flags = (ushort)_properties[3];
                    uo.Speed = (float)_properties[4];
                    uo.Fov = (float)_properties[5];
                    uo.Roll = (float)_properties[6];
                    uo.RotationX = (float)_properties[7];
                    uo.RotationY = (float)_properties[8];
                    uo.DofDistance = (float)_properties[9];
                    uo.DofRange = (float)_properties[10];
                    uo.DofStrength = (float)_properties[11];
                    uo.DofMode = (DofMode)_properties[12];
                }
                else if (UndoObject is LightInstance)
                {
                    var uo = (LightInstance)UndoObject;
                    uo.Color = (Vector3)_properties[0];
                    uo.Type = (LightType)_properties[1];
                    uo.Quality = (LightQuality)_properties[2];
                    uo.Intensity = (float)_properties[3];
                    uo.InnerRange = (float)_properties[4];
                    uo.OuterRange = (float)_properties[5];
                    uo.InnerAngle = (float)_properties[6];
                    uo.OuterAngle = (float)_properties[7];
                    uo.RotationX = (float)_properties[8];
                    uo.RotationY = (float)_properties[9];
                    uo.Enabled = (bool)_properties[10];
                    uo.IsObstructedByRoomGeometry = (bool)_properties[11];
                    uo.IsDynamicallyUsed = (bool)_properties[12];
                    uo.IsStaticallyUsed = (bool)_properties[13];
                    uo.IsUsedForImportedGeometry = (bool)_properties[14];
                    uo.CastDynamicShadows = (bool)_properties[15];
                    parent.UpdateRoomLighting(uo.Room);
                }
                else if (UndoObject is SinkInstance)
                    ((SinkInstance)UndoObject).Strength = (short)_properties[0];
                else if (UndoObject is SoundSourceInstance)
                    ((SoundSourceInstance)UndoObject).SoundId = (short)_properties[0];

                parent.Changes.ObjectChange(UndoObject, ObjectChangeType.Change);
            };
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
                Parent.Changes.ObjectChange(UndoObject, ObjectChangeType.Change);
            };
            RedoInstance = () => new TransformGhostBlockUndoInstance(Parent, UndoObject);
        }

        internal override bool HasChanged() => !UndoObject.Floor.Equals(Floor) || !UndoObject.Ceiling.Equals(Ceiling);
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
                    parent.Lighting.UpdateRoom(Room);
                Parent.Changes.RoomPropertiesChange(Room);
            };
            RedoInstance = () => new RoomPropertyUndoInstance(Parent, Room);
        }
    }

    public class GeometryUndoInstance : EditorUndoRedoInstance
    {
        private RectangleInt2 Area;
        private Sector[,] Sectors;

        // The offsets of the ghost blocks of the room: turning a sector turns them with it.
        private readonly List<(GhostBlockInstance GhostBlock, SectorSurface Floor, SectorSurface Ceiling)> _ghostBlocks;

        public GeometryUndoInstance(EditorUndoManager parent, Room room) : base(parent, room)
        {
            Area.Start = VectorInt2.Zero;
            Area.End = new VectorInt2(room.NumXSectors, room.NumZSectors);

            Sectors = new Sector[Area.Size.X + 1, Area.Size.Y + 1];

            for (int x = Area.X0, i = 0; x < Area.X1; x++, i++)
                for (int z = Area.Y0, j = 0; z < Area.Y1; z++, j++)
                    Sectors[i, j] = Room.Sectors[x, z].Clone();

            _ghostBlocks = [.. room.GhostBlocks.Select(ghostBlock => (ghostBlock, ghostBlock.Floor, ghostBlock.Ceiling))];

            Valid = () => (Room != null && Room.ExistsInLevel && Room.SectorSize == Area.Size);

            UndoAction = () =>
            {
                Parent.SuspendRendering();

                try
                {
                    TakeBack();
                    Room.Rebuild(parent.ShouldRelight, parent.Settings.Get(ViewportSettings.HighQualityLightPreview));
                    Parent.Changes.RoomGeometryChange(Room);
                    Parent.Changes.RoomSectorPropertiesChange(Room);

                    var relevantRooms = room.Portals.Select(p => p.AdjoiningRoom).Distinct();
                    Parallel.ForEach(relevantRooms, r => r.Rebuild(parent.ShouldRelight, parent.Settings.Get(ViewportSettings.HighQualityLightPreview)));

                    foreach (Room relevantRoom in relevantRooms)
                        Parent.Changes.RoomGeometryChange(relevantRoom);
                }
                finally
                {
                    Parent.ResumeRendering();
                }
            };
            RedoInstance = () => new GeometryUndoInstance(Parent, Room);
        }

        // Puts the sectors and the ghost blocks back as they were, without a rebuild of the room.
        internal void TakeBack()
        {
            for (int x = Area.X0, i = 0; x < Area.X1; x++, i++)
            {
                for (int z = Area.Y0, j = 0; z < Area.Y1; z++, j++)
                    Room.Sectors[x, z].ReplaceGeometry(Parent.Level, Sectors[i, j]);
            }

            RestoreGhostBlocks();
        }

        internal override bool HasChanged()
        {
            if (!Valid())
                return true;

            for (int x = Area.X0, i = 0; x < Area.X1; x++, i++)
            {
                for (int z = Area.Y0, j = 0; z < Area.Y1; z++, j++)
                {
                    if (!Room.Sectors[x, z].HasSameGeometry(Sectors[i, j]))
                        return true;
                }
            }

            return _ghostBlocks.Any(before => before.GhostBlock.Room == Room && !(before.GhostBlock.Floor.Equals(before.Floor) && before.GhostBlock.Ceiling.Equals(before.Ceiling)));
        }

        private void RestoreGhostBlocks()
        {
            foreach ((GhostBlockInstance ghostBlock, SectorSurface floor, SectorSurface ceiling) in _ghostBlocks)
            {
                if (ghostBlock.Room != Room || (ghostBlock.Floor.Equals(floor) && ghostBlock.Ceiling.Equals(ceiling)))
                    continue;

                ghostBlock.Floor = floor;
                ghostBlock.Ceiling = ceiling;
                Parent.Changes.ObjectChange(ghostBlock, ObjectChangeType.Change);
            }
        }
    }

    /// <summary>
    /// The undo history of one level: the steps that the commands, the gestures and the dialogs push, kept in a history of the Toolkit (<see cref="LegacyUndoBridge"/>), and the
    /// undo and redo that play them. One manager belongs to one level session, so the history ends with its level.
    /// </summary>
    /// <remarks>
    /// The steps restore through the services of the session and the program: the level document (<see cref="Document"/>), the selection (<see cref="Selection"/>), the mode
    /// (<see cref="ShouldRelight"/>), the lighting of the rooms (<see cref="Lighting"/>), the settings, the notifications and the requests to the main window, and the change
    /// notices of the editor (<see cref="Changes"/>), which announce what changed. Every change of the history is announced with
    /// <see cref="UndoStackChangedMessage"/>; once the session ended, the manager records and announces nothing.
    /// </remarks>
    public class EditorUndoManager : UndoManager, IDisposable
    {
        private readonly LevelSession _session;
        private readonly IModeService _modes;
        private readonly IShellCommands _shell;
        private readonly IMessenger _messenger;
        private readonly UndoBlocks _blocks = new();
        private readonly IDisposable _undoDepthSubscription;
        private HashSet<Room>? _lightingBatchRooms;

        // The resource changes that run in the background and have not pushed their undo step yet. Another resource change would push
        // its step first and the late step of the background change would land on top of it, against the order of the actions.
        private int _pendingBackgroundResourceChanges;

        private bool _isDisposed;

        /// <summary>
        /// Initializes a new instance of the <see cref="EditorUndoManager"/> class: an empty history of the level of a session, as deep as the settings say.
        /// </summary>
        /// <param name="session">The level session, whose level the steps belong to.</param>
        /// <param name="document">The level document of the session, which applies the level settings that a step restores.</param>
        /// <param name="changes">Holds the change notices of the editor for the session, which announce what a step restored.</param>
        /// <param name="lighting">The lighting of the rooms of the session, which lights the rooms whose lights a step restored.</param>
        /// <param name="selection">The selection of the session, which some steps restore.</param>
        /// <param name="modes">The mode of the editor, which tells whether a restored room is lit at once.</param>
        /// <param name="shell">The requests to the main window, which stops drawing the 3D view while a step rebuilds rooms.</param>
        /// <param name="settings">The settings, which give the depth of the history and the quality of the light preview.</param>
        /// <param name="notifications">The notifications, which tell the user why a step did not play.</param>
        /// <param name="messenger">The messenger of the editor, on which every change of the history is announced.</param>
        /// <param name="texts">The words of the history in the language of the user.</param>
        public EditorUndoManager(
            LevelSession session,
            ILevelDocument document,
            EditorChangesSlot changes,
            ILevelLighting lighting,
            ISelectionService selection,
            IModeService modes,
            IShellCommands shell,
            ISettings settings,
            INotificationService notifications,
            IMessenger messenger,
            LegacyUndoTexts texts)
            : base(settings.Get(GeneralSettings.UndoDepth))
        {
            _session = session;
            _modes = modes;
            _shell = shell;
            _messenger = messenger;
            Document = document;
            Changes = changes.Changes;
            Lighting = lighting;
            Selection = selection;
            Settings = settings;
            Notifications = notifications;
            Bridge = new LegacyUndoBridge(this, settings.Get(GeneralSettings.UndoDepth), texts);

            UndoStackChanged += (_, _) => AnnounceStack();
            MessageSent += (_, e) => ShowWarning(e.Message);
            _blocks.Changed += (_, _) => AnnounceStack();

            // The history follows the undo depth of the settings until its session ends.
            _undoDepthSubscription = settings.Subscribe(GeneralSettings.UndoDepth, Resize);
        }

        /// <summary>Gets the level whose steps the history holds.</summary>
        public Level Level => _session.Level;

        /// <summary>Gets the level document, which applies the level settings that the steps restore.</summary>
        public ILevelDocument Document { get; }

        /// <summary>Gets the change notices of the editor, which the steps announce what they restored through.</summary>
        public IEditorChanges Changes { get; }

        /// <summary>Gets the lighting of the rooms of the level, which lights the rooms whose lights the steps restored.</summary>
        public ILevelLighting Lighting { get; }

        /// <summary>Gets the selection of the level, which the steps restore through.</summary>
        public ISelectionService Selection { get; }

        /// <summary>Gets the settings of the program.</summary>
        public ISettings Settings { get; }

        /// <summary>Gets the notifications, which tell the user what a step could not do.</summary>
        public INotificationService Notifications { get; }

        /// <summary>Gets a value that tells whether a restored room is lit at once (the lighting mode).</summary>
        public bool ShouldRelight => _modes.ShouldRelight();

        /// <summary>
        /// The history that holds the steps (the stacks of the base class are not used): see <see cref="LegacyUndoBridge"/>.
        /// </summary>
        public LegacyUndoBridge Bridge { get; }

        /// <summary>
        /// Ends the history with its session: what an open command run collected and every step are dropped, the depth of the settings is no longer followed, and nothing is
        /// recorded or announced any more.
        /// </summary>
        public void Dispose()
        {
            if (_isDisposed)
                return;

            _isDisposed = true;
            _undoDepthSubscription.Dispose();
            Bridge.ClearAll();
        }

        /// <inheritdoc/>
        /// <remarks>A step that is pushed after the session ended belongs to a level that is gone, and is dropped.</remarks>
        public override void Push(List<UndoRedoInstance> instance)
        {
            if (!_isDisposed)
                Bridge.Push(instance);
        }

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

        /// <summary>
        /// Opens a step named after a window that no command opened: every push until the returned scope is disposed joins one step with that name. Inside a command run the
        /// pushes join the run and its name, as every push does.
        /// </summary>
        /// <param name="title">The name of the step, such as the title of the window; <see langword="null"/> or empty names it "Edit".</param>
        /// <returns>The scope, which records the step when it is disposed; or <see langword="null"/> when the pushes join an open run, or while a step plays.</returns>
        public IDisposable? BeginNamedStep(string? title)
            => Bridge.BeginRun(title ?? string.Empty, AgentRunOrigin.UndoAuthor);

        /// <summary>Opens a step for the placement of an object whose creation can change more of the level, such as the settings that a paste brings along. It has the name of every step of objects.</summary>
        /// <returns>The scope, as <see cref="BeginNamedStep"/> gives it.</returns>
        internal IDisposable? BeginObjectStep()
            => BeginNamedStep(Bridge.Texts.Get("StepObjects"));

        internal void RaiseStackChanged() => RaiseUndoStackChanged();
        internal void RaiseWarning(string message) => RaiseMessageSent(message);

        /// <summary>Tells the user why the history did not play or ended; an empty text removes the message that is shown.</summary>
        /// <param name="message">The reason.</param>
        internal void ShowWarning(string message)
        {
            if (_isDisposed)
                return;

            Notifications.NotifyOrClear(message, PopupType.Warning);
        }

        /// <summary>Describes what the history allows now, as <see cref="UndoStackChangedMessage"/> announces it.</summary>
        internal UndoStackChangedMessage CreateStackMessage()
            => new(UndoPossible, RedoPossible, UndoReversible, RedoReversible);

        // One message for every change of the history, also when the values stay the same: the legacy manager raised its event at each push.
        private void AnnounceStack()
        {
            if (!_isDisposed)
                _messenger.Send(CreateStackMessage());
        }

        /// <summary>Raises the legacy event, then stops drawing the 3D view while a step rebuilds the geometry of rooms, until <see cref="ResumeRendering"/>.</summary>
        internal void SuspendRendering()
            => _shell.SuspendRendering(Changes);

        /// <summary>Raises the legacy event, then draws the 3D view again after <see cref="SuspendRendering"/>.</summary>
        internal void ResumeRendering()
            => _shell.ResumeRendering(Changes);

        internal void BeginLightingBatch()
        {
            _lightingBatchRooms = [];
        }

        internal void EndLightingBatch()
        {
            var rooms = _lightingBatchRooms ?? [];
            _lightingBatchRooms = null;

            Lighting.UpdateRooms(rooms);
        }

        internal void UpdateRoomLighting(Room room)
        {
            if (_lightingBatchRooms is not null)
            {
                _lightingBatchRooms.Add(room);
                return;
            }

            Lighting.UpdateRoom(room);
        }

        internal void UpdateRoomsLighting(IEnumerable<Room?> rooms)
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

            Lighting.UpdateRooms(rooms.OfType<Room>());
        }

        public void PushRoomCreated(Room room) => Push(new AddRoomUndoInstance(this, room));
        public void PushAdjoiningRoomCreated(Room room) => Push(new AddAdjoiningRoomUndoInstance(this, room));
        public void PushRoomsMoved(List<Room> rooms, VectorInt3 delta) { if (delta != VectorInt3.Zero) Push(new MoveRoomsUndoInstance(this, rooms, delta)); }
        public void PushSectorObjectCreated(SectorBasedObjectInstance obj) => Push(new AddSectorBasedObjectUndoInstance(this, obj));
        public void PushSectorObjectCreated(List<SectorBasedObjectInstance> objs) => Push(objs.Select(obj => (new AddSectorBasedObjectUndoInstance(this, obj)) as UndoRedoInstance).ToList());

        /// <summary>
        /// Edits the sectors of rooms as one geometry step that holds the rooms that really changed. An edit that changes nothing leaves no step.
        /// </summary>
        /// <param name="rooms">The rooms that the edit can change.</param>
        /// <param name="edit">The edit. What it changed before an exception is recorded as well.</param>
        /// <param name="check">Looks at the result, when there is something to check. When it throws, the rooms are as before the edit and no step is left.</param>
        /// <returns><see langword="true"/> when a room changed.</returns>
        internal bool RecordGeometry(IEnumerable<Room> rooms, Action edit, Action? check = null)
        {
            List<GeometryUndoInstance> before = [.. rooms.Select(room => new GeometryUndoInstance(this, room))];
            List<UndoRedoInstance> changed = [];

            try
            {
                edit();

                try
                {
                    check?.Invoke();
                }
                catch
                {
                    before.ForEach(static instance => instance.TakeBack());
                    throw;
                }
            }
            finally
            {
                changed.AddRange(before.Where(instance => instance.HasChanged()));

                if (changed.Count > 0)
                    Push(changed);
            }

            return changed.Count > 0;
        }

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
        /// Snapshots the opacity, the effect and the reflections of the mirror of a portal and pushes them as one undo step. Call it before they change.
        /// </summary>
        public void PushPortalPropertiesChanged(PortalInstance portal) => Push(new PortalPropertyUndoInstance(this, portal));

        /// <summary>
        /// Snapshots the flip group number of a room and its flipped counterpart and pushes them as one undo step.
        /// Call it before the group number changes.
        /// </summary>
        public void PushAlternateGroupChanged(Room room, Room alternateOpposite) => Push(new AlternateGroupUndoInstance(this, room, alternateOpposite));

        /// <summary>
        /// Pushes one undo step that restores the event sets to a snapshot taken before they changed.
        /// Nothing is pushed if the current state equals the snapshot. Returns whether a step was pushed.
        /// </summary>
        public bool PushEventSetsChanged(EventSetsSnapshot before)
        {
            if (before.IsSameAs(EventSetsSnapshot.Capture(Level)))
                return false;

            Push(new EventSetsUndoInstance(this, before));
            return true;
        }

        /// <summary>
        /// Pushes one undo step that restores the level settings, and what applying new settings destroyed, to a snapshot taken before
        /// the new settings were applied. The companions are further steps of the same user action, for example the change of an object.
        /// They are pushed even if the settings did not change, and nothing is pushed once the session ended. Returns whether a settings step was pushed. A change that ends in the background gives the mark that
        /// <see cref="CaptureRun"/> took when it began, so the step does not join another command that is open when the change ends.
        /// </summary>
        public bool PushLevelSettingsChanged(LevelSettingsSnapshot before, IEnumerable<UndoRedoInstance>? companions = null, LegacyRunMark? runMark = null)
        {
            if (_isDisposed)
                return false;

            var steps = new List<UndoRedoInstance>();
            bool settingsChanged = !before.IsSameAs(Level.Settings);

            if (settingsChanged)
            {
                before.RecordApplied(Level);
                steps.Add(new LevelSettingsUndoInstance(this, before));
            }

            if (companions is not null)
                steps.AddRange(companions);

            if (steps.Count > 0)
                Bridge.Push(steps, runMark);

            return settingsChanged;
        }

        /// <summary>
        /// Applies new level settings like <see cref="ILevelDocument.UpdateLevelSettings"/> and makes the change undoable. Use it for changes that the
        /// user makes, not for pasting. Nothing is pushed for the settings if they did not change.
        /// </summary>
        /// <param name="newSettings">The settings to apply.</param>
        /// <param name="companions">Further undo steps of the same user action, which are pushed together with the settings step.</param>
        public void UpdateLevelSettingsWithUndo(LevelSettings newSettings, params UndoRedoInstance[] companions)
        {
            var before = LevelSettingsSnapshot.Capture(Level, newSettings);

            Document.UpdateLevelSettings(newSettings);
            PushLevelSettingsChanged(before, companions);
        }

        /// <summary>
        /// Returns whether a change of the level resources may start. While one runs in the background it may not: the user gets a
        /// message and the caller must not run its action.
        /// </summary>
        public bool EnsureNoResourceChangePending()
        {
            if (_pendingBackgroundResourceChanges == 0)
                return true;

            Notifications.Notify("A resource is still being reloaded; try again when it finishes.", PopupType.Info);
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
            var replacement = Level.Settings.Clone();

            announceChange?.Invoke(replacement);

            var undoBlock = blockUndoReason is null ? null : BlockUndo(blockUndoReason);

            if (undoBlock is not null)
                _pendingBackgroundResourceChanges++;

            return new ResourceChangeScope(this, LevelSettingsSnapshot.Capture(Level, replacement), undoBlock);
        }

        /// <summary>
        /// Blocks undo and redo until the returned token is disposed, for a modeless editor that keeps a copy of the state it edits.
        /// Disposing the token again does nothing. While blocked, undo and redo only tell the user why they do nothing.
        /// </summary>
        public IDisposable BlockUndo(string reason)
            => _blocks.Block(reason);

        /// <inheritdoc/>
        /// <remarks>False while undo is blocked, so the buttons and menu items of undo are disabled.</remarks>
        public override bool UndoPossible => !_blocks.IsBlocked && Bridge.CanUndo;

        /// <inheritdoc/>
        /// <remarks>False while undo is blocked, so the buttons and menu items of redo are disabled.</remarks>
        public override bool RedoPossible => !_blocks.IsBlocked && Bridge.CanRedo;

        /// <inheritdoc/>
        /// <remarks>While undo is blocked, the bridge only tells the user why nothing happens.</remarks>
        public override void Undo() => Bridge.Undo();

        /// <inheritdoc/>
        /// <remarks>While undo is blocked, the bridge only tells the user why nothing happens.</remarks>
        public override void Redo() => Bridge.Redo();

        /// <summary>
        /// The reason of the newest block, or <see langword="null"/> when undo and redo are not blocked.
        /// </summary>
        internal string? CurrentBlockReason => _blocks.CurrentReason;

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

        public void PushObjectTransformed(PositionBasedObjectInstance obj) => Push(CreateObjectTransformed(obj));

        /// <summary>
        /// Snapshots the place of an object, or of each object of a group, for a caller that pushes the step once the object really moved. Call it before the object moves.
        /// </summary>
        internal EditorUndoRedoInstance CreateObjectTransformed(PositionBasedObjectInstance obj)
        {
            return obj is ObjectGroup group
                ? new EditorUndoRedoBatch(this, group.Select(o => new TransformObjectUndoInstance(this, o)))
                : new TransformObjectUndoInstance(this, obj);
        }
    }
}
