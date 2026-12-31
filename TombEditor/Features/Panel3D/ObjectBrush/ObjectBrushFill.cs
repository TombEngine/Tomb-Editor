#nullable enable

using System.Linq;
using TombEditor.Objects;
using TombEditor.Picks;
using TombEditor.Selection;
using TombLib;
using TombLib.LevelData;
using TombLib.Workbench.Settings;

namespace TombEditor.Features.Panel3D.ObjectBrush;

/// <summary>The fill of the object brush in the open level: it covers sectors with objects.</summary>
/// <param name="placement">Places the items.</param>
/// <param name="selection">The selection of the user.</param>
/// <param name="picks">The items that the brush places.</param>
/// <param name="settings">The values of the brush.</param>
/// <param name="history">The undo history of the level.</param>
internal sealed class ObjectBrushFill(
    ObjectBrushPlacement placement,
    ISelectionService selection,
    IPickService picks,
    ISettings settings,
    EditorUndoManager history)
{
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
