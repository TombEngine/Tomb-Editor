#nullable enable

using TombLib.LevelData;

namespace TombEditor.Commands;

/// <summary>
/// The cores of the Geometry and Sectors commands: each one changes the sectors of a rectangle of a room, named by the slot of the room in <c>Level.Rooms</c> and by room-local sector
/// coordinates, with the amounts and the flags as arguments. A core reads no selection, shows no dialog and no toast, and pushes the undo instances that the legacy command pushed.
/// </summary>
/// <remarks>
/// A core throws <see cref="Nickelony.Toolkit.Commands.CommandInvalidArgumentsException"/> for a room that does not exist or a rectangle that is not inside the room, and
/// <see cref="CommandRefusedException"/> for a state that cannot take the change (a feature that the game version of the level lacks, a portal with no possible destination). The legacy wrapper
/// of the command turns the refusal into the toast that the old command showed.
/// </remarks>
public interface ISectorServices
{
    /// <summary>Gets the slot of a room in the level.</summary>
    /// <param name="room">The room, which must be a room of the level.</param>
    /// <returns>The slot.</returns>
    int GetSlot(Room room);

    /// <summary>Raises or lowers a surface of the sectors of an area.</summary>
    /// <param name="arguments">The arguments.</param>
    SectorEditResult Raise(RaiseArguments arguments);

    /// <summary>Moves the corners of the sectors of an area up or down by random steps.</summary>
    /// <param name="arguments">The arguments; the seed makes the result repeatable.</param>
    SectorEditResult Randomize(RandomizeArguments arguments);

    /// <summary>Moves the corners of a surface to the nearest step height.</summary>
    /// <param name="arguments">The arguments.</param>
    SectorEditResult Realign(SurfaceStepArguments arguments);

    /// <summary>Converts a surface of an area to quads.</summary>
    /// <param name="arguments">The arguments.</param>
    SectorEditResult ConvertToQuads(SurfaceStepArguments arguments);

    /// <summary>Smooths a surface of an area.</summary>
    /// <param name="arguments">The arguments.</param>
    SectorEditResult Smooth(SurfaceStepArguments arguments);

    /// <summary>Gives every sector of an area the average height of its corners.</summary>
    /// <param name="arguments">The arguments.</param>
    SectorEditResult Average(SurfaceStepArguments arguments);

    /// <summary>Flips the split direction of a surface of an area.</summary>
    /// <param name="arguments">The arguments.</param>
    SectorEditResult FlipSplit(FlipSplitArguments arguments);

    /// <summary>Grids the walls of an area.</summary>
    /// <param name="arguments">The arguments.</param>
    SectorEditResult GridWalls(GridWallsArguments arguments);

    /// <summary>Flattens a surface of a room or of an area of it.</summary>
    /// <param name="arguments">The arguments.</param>
    SectorEditResult Flatten(FlattenArguments arguments);

    /// <summary>Resets the geometry of a room or of an area of it.</summary>
    /// <param name="arguments">The arguments.</param>
    SectorEditResult Reset(ResetGeometryArguments arguments);

    /// <summary>Adds a portal over an area of a room.</summary>
    /// <param name="arguments">The arguments.</param>
    SectorEditResult AddPortal(AddPortalArguments arguments);

    /// <summary>Sets the sectors of an area to a floor, a ceiling or a wall.</summary>
    /// <param name="arguments">The arguments.</param>
    SectorEditResult SetKind(SetSectorKindArguments arguments);

    /// <summary>Toggles a flag of the sectors of an area.</summary>
    /// <param name="arguments">The arguments.</param>
    SectorEditResult SetFlag(SetSectorFlagArguments arguments);

    /// <summary>Sets or rotates a diagonal step of the sectors of an area.</summary>
    /// <param name="arguments">The arguments.</param>
    SectorEditResult SetDiagonal(SetDiagonalArguments arguments);

    /// <summary>Toggles the solid floor that is forced in the sectors of an area.</summary>
    /// <param name="arguments">The arguments.</param>
    SectorEditResult ToggleForceFloorSolid(SectorAreaArguments arguments);
}
