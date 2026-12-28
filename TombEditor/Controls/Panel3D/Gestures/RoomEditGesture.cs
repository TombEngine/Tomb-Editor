#nullable enable

using System;
using System.Drawing;
using TombEditor.Selection;
using TombEditor.Sessions;
using TombLib.LevelData;

namespace TombEditor.Controls.Panel3D.Gestures;

/// <summary>
/// A gesture that changes the sectors of one room. It highlights sectors while it runs; at its end the highlight goes away and the room is drawn anew. Another tool, mode or room ends it, and so does an
/// interruption: what it changed stays.
/// </summary>
/// <param name="selection">The selection of the open level.</param>
/// <param name="redrawRoom">Has the view draw a room anew.</param>
/// <param name="room">The room that the gesture changes.</param>
internal abstract class RoomEditGesture(ICurrent<ISelectionService> selection, Action<Room?> redrawRoom, Room room) : IViewportGesture
{
    /// <summary>Gets the room that the gesture changes.</summary>
    protected Room Room { get; } = room;

    /// <summary>Gets the selection of the open level.</summary>
    protected ISelectionService Selection => selection.Value;

    /// <inheritdoc/>
    public abstract void Begin();

    /// <inheritdoc/>
    public abstract bool Move(Point location);

    /// <inheritdoc/>
    public void End()
    {
        Selection.HighlightSectors(SectorSelection.None);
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

    /// <summary>Has the view draw the room anew.</summary>
    protected void RedrawRoom()
        => redrawRoom(Room);
}
