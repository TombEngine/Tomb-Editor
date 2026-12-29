using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Numerics;

namespace TombEditor.Extensions;

/// <summary>
/// Shows texts in the 3D view and colors sectors, for example the names of a script at their objects, the lengths of a measuring tape, or the sectors of a plan. The marks are no part of the level: they
/// are not saved and undo does not know them.
/// Only Tomb Editor implements it, and a later version can add members.
/// </summary>
/// <remarks>
/// Each extension has marks of its own. They stay until the extension changes them or another level opens. All members can be called from any thread and wait for nothing: a call from another thread than
/// the one of the user interface is seen a moment later. Of several calls that come quickly one after the other, only the last one may be seen.
/// </remarks>
[Experimental(ExperimentalTypes.Marks)]
public interface ILevelMarks
{
    /// <summary>Shows texts in place of those that the extension showed before.</summary>
    /// <param name="labels">The texts. One in a room that the level does not have is left out.</param>
    void ShowLabels(IReadOnlyList<LevelLabel> labels);

    /// <summary>
    /// Colors sectors in place of those that the extension colored before. The color takes the place of the usual one on the floors and ceilings of the geometry mode, in the 2D grid of the room, and in the
    /// preview of the window that resizes a room. Where several marks lie on a sector, the last one counts.
    /// </summary>
    /// <param name="sectors">The marks. One in a room that the level does not have is left out, and so is what reaches out of its room.</param>
    void ShowSectors(IReadOnlyList<SectorMark> sectors);

    /// <summary>Takes away all marks of the extension.</summary>
    void Clear();
}

/// <summary>
/// A text at a place in the 3D view. It is shown while the view shows its room, and goes along when the room moves.
/// </summary>
/// <param name="Room">The room.</param>
/// <param name="PositionInRoom">The place in units from <see cref="LevelRoom.Position"/>, as <see cref="ToolPoint.PositionInRoom"/>.</param>
/// <param name="Text">The text, which can have several lines.</param>
[Experimental(ExperimentalTypes.Marks)]
public sealed record LevelLabel(RoomId Room, Vector3 PositionInRoom, string Text)
{
    /// <summary>Gets red, green and blue from 0 to 1, or <see langword="null"/> for the color of the other texts in the view.</summary>
    public Vector3? Color { get; init; }
}

/// <summary>
/// Colored sectors of a room.
/// </summary>
/// <param name="Room">The room.</param>
/// <param name="Area">The sectors.</param>
/// <param name="Color">Red, green and blue from 0 to 1.</param>
[Experimental(ExperimentalTypes.Marks)]
public sealed record SectorMark(RoomId Room, SectorArea Area, Vector3 Color);
