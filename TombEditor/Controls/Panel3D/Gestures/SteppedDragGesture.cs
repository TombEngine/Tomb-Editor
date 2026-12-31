#nullable enable

using System;
using System.Drawing;
using TombEditor.Selection;
using TombEditor.Sessions;
using TombLib.LevelData;
using TombLib.Workbench.Settings;

namespace TombEditor.Controls.Panel3D.Gestures;

/// <summary>A drag that changes a room in steps: the way of the pointer counts in steps of some pixels, whose size the user chooses, and nothing happens between them.</summary>
/// <param name="selection">The selection of the open level.</param>
/// <param name="view">The settings of the view, which hold the size of the steps.</param>
/// <param name="redrawRoom">Has the view draw a room anew.</param>
/// <param name="room">The room that the drag changes.</param>
/// <param name="pressed">Where the button was pressed, in pixels of the view.</param>
internal abstract class SteppedDragGesture(ICurrent<ISelectionService> selection, SettingsSnapshot<Panel3DSettings> view, Action<Room?> redrawRoom, Room room, Point pressed)
    : RoomEditGesture(selection, redrawRoom, room)
{
    private readonly Point _start = ToSteps(pressed, view.Value);
    private Point _position = ToSteps(pressed, view.Value);

    /// <summary>Gets whether the pointer moved by a step at least. A release after it is no click.</summary>
    public bool HasMoved { get; private set; }

    /// <summary>Gets the settings of the view.</summary>
    protected Panel3DSettings View => view.Value;

    /// <inheritdoc/>
    public override void Begin() { }

    /// <inheritdoc/>
    public sealed override bool Move(Point location)
    {
        Point position = ToSteps(location, View);

        if (position == _position)
            return false;

        if (!HasMoved)
            RecordUndo();

        var step = new Point(Math.Sign(_position.X - position.X), Math.Sign(_position.Y - position.Y));

        _position = position;
        HasMoved = true;

        return Drag(step, _start.Y - position.Y);
    }

    /// <summary>Records the undo step of the drag, before the first change. A press without a drag leaves none.</summary>
    protected virtual void RecordUndo() { }

    /// <summary>Changes the room for one move.</summary>
    /// <param name="step">The direction of the move, against the axes of the view: a step to the left and up is 1, 1. A long move is one step too.</param>
    /// <param name="height">The steps from the press up to the pointer.</param>
    /// <returns>Whether the view draws a frame at once.</returns>
    protected abstract bool Drag(Point step, int height);

    private static Point ToSteps(Point location, Panel3DSettings settings)
        => new((int)(location.X * settings.DragMouseSensitivity), (int)(location.Y * settings.DragMouseSensitivity));
}
