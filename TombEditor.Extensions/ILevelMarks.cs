using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Numerics;

namespace TombEditor.Extensions;

/// <summary>
/// Shows texts, lines and boxes in the views of the level and colors sectors, for example the names of a script at their objects, the lengths of a measuring tape, the way of an enemy, or the sectors of a
/// plan. The marks are no part of the level: they are not saved and undo does not know them.
/// Only Tomb Editor implements it, and a later version can add members.
/// </summary>
/// <remarks>
/// Each extension has marks of its own. They stay until the extension changes them or another level opens. Those of a room that is deleted, turned or mirrored vanish with it: the turned room is
/// a new one with an id of its own, so show its marks again when the level changes (<see cref="IOpenLevel.Changed"/>). All members can be called from any thread and wait for nothing: a call from another thread than
/// the one of the user interface is seen a moment later. Of several calls that come quickly one after the other, only the last one may be seen.
/// </remarks>
/// <example>
/// Shows how far the first two selected objects are apart, in the 3D view and on the 2D map:
/// <code>
/// marks.ShowLines([new LevelLine(first.Room, first.PositionInRoom, first.PositionInRoom + second.Position - first.Position)]);
/// marks.ShowLabels([new LevelLabel(first.Room, first.PositionInRoom, $"{Vector3.Distance(first.Position, second.Position):F0} units") { Views = LevelMarkViews.View3D | LevelMarkViews.Map }]);
/// </code>
/// </example>
[Experimental(ExperimentalTypes.Marks)]
public interface ILevelMarks
{
    /// <summary>Shows texts in place of those that the extension showed before.</summary>
    /// <param name="labels">The texts, 5000 at most. One in a room that the level does not have is left out.</param>
    /// <exception cref="ArgumentException">There are too many, one is missing in the list, or its place is not a number.</exception>
    void ShowLabels(IReadOnlyList<LevelLabel> labels);

    /// <summary>Shows lines in place of those that the extension showed before.</summary>
    /// <param name="lines">The lines, 5000 at most. One in a room that the level does not have is left out.</param>
    /// <exception cref="ArgumentException">There are too many, one is missing in the list, or an end is not a number.</exception>
    void ShowLines(IReadOnlyList<LevelLine> lines);

    /// <summary>Shows the edges of boxes in place of those that the extension showed before.</summary>
    /// <param name="boxes">The boxes, 5000 at most. One in a room that the level does not have is left out.</param>
    /// <exception cref="ArgumentException">There are too many, one is missing in the list, or a corner is not a number.</exception>
    void ShowBoxes(IReadOnlyList<LevelBox> boxes);

    /// <summary>
    /// Colors sectors in place of those that the extension colored before. The color takes the place of the usual one on the floors and ceilings of the geometry mode, in the 2D grid of the room, and in the
    /// preview of the window that resizes a room. The 2D map shows it over the room, whose own color shines through. Where several marks lie on a sector, the last one counts.
    /// </summary>
    /// <param name="sectors">The marks. One in a room that the level does not have is left out, and so is what reaches out of its room.</param>
    /// <exception cref="ArgumentException">One is missing in the list.</exception>
    void ShowSectors(IReadOnlyList<SectorMark> sectors);

    /// <summary>Takes away all marks of the extension.</summary>
    void Clear();
}

/// <summary>
/// The views that show a mark. A later version can add some.
/// </summary>
[Flags]
[Experimental(ExperimentalTypes.Marks)]
public enum LevelMarkViews
{
    /// <summary>No view.</summary>
    None = 0,

    /// <summary>The 3D view, in all its modes.</summary>
    View3D = 1,

    /// <summary>The 2D map, which looks at the rooms from above.</summary>
    Map = 2,

    /// <summary>The 2D grid of the selected room, from above.</summary>
    Grid = 4,

    /// <summary>All views of this version.</summary>
    All = View3D | Map | Grid
}

/// <summary>
/// A text at a place in the level. A view shows it while it shows its room, and it goes along when the room moves.
/// </summary>
/// <param name="Room">The room.</param>
/// <param name="PositionInRoom">The place in units from <see cref="LevelRoom.Position"/>, as <see cref="ToolPoint.PositionInRoom"/>.</param>
/// <param name="Text">The text, which can have several lines.</param>
[Experimental(ExperimentalTypes.Marks)]
public sealed record LevelLabel(RoomId Room, Vector3 PositionInRoom, string Text)
{
    /// <summary>Gets red, green and blue from 0 to 1, or <see langword="null"/> for the color of the other texts in the view.</summary>
    public Vector3? Color { get; init; }

    /// <summary>Gets the views that show it.</summary>
    public LevelMarkViews Views { get; init; } = LevelMarkViews.View3D;
}

/// <summary>
/// A line in the level. A view shows it while it shows its room, also when the camera does not look at the room, and it goes along when the room moves. It can reach out of the room. Walls hide what is behind them in the 3D view.
/// </summary>
/// <param name="Room">The room.</param>
/// <param name="From">One end, in units from <see cref="LevelRoom.Position"/>.</param>
/// <param name="To">The other end.</param>
[Experimental(ExperimentalTypes.Marks)]
public sealed record LevelLine(RoomId Room, Vector3 From, Vector3 To)
{
    /// <summary>Gets red, green and blue from 0 to 1, or <see langword="null"/> for the color of the texts in the view.</summary>
    public Vector3? Color { get; init; }

    /// <summary>Gets the views that show it.</summary>
    public LevelMarkViews Views { get; init; } = LevelMarkViews.All;
}

/// <summary>
/// A box in the level whose edges are shown, along the axes. A view shows it while it shows its room, and it goes along when the room moves. From above it is a rectangle.
/// </summary>
/// <param name="Room">The room.</param>
/// <param name="Corner">One corner, in units from <see cref="LevelRoom.Position"/>.</param>
/// <param name="Opposite">The corner opposite to it.</param>
[Experimental(ExperimentalTypes.Marks)]
public sealed record LevelBox(RoomId Room, Vector3 Corner, Vector3 Opposite)
{
    /// <summary>Gets red, green and blue from 0 to 1, or <see langword="null"/> for the color of the texts in the view.</summary>
    public Vector3? Color { get; init; }

    /// <summary>Gets the views that show it.</summary>
    public LevelMarkViews Views { get; init; } = LevelMarkViews.All;
}

/// <summary>
/// Colored sectors of a room.
/// </summary>
/// <param name="Room">The room.</param>
/// <param name="Area">The sectors.</param>
/// <param name="Color">Red, green and blue from 0 to 1.</param>
[Experimental(ExperimentalTypes.Marks)]
public sealed record SectorMark(RoomId Room, SectorArea Area, Vector3 Color);
