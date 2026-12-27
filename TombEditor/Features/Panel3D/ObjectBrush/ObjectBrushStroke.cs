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
using TombLib.LevelData;
using TombLib.Utils;
using TombLib.Wad;
using TombLib.Workbench.Settings;

namespace TombEditor.Features.Panel3D.ObjectBrush;

/// <summary>
/// The stroke of the object brush in the open level, from the press of the button to its release: what it placed and erased is one undo step. One stroke runs at a time. The tool and the values of the
/// brush are read at each step and not kept from the press, because the wheel and the shortcuts change them during a stroke.
/// </summary>
/// <param name="placement">Places the items.</param>
/// <param name="picking">Finds the objects to erase and to select.</param>
/// <param name="selection">The selected sectors, which hold the brush.</param>
/// <param name="modes">The tool.</param>
/// <param name="picks">The items that the brush places.</param>
/// <param name="settings">The values of the brush.</param>
/// <param name="notifications">Shows messages to the user.</param>
/// <param name="history">The undo history of the level.</param>
internal sealed class ObjectBrushStroke(
    ObjectBrushPlacement placement,
    ObjectBrushPicking picking,
    ISelectionService selection,
    IModeService modes,
    IPickService picks,
    ISettings settings,
    INotificationService notifications,
    EditorUndoManager history)
{
    // The way of the eraser from one step to the next one, in world units. The other tools go by the radius of the brush.
    private const float EraserSpacing = Level.SectorSizeUnit * 0.15f;

    private Run? _run;

    /// <summary>Gets whether a stroke runs in this level.</summary>
    public bool IsRunning => _run is not null;

    /// <summary>Gets where the last step of the running stroke was, in the world. The next one needs some way from there.</summary>
    public Vector3 Last => Current.Last;

    private Run Current => _run ?? throw new InvalidOperationException("No stroke of the brush is running.");

    /// <summary>Starts a stroke and does the step of the press.</summary>
    /// <param name="room">The room.</param>
    /// <param name="position">The point of the floor under the pointer, in the world.</param>
    /// <param name="direction">The direction that the pointer moves in.</param>
    public void Begin(Room room, Vector3 position, BrushDirection direction)
    {
        EditorToolType tool = modes.Tool.Tool;
        bool snaps = tool is EditorToolType.Pencil or EditorToolType.Line && settings.Get(UiStateSettings.ObjectBrushAlignToGrid);

        _run = new Run(direction, snaps ? GetMiddleOfSector(position) : position);

        if (tool is EditorToolType.Brush or EditorToolType.Pencil or EditorToolType.Line)
            placement.TellWhatIsLeftOut(room);

        DoStep(room, Last);
    }

    /// <summary>Starts a stroke without a press, for one that began in the level before this one.</summary>
    /// <param name="last">Where the last step was, in the world.</param>
    /// <param name="direction">The direction that the pointer moves in.</param>
    public void GoOnFrom(Vector3 last, BrushDirection direction)
        => _run = new Run(direction, last);

    /// <summary>Goes on to another point. It does a step there when the way from the last one is long enough.</summary>
    /// <param name="room">The room.</param>
    /// <param name="position">The point of the floor under the pointer, in the world.</param>
    /// <returns>Whether the brush did a step.</returns>
    public bool MoveTo(Room room, Vector3 position)
    {
        EditorToolType tool = modes.Tool.Tool;

        if (tool == EditorToolType.Line)
            return MoveAlongLine(room, position);

        Current.Direction.Follow(Last, position);

        bool snaps = tool == EditorToolType.Pencil && settings.Get(UiStateSettings.ObjectBrushAlignToGrid);
        Vector3 target = snaps ? GetMiddleOfSector(position) : position;
        float spacing = tool == EditorToolType.Eraser ? EraserSpacing : settings.Get(UiStateSettings.ObjectBrushRadius);
        var way = new Vector2(target.X - Last.X, target.Z - Last.Z);

        if (way.LengthSquared() < spacing * spacing || picks.ChosenItems.Count == 0)
            return false;

        DoStep(room, target);
        Current.Last = position;

        return true;
    }

    /// <summary>Ends the stroke: it becomes an undo step, if it changed something.</summary>
    public void End()
    {
        Run run = Current;

        _run = null;
        NewObjectIds.Give(history.Level, run.Placed);

        if (run.Changes.Count > 0)
            history.Push(run.Changes);

        // The eraser does not ask: the user is told once for the whole stroke how many triggers went with the objects.
        DeletionNotice.Report(notifications, run.RemovedTriggers, inOtherRooms: false, deleted: run.ErasedObjects);
    }

    private static Vector3 GetMiddleOfSector(Vector3 position)
    {
        const float Half = Level.SectorSizeUnit * 0.5f;

        return position with
        {
            X = (float)Math.Floor(position.X / Level.SectorSizeUnit) * Level.SectorSizeUnit + Half,
            Z = (float)Math.Floor(position.Z / Level.SectorSizeUnit) * Level.SectorSizeUnit + Half
        };
    }

    // The line goes on by exactly one item in the rotation of the brush, however far the pointer went, so there are no gaps.
    private bool MoveAlongLine(Room room, Vector3 position)
    {
        ObjectBrushSettings brush = ObjectBrushSettings.Read(settings);
        float angle = brush.Rotation * (float)(Math.PI / 180.0);
        var along = new Vector3((float)Math.Sin(angle), 0.0f, (float)Math.Cos(angle));
        float spacing = placement.GetLineSpacing(brush);

        if (Vector3.Dot((position - Last) with { Y = 0.0f }, along) < spacing || picks.ChosenItems.Count == 0)
            return false;

        Current.Last += along * spacing;
        DoStep(room, Last);

        return true;
    }

    private void DoStep(Room room, Vector3 position)
    {
        if (picks.ChosenItems.Count == 0)
            return;

        SectorSelection sectors = selection.Sectors;
        var place = new Vector2(position.X - room.WorldPos.X, position.Z - room.WorldPos.Z);
        var step = new BrushStep(room, place, sectors.Valid && !sectors.Empty ? sectors.Region : null, ObjectBrushSettings.Read(settings), Current.Direction.Angle);

        switch (modes.Tool.Tool)
        {
            case EditorToolType.Brush:
                Record(placement.PlaceInArea(step));
                break;

            case EditorToolType.Pencil:
                Draw(step, keepsDistance: true);
                break;

            case EditorToolType.Line:
                Draw(step with { Brush = step.Brush with { RandomizeRotation = false } }, keepsDistance: false);
                break;

            case EditorToolType.Eraser:
                Erase(picking.FindErased(step));
                break;

            case EditorToolType.ObjectSelection:
                picking.Select(step, Current.Passed);
                break;

            case EditorToolType.ObjectDeselection:
                picking.Deselect(step, Current.Passed);
                break;
        }
    }

    private void Draw(BrushStep step, bool keepsDistance)
    {
        IWadObject item = picks.ChosenItems[Current.DrawnItems % picks.ChosenItems.Count];

        if (placement.PlaceOne(step, item, keepsDistance) is not { } placed)
            return;

        Current.DrawnItems++;
        Record([placed]);
    }

    private void Record(List<PositionBasedObjectInstance> placed)
    {
        Current.Changes.AddRange(placed.Select(instance => new AddRemoveObjectUndoInstance(history, instance, true)));
        Current.Placed.AddRange(placed);
    }

    // The objects are recorded before they go, so they come back at their indexes with the triggers that pointed at them. The indexes of a step hold only after the later steps are undone; the changes are
    // undone from the last one to the first, so each step goes to the front.
    private void Erase(List<PositionBasedObjectInstance> objects)
    {
        if (objects.Count == 0)
            return;

        // The records check themselves before any of them restores. A trigger can hold objects of an earlier and of a later step, which must not make the earlier record refuse, so they form a group.
        if (ObjectsDeletionUndoInstance.Capture(history, objects, Current.Deletions) is not { } erasure)
            return;

        Current.Changes.Insert(0, erasure);
        erasure.Delete();
        Current.RemovedTriggers += erasure.PointingTriggerCount;
        Current.ErasedObjects += erasure.ObjectCount;
    }

    // What one stroke needs until it ends.
    private sealed class Run(BrushDirection direction, Vector3 last)
    {
        public BrushDirection Direction { get; } = direction;
        public Vector3 Last { get; set; } = last;

        public List<UndoRedoInstance> Changes { get; } = [];
        public List<PositionBasedObjectInstance> Placed { get; } = [];
        public HashSet<ObjectInstance> Passed { get; } = [];
        public ObjectDeletionGroup Deletions { get; } = new();
        public int ErasedObjects { get; set; }
        public int RemovedTriggers { get; set; }

        // How many items the pencil and the line placed: they take the picked items in turn.
        public int DrawnItems { get; set; }
    }
}
