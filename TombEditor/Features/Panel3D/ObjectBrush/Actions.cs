#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using TombEditor.Objects;
using TombEditor.Settings;
using TombLib;
using TombLib.LevelData;
using TombLib.Utils;
using TombLib.Wad;

namespace TombEditor.Features.Panel3D.ObjectBrush
{
    public static class Actions
    {
        private static int _pencilItemIndex;

        private static Vector3 AlignWorldPosToGrid(Vector3 pos)
        {
            float half = Level.SectorSizeUnit * 0.5f;
            return new Vector3(
                (float)Math.Floor(pos.X / Level.SectorSizeUnit) * Level.SectorSizeUnit + half,
                pos.Y,
                (float)Math.Floor(pos.Z / Level.SectorSizeUnit) * Level.SectorSizeUnit + half);
        }

        // Stroke-session state: lives from BeginBrushStroke to EndBrushStroke.
        private static readonly List<UndoRedoInstance> _strokeUndoList = new List<UndoRedoInstance>();
        private static readonly List<PositionBasedObjectInstance> _strokePlacedObjects = new List<PositionBasedObjectInstance>();
        private static readonly HashSet<ObjectInstance> _strokeProcessedObjects = new HashSet<ObjectInstance>();
        private static int s_strokeRemovedTriggers;
        private static int s_strokeErasedObjects;
        private static ObjectDeletionGroup s_strokeDeletions = new();

        // Direction angle for FollowMouseDirection mode. Set by Panel3D before each stroke call.
        internal static float? MouseDirectionAngle;

        private static void ExecuteBrushAction(Editor editor, Room room, float localX, float localZ)
        {
            if (editor.ChosenItems.Count == 0)
                return;

            var sectorConstraint = editor.SelectedSectors.Valid && !editor.SelectedSectors.Empty ? (SectorRegion?)editor.SelectedSectors.Region : null;

            switch (editor.Tool.Tool)
            {
                case EditorToolType.Brush:
                    var placed = Helpers.PlaceObjectsWithBrush(editor, room, localX, localZ, sectorConstraint);
                    _strokeUndoList.AddRange(placed.Select(o => new AddRemoveObjectUndoInstance(editor.UndoManager, o, true)));
                    _strokePlacedObjects.AddRange(placed);
                    break;

                case EditorToolType.Eraser:
                    EraseWithBrush(editor, room, localX, localZ, sectorConstraint);
                    break;

                case EditorToolType.ObjectSelection:
                    Helpers.SelectObjectsWithBrush(editor, room, localX, localZ, sectorConstraint, _strokeProcessedObjects);
                    break;

                case EditorToolType.ObjectDeselection:
                    Helpers.SelectObjectsWithBrush(editor, room, localX, localZ, sectorConstraint, _strokeProcessedObjects, deselect: true);
                    break;

                case EditorToolType.Pencil:
                case EditorToolType.Line:
                    var pencilPlaced = Helpers.PlaceObjectWithPencil(editor, room, localX, localZ, ref _pencilItemIndex,
                        sectorConstraint, skipOverlapCheck: editor.Tool.Tool == EditorToolType.Line);
                    _strokeUndoList.AddRange(pencilPlaced.Select(o => new AddRemoveObjectUndoInstance(editor.UndoManager, o, true)));
                    _strokePlacedObjects.AddRange(pencilPlaced);
                    break;
            }
        }

        // One undo entry per step of the stroke, recorded before the objects are removed: the objects come back at their indexes with the
        // triggers that pointed at them. The entries are undone in reverse order, because the indexes of a step hold only after the steps
        // that followed it are undone, so each step goes to the front of the list.
        private static void EraseWithBrush(Editor editor, Room room, float localX, float localZ, SectorRegion? sectorConstraint)
        {
            var objects = Helpers.CollectObjectsToErase(editor, room, localX, localZ, sectorConstraint);

            if (objects.Count == 0)
                return;

            // The ticks of a stroke are one undo step, and its entries check themselves before any of them restores: a trigger that holds an object
            // of an earlier tick and one of a later tick must not make the earlier entry refuse, so the entries form a group.
            if (ObjectsDeletionUndoInstance.Capture(editor.UndoManager, objects, s_strokeDeletions) is not { } erasure)
                return;

            _strokeUndoList.Insert(0, erasure);
            erasure.Delete();
            s_strokeRemovedTriggers += erasure.PointingTriggerCount;
            s_strokeErasedObjects += erasure.ObjectCount;
        }

        public static Vector3 BeginBrushStroke(Editor editor, Room room, Vector3 cursorWorldPos)
        {
            _pencilItemIndex = 0;
            _strokeUndoList.Clear();
            _strokePlacedObjects.Clear();
            _strokeProcessedObjects.Clear();
            s_strokeRemovedTriggers = 0;
            s_strokeErasedObjects = 0;
            s_strokeDeletions = new ObjectDeletionGroup();

            if (editor.Settings.Get(UiStateSettings.ObjectBrushAlignToGrid) && (editor.Tool.Tool == EditorToolType.Pencil || editor.Tool.Tool == EditorToolType.Line))
                cursorWorldPos = AlignWorldPosToGrid(cursorWorldPos);

            float localX = cursorWorldPos.X - room.WorldPos.X;
            float localZ = cursorWorldPos.Z - room.WorldPos.Z;

            if (editor.Tool.Tool is EditorToolType.Brush or EditorToolType.Pencil or EditorToolType.Line)
                TellThatMoveablesAreLeftOut(editor, room);

            ExecuteBrushAction(editor, room, localX, localZ);
            return cursorWorldPos;
        }

        // Returns true if a paint action was performed (moved far enough from last position).

        public static bool ContinueBrushStroke(Editor editor, Room room, Vector3 cursorWorldPos,
            Vector3? lastWorldPosition, float quantizationDistance)
        {
            if (editor.Settings.Get(UiStateSettings.ObjectBrushAlignToGrid) && editor.Tool.Tool == EditorToolType.Pencil)
                cursorWorldPos = AlignWorldPosToGrid(cursorWorldPos);

            if (lastWorldPosition.HasValue)
            {
                float dx = cursorWorldPos.X - lastWorldPosition.Value.X;
                float dz = cursorWorldPos.Z - lastWorldPosition.Value.Z;

                if (dx * dx + dz * dz < quantizationDistance * quantizationDistance)
                    return false;
            }

            if (editor.ChosenItems.Count == 0)
                return false;

            float localX = cursorWorldPos.X - room.WorldPos.X;
            float localZ = cursorWorldPos.Z - room.WorldPos.Z;

            ExecuteBrushAction(editor, room, localX, localZ);
            return true;
        }

        public static void ExecuteFill(Editor editor, Room selectedRoom)
        {
            if (editor.ChosenItems.Count == 0)
                return;

            SectorRegion sectorConstraint = editor.SelectedSectors.Valid && !editor.SelectedSectors.Empty
                ? editor.SelectedSectors.Region
                : new RectangleInt2(1, 1, selectedRoom.NumXSectors - 2, selectedRoom.NumZSectors - 2);

            TellThatMoveablesAreLeftOut(editor, selectedRoom);

            var placed = Helpers.FillAreaWithObjects(editor, selectedRoom, editor.ChosenItems, sectorConstraint);
            if (placed.Count == 0)
                return;

            NewObjectIds.Give(editor.Level, placed);
            editor.UndoManager.Push(placed.Select(o => (UndoRedoInstance)new AddRemoveObjectUndoInstance(editor.UndoManager, o, true)).ToList());
        }

        private static void TellThatMoveablesAreLeftOut(Editor editor, Room room)
        {
            if (room.IsAlternate && editor.ChosenItems.Any(static item => item is WadMoveable))
                editor.SendMessage(FlipRoomObjects.Refusal, PopupType.Info);
        }

        public static void EndBrushStroke(Editor editor)
        {
            NewObjectIds.Give(editor.Level, _strokePlacedObjects);

            if (_strokeUndoList.Count > 0)
                editor.UndoManager.Push(_strokeUndoList.ToList());

            _strokeUndoList.Clear();
            _strokePlacedObjects.Clear();

            // The eraser does not ask: the user is told once for the whole stroke how many triggers went with the objects.
            DeletionNotice.Report(editor, s_strokeRemovedTriggers, inOtherRooms: false, deleted: s_strokeErasedObjects);
            s_strokeRemovedTriggers = 0;
            s_strokeErasedObjects = 0;
            s_strokeDeletions = new ObjectDeletionGroup(); // The records keep their group; the field must not keep the last stroke (and its level) alive.
        }
    }
}
