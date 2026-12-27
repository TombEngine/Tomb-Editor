#nullable enable

using System.Linq;
using System.Numerics;
using TombEditor.Modes;
using TombEditor.Notifications;
using TombEditor.Objects;
using TombEditor.Picks;
using TombEditor.Selection;
using TombLib;
using TombLib.LevelData;
using TombLib.Workbench.Settings;

namespace TombEditor.Features.Panel3D.ObjectBrush;

/// <summary>The object brush in the open level: it makes the strokes of the brush and fills sectors with objects.</summary>
/// <param name="placement">Places the items.</param>
/// <param name="picking">Finds the objects to erase and to select.</param>
/// <param name="selection">The selection of the user.</param>
/// <param name="modes">The tool.</param>
/// <param name="picks">The items that the brush places.</param>
/// <param name="settings">The values of the brush.</param>
/// <param name="notifications">Shows messages to the user.</param>
/// <param name="history">The undo history of the level.</param>
internal sealed class ObjectBrushEdits(
    ObjectBrushPlacement placement,
    ObjectBrushPicking picking,
    ISelectionService selection,
    IModeService modes,
    IPickService picks,
    ISettings settings,
    INotificationService notifications,
    EditorUndoManager history)
{
    /// <summary>Makes a stroke for a press of the button. It does nothing before <see cref="ObjectBrushStroke.Begin"/> or <see cref="ObjectBrushStroke.MoveTo"/>.</summary>
    /// <param name="direction">The direction that the pointer moves in.</param>
    /// <param name="last">The point in the world from which the stroke goes on. <see cref="ObjectBrushStroke.Begin"/> sets its own.</param>
    /// <returns>The stroke, which holds all that one stroke needs until it ends.</returns>
    public ObjectBrushStroke CreateStroke(BrushDirection direction, Vector3 last = default)
        => new(placement, picking, selection, modes, picks, settings, notifications, history, direction, last);

    /// <summary>Fills the selected sectors of a room, or all sectors inside its walls, as one undo step.</summary>
    /// <param name="room">The room.</param>
    /// <param name="direction">The direction that the pointer moves in.</param>
    public void Fill(Room room, BrushDirection direction)
    {
        if (picks.ChosenItems.Count == 0)
            return;

        SectorSelection selected = selection.Sectors;
        SectorRegion sectors = selected.Valid && !selected.Empty ? selected.Region : new RectangleInt2(1, 1, room.NumXSectors - 2, room.NumZSectors - 2);

        placement.TellWhatIsLeftOut(room);

        var placed = placement.Fill(new BrushStep(room, default, sectors, ObjectBrushSettings.Read(settings), direction.Angle));

        if (placed.Count == 0)
            return;

        NewObjectIds.Give(history.Level, placed);
        history.Push([.. placed.Select(instance => new AddRemoveObjectUndoInstance(history, instance, true))]);
    }
}
