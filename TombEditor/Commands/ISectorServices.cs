#nullable enable

using TombLib.LevelData;

namespace TombEditor.Commands;

/// <summary>
/// The cores of the Geometry and Sectors commands: each one changes the sectors of a rectangle of a room, or only the cells of it that the arguments name, addressed by the slot of the room in
/// <c>Level.Rooms</c> and by room-local sector coordinates, with the amounts and the flags as arguments. A core reads no selection, shows no dialog and no toast, and pushes the undo instances that the
/// interactive command pushed.
/// </summary>
/// <remarks>
/// <para>
/// A core throws <see cref="Nickelony.Toolkit.Commands.CommandInvalidArgumentsException"/> for a room that does not exist, a rectangle that is not inside the room, or cells whose bounds are not the
/// rectangle, and <see cref="CommandRefusedException"/> for a state that cannot take the change (a feature that the game version of the level lacks, a portal with no possible destination). The interactive wrapper of the command turns the refusal into the toast that the old command showed.
/// </para>
/// <para>
/// <b>What a core changes beyond its rectangle.</b> The room and the rectangle say where a core is addressed, not everything that it changes. The geometry edits follow the level through its portals: a
/// raise updates the sectors of the connected rooms that share the edited edges, and a smooth raise, <see cref="Smooth"/> and the edits that rebuild a room also change the adjoining rooms (each is part
/// of the one undo step). A smooth raise of cells moves the corners of the sectors around the cells that the cells touch, and an edge or corner arrow trims a side only of an area without cells. <see cref="Smooth"/> moves the corners that the area shares with the sectors around it, so with cells the sectors between the cells can change too. <see cref="SetFlag"/> writes the flag of the lowest sector that the portals lead to when the user setting <c>UI_ProbeAttributesThroughPortals</c> is on, so the sectors that
/// change may be in another room, and when <c>UI_SetAttributesAtOnce</c> is on the flag is set or cleared for the whole area by what most of it holds, not toggled one by one.
/// <see cref="AddPortal"/> adds the portal to the destination room and to the flip rooms of both rooms, leaves the extra splits of a wall as they are, and, when the service selects results (the commands of the user), resets the selection of the user (the sectors, the object,
/// the action and the selected rooms); the service of the agent leaves the selection and the tool action alone. A list of the rooms that a run changed is not returned; an agent that needs one compares the rooms before and after.
/// </para>
/// </remarks>
public interface ISectorServices
{
    /// <summary>Gets the slot of a room in the level.</summary>
    /// <param name="room">The room, which must be a room of the level.</param>
    /// <returns>The slot.</returns>
    int GetSlot(Room room);

    /// <summary>Reads the sectors of an area: heights, kind, flags and diagonal splits. A read-back that changes nothing; the area is at most <see cref="SectorServices.MaxReadSectors"/> sectors in all, of any shape.</summary>
    /// <param name="arguments">The arguments.</param>
    SectorsResult Get(GetSectorsArguments arguments);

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

    /// <summary>
    /// Gives the step half of a floor or ceiling of the sectors of an area heights of its own at the diagonal corners, keeping the shape that the surface is drawn with, so later raises by
    /// an arrow can move the two halves apart. A sector with no diagonal split on that surface is split along the diagonal it is drawn with. Refused when no sector of the area changes.
    /// </summary>
    /// <param name="arguments">The arguments.</param>
    SectorEditResult DetachHalves(DetachHalvesArguments arguments);

    /// <summary>Makes the detached step halves of a floor or ceiling of the sectors of an area flat at their apex again. Refused when no sector of the area has detached halves.</summary>
    /// <param name="arguments">The arguments.</param>
    SectorEditResult JoinHalves(JoinHalvesArguments arguments);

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
