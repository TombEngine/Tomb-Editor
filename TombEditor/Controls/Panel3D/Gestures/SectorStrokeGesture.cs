#nullable enable

using System;
using System.Drawing;
using TombEditor.Selection;
using TombEditor.Sessions;
using TombLib;
using TombLib.Input;
using TombLib.LevelData;
using TombLib.WPF.Input;

namespace TombEditor.Controls.Panel3D.Gestures;

/// <summary>
/// A stroke of a tool that changes the sectors under the pointer: each sector once, only inside the selection if there is one, and only walls with walls and floors with floors. While Alt or Shift is
/// held it changes nothing, because a click with one of them flips the split of a sector or turns it.
/// </summary>
/// <param name="selection">The selection of the open level.</param>
/// <param name="pointedSector">Finds the sector under the pointer.</param>
/// <param name="redrawRoom">Has the view draw a room anew.</param>
/// <param name="room">The room of the stroke.</param>
/// <param name="pressed">The sector that was pressed.</param>
/// <param name="startsOnFloor">Whether the stroke changes floors instead of ceilings.</param>
internal abstract class SectorStrokeGesture(ICurrent<ISelectionService> selection, Func<Point, PointedSector?> pointedSector, Action<Room?> redrawRoom, Room room, PointedSector pressed, bool startsOnFloor)
    : IViewportGesture
{
    private readonly bool[,] _changed = new bool[room.NumXSectors, room.NumZSectors];

    /// <summary>Gets the room of the stroke.</summary>
    protected Room Room { get; } = room;

    /// <summary>Gets the position of the sector that was pressed.</summary>
    protected VectorInt2 Start { get; } = pressed.Position;

    /// <summary>Gets whether the stroke changes floors instead of ceilings. The middle of a wall counts to the nearer of the two.</summary>
    protected bool StartsOnFloor { get; } = startsOnFloor;

    /// <inheritdoc/>
    public void Begin()
    {
        RecordUndo();

        if (TryTake(Start))
            Change(Start, pressed.BelongsToFloor, isPressed: true);
    }

    /// <inheritdoc/>
    public bool Move(Point location)
    {
        if (pointedSector(location) is not { } pointed || !TryTake(pointed.Position) || IsWall(pointed.Position) != IsWall(Start))
            return false;

        Change(pointed.Position, pointed.BelongsToFloor, isPressed: false);
        return true;
    }

    /// <inheritdoc/>
    public void End()
    {
        selection.Value.HighlightSectors(SectorSelection.None);
        redrawRoom(Room);
    }

    /// <inheritdoc/>
    public void Cancel()
        => End();

    /// <inheritdoc/>
    public bool ChangeTool()
    {
        End();
        return false;
    }

    /// <summary>Records the undo step of the whole stroke.</summary>
    protected abstract void RecordUndo();

    /// <summary>Changes one sector.</summary>
    /// <param name="position">The position of the sector.</param>
    /// <param name="floor">Whether the pointer is over the floor or a wall that belongs to it.</param>
    /// <param name="isPressed">Whether the press changes the sector and not a move.</param>
    protected abstract void Change(VectorInt2 position, bool floor, bool isPressed);

    private bool IsWall(VectorInt2 sector)
        => Room.Sectors[sector.X, sector.Y].IsAnyWall;

    private bool TryTake(VectorInt2 sector)
    {
        if ((KeyboardState.ModifierKeys & (EditorKey.Alt | EditorKey.Shift)) != EditorKey.None || _changed[sector.X, sector.Y])
            return false;

        SectorSelection sectors = selection.Value.Sectors;

        if (!sectors.Empty && !(sectors.Valid && sectors.Region.Contains(sector)))
            return false;

        _changed[sector.X, sector.Y] = true;
        return true;
    }
}
