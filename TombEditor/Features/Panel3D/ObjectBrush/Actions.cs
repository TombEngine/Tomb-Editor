#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using TombEditor.Modes;
using TombEditor.Notifications;
using TombEditor.Objects;
using TombEditor.Picks;
using TombEditor.Selection;
using TombEditor.Settings;
using TombLib;
using TombLib.LevelData;
using TombLib.Utils;
using TombLib.Wad;
using TombLib.Workbench.Settings;

namespace TombEditor.Features.Panel3D.ObjectBrush
{
    /// <summary>The stroke of the object brush in the open level, from the press of the button to its release, which is one undo step.</summary>
    /// <param name="helpers">What the brush does at one point.</param>
    /// <param name="selection">The selection of the user.</param>
    /// <param name="modes">The mode, the tool and the action of the editor.</param>
    /// <param name="picks">What the user picked: the items that the brush places.</param>
    /// <param name="settings">The settings of the editor.</param>
    /// <param name="notifications">Shows messages to the user.</param>
    /// <param name="history">The undo history of the level.</param>
    internal sealed class Actions(
        Helpers helpers,
        ISelectionService selection,
        IModeService modes,
        IPickService picks,
        ISettings settings,
        INotificationService notifications,
        EditorUndoManager history)
    {
        private int _pencilItemIndex;

        private static Vector3 AlignWorldPosToGrid(Vector3 pos)
        {
            float half = Level.SectorSizeUnit * 0.5f;
            return new Vector3(
                (float)Math.Floor(pos.X / Level.SectorSizeUnit) * Level.SectorSizeUnit + half,
                pos.Y,
                (float)Math.Floor(pos.Z / Level.SectorSizeUnit) * Level.SectorSizeUnit + half);
        }

        // Stroke-session state: lives from BeginBrushStroke to EndBrushStroke.
        private readonly List<UndoRedoInstance> _strokeUndoList = new List<UndoRedoInstance>();
        private readonly List<PositionBasedObjectInstance> _strokePlacedObjects = new List<PositionBasedObjectInstance>();
        private readonly HashSet<ObjectInstance> _strokeProcessedObjects = new HashSet<ObjectInstance>();
        private int _strokeRemovedTriggers;
        private int _strokeErasedObjects;
        private ObjectDeletionGroup _strokeDeletions = new();

        // Direction angle for FollowMouseDirection mode. Set by Panel3D before each stroke call.
        internal float? MouseDirectionAngle
        {
            get => helpers.MouseDirectionAngle;
            set => helpers.MouseDirectionAngle = value;
        }

        private void ExecuteBrushAction(Room room, float localX, float localZ)
        {
            if (picks.ChosenItems.Count == 0)
                return;

            var sectorConstraint = selection.Sectors.Valid && !selection.Sectors.Empty ? (SectorRegion?)selection.Sectors.Region : null;

            switch (modes.Tool.Tool)
            {
                case EditorToolType.Brush:
                    var placed = helpers.PlaceObjectsWithBrush(room, localX, localZ, sectorConstraint);
                    _strokeUndoList.AddRange(placed.Select(o => new AddRemoveObjectUndoInstance(history, o, true)));
                    _strokePlacedObjects.AddRange(placed);
                    break;

                case EditorToolType.Eraser:
                    EraseWithBrush(room, localX, localZ, sectorConstraint);
                    break;

                case EditorToolType.ObjectSelection:
                    helpers.SelectObjectsWithBrush(room, localX, localZ, sectorConstraint, _strokeProcessedObjects);
                    break;

                case EditorToolType.ObjectDeselection:
                    helpers.SelectObjectsWithBrush(room, localX, localZ, sectorConstraint, _strokeProcessedObjects, deselect: true);
                    break;

                case EditorToolType.Pencil:
                case EditorToolType.Line:
                    var pencilPlaced = helpers.PlaceObjectWithPencil(room, localX, localZ, ref _pencilItemIndex,
                        sectorConstraint, skipOverlapCheck: modes.Tool.Tool == EditorToolType.Line);
                    _strokeUndoList.AddRange(pencilPlaced.Select(o => new AddRemoveObjectUndoInstance(history, o, true)));
                    _strokePlacedObjects.AddRange(pencilPlaced);
                    break;
            }
        }

        // One undo entry per step of the stroke, recorded before the objects are removed: the objects come back at their indexes with the
        // triggers that pointed at them. The entries are undone in reverse order, because the indexes of a step hold only after the steps
        // that followed it are undone, so each step goes to the front of the list.
        private void EraseWithBrush(Room room, float localX, float localZ, SectorRegion? sectorConstraint)
        {
            var objects = helpers.CollectObjectsToErase(room, localX, localZ, sectorConstraint);

            if (objects.Count == 0)
                return;

            // The ticks of a stroke are one undo step, and its entries check themselves before any of them restores: a trigger that holds an object
            // of an earlier tick and one of a later tick must not make the earlier entry refuse, so the entries form a group.
            if (ObjectsDeletionUndoInstance.Capture(history, objects, _strokeDeletions) is not { } erasure)
                return;

            _strokeUndoList.Insert(0, erasure);
            erasure.Delete();
            _strokeRemovedTriggers += erasure.PointingTriggerCount;
            _strokeErasedObjects += erasure.ObjectCount;
        }

        /// <summary>Gets the distance between the objects of the line tool.</summary>
        /// <returns>The distance, in world units.</returns>
        public float ComputeLineSpacing()
            => helpers.ComputeLineSpacing();

        public Vector3 BeginBrushStroke(Room room, Vector3 cursorWorldPos)
        {
            _pencilItemIndex = 0;
            _strokeUndoList.Clear();
            _strokePlacedObjects.Clear();
            _strokeProcessedObjects.Clear();
            _strokeRemovedTriggers = 0;
            _strokeErasedObjects = 0;
            _strokeDeletions = new ObjectDeletionGroup();

            if (settings.Get(UiStateSettings.ObjectBrushAlignToGrid) && (modes.Tool.Tool == EditorToolType.Pencil || modes.Tool.Tool == EditorToolType.Line))
                cursorWorldPos = AlignWorldPosToGrid(cursorWorldPos);

            float localX = cursorWorldPos.X - room.WorldPos.X;
            float localZ = cursorWorldPos.Z - room.WorldPos.Z;

            if (modes.Tool.Tool is EditorToolType.Brush or EditorToolType.Pencil or EditorToolType.Line)
                TellThatMoveablesAreLeftOut(room);

            ExecuteBrushAction(room, localX, localZ);
            return cursorWorldPos;
        }

        // Returns true if a paint action was performed (moved far enough from last position).

        public bool ContinueBrushStroke(Room room, Vector3 cursorWorldPos,
            Vector3? lastWorldPosition, float quantizationDistance)
        {
            if (settings.Get(UiStateSettings.ObjectBrushAlignToGrid) && modes.Tool.Tool == EditorToolType.Pencil)
                cursorWorldPos = AlignWorldPosToGrid(cursorWorldPos);

            if (lastWorldPosition.HasValue)
            {
                float dx = cursorWorldPos.X - lastWorldPosition.Value.X;
                float dz = cursorWorldPos.Z - lastWorldPosition.Value.Z;

                if (dx * dx + dz * dz < quantizationDistance * quantizationDistance)
                    return false;
            }

            if (picks.ChosenItems.Count == 0)
                return false;

            float localX = cursorWorldPos.X - room.WorldPos.X;
            float localZ = cursorWorldPos.Z - room.WorldPos.Z;

            ExecuteBrushAction(room, localX, localZ);
            return true;
        }

        public void ExecuteFill(Room selectedRoom)
        {
            if (picks.ChosenItems.Count == 0)
                return;

            SectorRegion sectorConstraint = selection.Sectors.Valid && !selection.Sectors.Empty
                ? selection.Sectors.Region
                : new RectangleInt2(1, 1, selectedRoom.NumXSectors - 2, selectedRoom.NumZSectors - 2);

            TellThatMoveablesAreLeftOut(selectedRoom);

            var placed = helpers.FillAreaWithObjects(selectedRoom, picks.ChosenItems, sectorConstraint);
            if (placed.Count == 0)
                return;

            NewObjectIds.Give(history.Level, placed);
            history.Push(placed.Select(o => (UndoRedoInstance)new AddRemoveObjectUndoInstance(history, o, true)).ToList());
        }

        private void TellThatMoveablesAreLeftOut(Room room)
        {
            if (room.IsAlternate && picks.ChosenItems.Any(static item => item is WadMoveable))
                notifications.NotifyOrClear(FlipRoomObjects.Refusal, PopupType.Info);
        }

        public void EndBrushStroke()
        {
            NewObjectIds.Give(history.Level, _strokePlacedObjects);

            if (_strokeUndoList.Count > 0)
                history.Push(_strokeUndoList.ToList());

            _strokeUndoList.Clear();
            _strokePlacedObjects.Clear();

            // The eraser does not ask: the user is told once for the whole stroke how many triggers went with the objects.
            DeletionNotice.Report(notifications, _strokeRemovedTriggers, inOtherRooms: false, deleted: _strokeErasedObjects);
            _strokeRemovedTriggers = 0;
            _strokeErasedObjects = 0;
            _strokeDeletions = new ObjectDeletionGroup(); // The records keep their group; the field must not keep the last stroke (and its level) alive.
        }
    }
}
