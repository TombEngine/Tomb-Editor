#nullable enable

using System.ComponentModel;
using TombLib.LevelData.SectorEnums;
using TombLib.Rendering;

namespace TombEditor.Commands;

/// <summary>A rectangle of sectors in the coordinates of one room: the corners are inclusive, and the sector (0, 0) is the corner of the room that has the lowest X and Z.</summary>
/// <param name="X0">The lowest X of the rectangle.</param>
/// <param name="Z0">The lowest Z of the rectangle.</param>
/// <param name="X1">The highest X of the rectangle.</param>
/// <param name="Z1">The highest Z of the rectangle.</param>
public sealed record SectorRect(int X0, int Z0, int X1, int Z1);

/// <summary>The floor or the ceiling of a sector.</summary>
public enum SectorLayer
{
    /// <summary>The floor.</summary>
    Floor,

    /// <summary>The ceiling.</summary>
    Ceiling
}

/// <summary>The direction of a vertical change.</summary>
public enum VerticalDirection
{
    /// <summary>Up.</summary>
    Up,

    /// <summary>Down.</summary>
    Down
}

/// <summary>What a sector is set to.</summary>
public enum SectorKind
{
    /// <summary>A floor sector; its floor has no diagonal step.</summary>
    Floor,

    /// <summary>A floor sector; its ceiling has no diagonal step.</summary>
    Ceiling,

    /// <summary>A wall.</summary>
    Wall
}

/// <summary>The diagonal step that a command sets or rotates.</summary>
public enum DiagonalTarget
{
    /// <summary>The diagonal step of the floor.</summary>
    FloorStep,

    /// <summary>The diagonal step of the ceiling.</summary>
    CeilingStep,

    /// <summary>The diagonal wall.</summary>
    Wall
}

/// <summary>A flag of a sector that a command toggles.</summary>
public enum SectorFlag
{
    /// <summary>The box flag.</summary>
    Box,

    /// <summary>The death flag.</summary>
    Death,

    /// <summary>The monkeyswing flag.</summary>
    Monkeyswing,

    /// <summary>Climbing on the north side (positive Z) of the sector.</summary>
    ClimbNorth,

    /// <summary>Climbing on the east side (positive X) of the sector.</summary>
    ClimbEast,

    /// <summary>Climbing on the south side (negative Z) of the sector.</summary>
    ClimbSouth,

    /// <summary>Climbing on the west side (negative X) of the sector.</summary>
    ClimbWest,

    /// <summary>The floor cannot be walked on.</summary>
    NotWalkable,

    /// <summary>The beetle checkpoint, or the minecart right (TR3 and later).</summary>
    Beetle,

    /// <summary>The trigger triggerer, or the minecart left (TR3 and later).</summary>
    TriggerTriggerer
}

/// <summary>What a command of the sector group answers: the room and the rectangle that it was addressed to.</summary>
/// <param name="Room">The slot of the room in the level.</param>
/// <param name="Area">The rectangle that was addressed. A run can change more than it: see the remarks of <see cref="ISectorServices"/>.</param>
public sealed record SectorEditResult(int Room, SectorRect Area);

/// <summary>The arguments of <c>geometry.raise</c>.</summary>
/// <param name="Room">The slot of the room in the level.</param>
/// <param name="Area">The sectors to change, in the coordinates of the room.</param>
/// <param name="Amount">The height to add, in units; negative lowers; zero is refused. A click of the editor is the step height of the level (256 for a full click).</param>
/// <param name="Part">The surface to change: <c>qa</c> is the floor, <c>ws</c> the ceiling, and <c>floor2</c>, <c>ceiling2</c> and so on the splits.</param>
/// <param name="Smooth">Whether to smooth the edges of the area into the sectors around it.</param>
/// <param name="OppositeDiagonal">Whether to raise the opposite corner of a diagonal step.</param>
/// <param name="Arrow">The edge or the corner of the area to change, or <c>entireFace</c> for all of it.</param>
public sealed record RaiseArguments(
    [property: Description("The slot of the room in the level.")] int Room,
    [property: Description("The sectors to change, in the coordinates of the room.")] SectorRect Area,
    [property: Description("The height to add, in units; negative lowers; zero is refused.")] int Amount,
    [property: Description("The surface to change: qa is the floor, ws the ceiling, floor2, ceiling2 and so on the splits.")] SectorVerticalPart Part = SectorVerticalPart.QA,
    [property: Description("Whether to smooth the edges of the area into the sectors around it, which can change the adjoining rooms.")] bool Smooth = false,
    [property: Description("Whether to raise the opposite corner of a diagonal step.")] bool OppositeDiagonal = false,
    [property: Description("The edge or the corner of the area to change, or entireFace for all of it.")] ArrowType Arrow = ArrowType.EntireFace);

/// <summary>The arguments of <c>geometry.randomize</c>.</summary>
/// <param name="Room">The slot of the room in the level.</param>
/// <param name="Area">The sectors to change, in the coordinates of the room.</param>
/// <param name="Surface">The surface to change.</param>
/// <param name="Direction">Whether the heights move up or down.</param>
/// <param name="Sharp">Whether every corner moves on its own (sharp) or the corners move together (smooth).</param>
/// <param name="Seed">The seed of the random numbers, or <see langword="null"/> for a different result every time.</param>
public sealed record RandomizeArguments(
    [property: Description("The slot of the room in the level.")] int Room,
    [property: Description("The sectors to change, in the coordinates of the room.")] SectorRect Area,
    [property: Description("The surface to change: floor or ceiling.")] SectorLayer Surface,
    [property: Description("Whether the heights move up or down.")] VerticalDirection Direction,
    [property: Description("Whether every corner moves on its own (sharp) or the corners move together (smooth).")] bool Sharp = false,
    [property: Description("The seed of the random numbers; without it the result is different every time.")] int? Seed = null);

/// <summary>The arguments of the commands that change a surface of an area with a step height: <c>geometry.realign</c>, <c>geometry.convert-to-quads</c>, <c>geometry.smooth</c> and <c>geometry.average</c>.</summary>
/// <param name="Room">The slot of the room in the level.</param>
/// <param name="Area">The sectors to change, in the coordinates of the room.</param>
/// <param name="Surface">The surface to change.</param>
/// <param name="StepHeight">The step height in units, or <see langword="null"/> for the step height of the editor.</param>
public sealed record SurfaceStepArguments(
    [property: Description("The slot of the room in the level.")] int Room,
    [property: Description("The sectors to change, in the coordinates of the room.")] SectorRect Area,
    [property: Description("The surface to change: floor or ceiling.")] SectorLayer Surface,
    [property: Description("The step height in units; without it the step height of the editor.")] int? StepHeight = null);

/// <summary>The arguments of <c>geometry.flip-split</c>.</summary>
/// <param name="Room">The slot of the room in the level.</param>
/// <param name="Area">The sectors to change, in the coordinates of the room.</param>
/// <param name="Surface">The surface whose split direction is flipped.</param>
public sealed record FlipSplitArguments(
    [property: Description("The slot of the room in the level.")] int Room,
    [property: Description("The sectors to change, in the coordinates of the room.")] SectorRect Area,
    [property: Description("The surface whose split direction is flipped: floor or ceiling.")] SectorLayer Surface);

/// <summary>The arguments of <c>geometry.grid-walls</c>.</summary>
/// <param name="Room">The slot of the room in the level.</param>
/// <param name="Area">The sectors to change, in the coordinates of the room.</param>
/// <param name="FiveDivisions">Whether to divide the walls in five instead of three.</param>
/// <param name="Squares">Whether to grid the walls in squares.</param>
public sealed record GridWallsArguments(
    [property: Description("The slot of the room in the level.")] int Room,
    [property: Description("The sectors to change, in the coordinates of the room.")] SectorRect Area,
    [property: Description("Whether to divide the walls in five instead of three.")] bool FiveDivisions = false,
    [property: Description("Whether to grid the walls in squares.")] bool Squares = false);

/// <summary>The arguments of <c>geometry.flatten</c>.</summary>
/// <param name="Room">The slot of the room in the level.</param>
/// <param name="Surface">The surface to flatten.</param>
/// <param name="Area">The sectors to change, or <see langword="null"/> for the room without its border.</param>
public sealed record FlattenArguments(
    [property: Description("The slot of the room in the level.")] int Room,
    [property: Description("The surface to change: floor or ceiling.")] SectorLayer Surface,
    [property: Description("The sectors to change; without it the room without its border sectors.")] SectorRect? Area = null);

/// <summary>The arguments of <c>geometry.reset</c>.</summary>
/// <param name="Room">The slot of the room in the level.</param>
/// <param name="Area">The sectors to change, or <see langword="null"/> for the room without its border.</param>
public sealed record ResetGeometryArguments(
    [property: Description("The slot of the room in the level.")] int Room,
    [property: Description("The sectors to change; without it the room without its border sectors.")] SectorRect? Area = null);

/// <summary>The arguments of <c>geometry.add-portal</c>.</summary>
/// <param name="Room">The slot of the room in the level.</param>
/// <param name="Area">The sectors that the portal covers, in the coordinates of the room.</param>
/// <param name="Destination">The slot of the room that the portal leads to, or <see langword="null"/> when only one room can be connected.</param>
public sealed record AddPortalArguments(
    [property: Description("The slot of the room in the level.")] int Room,
    [property: Description("The sectors that the portal covers, in the coordinates of the room.")] SectorRect Area,
    [property: Description("The slot of the room that the portal leads to; needed when more than one room can be connected.")] int? Destination = null);

/// <summary>The arguments of <c>sectors.set-kind</c>.</summary>
/// <param name="Room">The slot of the room in the level.</param>
/// <param name="Area">The sectors to change, in the coordinates of the room.</param>
/// <param name="Kind">What the sectors are set to.</param>
public sealed record SetSectorKindArguments(
    [property: Description("The slot of the room in the level.")] int Room,
    [property: Description("The sectors to change, in the coordinates of the room.")] SectorRect Area,
    [property: Description("What the sectors are set to: floor, ceiling or wall.")] SectorKind Kind);

/// <summary>The arguments of <c>sectors.set-flag</c>.</summary>
/// <param name="Room">The slot of the room in the level.</param>
/// <param name="Area">The sectors to change, in the coordinates of the room.</param>
/// <param name="Flag">The flag to toggle.</param>
public sealed record SetSectorFlagArguments(
    [property: Description("The slot of the room in the level.")] int Room,
    [property: Description("The sectors to change, in the coordinates of the room.")] SectorRect Area,
    [property: Description("The flag to toggle. Beetle and triggerTriggerer need TR3 or later, monkeyswing needs TR3 or later, climbing is not in TR1.")] SectorFlag Flag);

/// <summary>The arguments of <c>sectors.set-diagonal</c>.</summary>
/// <param name="Room">The slot of the room in the level.</param>
/// <param name="Area">The sectors to change, in the coordinates of the room.</param>
/// <param name="Target">The diagonal step to set or to rotate.</param>
public sealed record SetDiagonalArguments(
    [property: Description("The slot of the room in the level.")] int Room,
    [property: Description("The sectors to change, in the coordinates of the room.")] SectorRect Area,
    [property: Description("The diagonal step to set or rotate: floorStep, ceilingStep or wall.")] DiagonalTarget Target);

/// <summary>The arguments of <c>sectors.toggle-force-floor-solid</c>.</summary>
/// <param name="Room">The slot of the room in the level.</param>
/// <param name="Area">The sectors to change, in the coordinates of the room.</param>
public sealed record SectorAreaArguments(
    [property: Description("The slot of the room in the level.")] int Room,
    [property: Description("The sectors to change, in the coordinates of the room.")] SectorRect Area);
